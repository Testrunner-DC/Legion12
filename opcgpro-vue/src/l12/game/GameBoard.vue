<script setup lang="ts">
import { focusDialog, handleDialogKeydown } from '../dialogFocus'
import { observeBoardBusy } from '../perf/clientPerf'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { useMobileBattleReturn } from './useMobileBattleReturn'
import MobileBattleDock from './MobileBattleDock.vue'
import BattleDockPortal from './BattleDockPortal.vue'
import { provideMobileBattleDock } from './mobileBattleDock'
const battleDock = provideMobileBattleDock()
function bindInspectionReturns(el: unknown) {
  battleDock.inspections = el instanceof HTMLElement ? el : null
}
import { computed, defineAsyncComponent, nextTick, onBeforeUnmount, onMounted, ref, watch, type VNode } from 'vue'
import type { ActionEvent, Card, DisasterCardView, GameState, Phase, Prompt } from '../types'
import { moraleDecisionCopy, promptConsequenceCopy, promptInstructionCopy, promptPaymentCopy, promptSituationCopy, promptSubmissionCopy } from './promptPlayerCopy'
import { canReplaceOwnCoveredCounter, isCounterTacticCard, isHorizontalCardType } from '../cardPresentation'
import { blackLotusLogoUrl, destructionRoundBackUrl, disasterRoundUrl, sessionDisasterIconUrl, factionLogoUrls, godPowerLogoUrl, roundCardUrl, siteBrandIconUrl } from '../specialAssets'
import { inlinePromptInstruction, inlinePromptPayment, inlinePromptTitle, promptActionText, promptChoiceText } from './board/promptCopy'
import MoraleDecisionPanel from './MoraleDecisionPanel.vue'
import { attackOrder, previewAttack, selectTargetId, supportCandidates } from './board/combatSelection'
import { usePaymentSelection } from './board/paymentSelection'
import { activeMoraleCount, isBlackLotusMorale, orderedMorale, plainMoraleDecision, resetLockLabel, temporaryMoraleCount } from './board/moraleDecision'
import { damagePreview, decisionKey, handDecision, lockedIds, withPromptBinding, reconcileSelection, selectionReady } from './board/inlineDecision'
import { battleRank, battleTierLabel, identityLabel, type BattleIdentityBadge } from './board/battleIdentity'
import { disasterSlotState, isCurrentTrial, isVisibleDisasterCard } from './board/disasterState'
import { useMobileTrialAbility } from './board/trialAbility'
import { adaptiveBoardToken, useInspectorFloat } from './board/useInspectorFloat'
import { useDisasterActions } from './board/useDisasterActions'
import { buildStatusTexts } from './board/statusTexts'
import { presentDice } from './board/diceValues'
import { promptExitSummary } from './board/promptExitSummary'
import { promptSelectedLabel } from './board/promptSelectedLabel'
import { isDisasterRevealEvent as isDisasterReveal, startsDisasterEffect } from './board/disasterEvents'
import { gameAction, gmAction, l12State, recentSocketWaitMs, sandboxAction } from '../net'
import GameActions from './GameActions.vue'
import VariantBoardBar from './VariantBoardBar.vue'
import { useDirectorAccess } from '../directorAccess'
import { teamAction } from '../net'
import BattleEventLog, { type LogReadingPosition } from './BattleEventLog.vue'
import BattleStackBar from './BattleStackBar.vue'
import BattleUtilityDock from './BattleUtilityDock.vue'
import BattleSpectatorSummary from './BattleSpectatorSummary.vue'
import ActionPresentationLayer from './ActionPresentationLayer.vue'
import ZoneMovementPresentationLayer from './ZoneMovementPresentationLayer.vue'
import CardStateTransitionLayer from './CardStateTransitionLayer.vue'
import TroopsRollLayer from './TroopsRollLayer.vue'
import BoardTargetLine from './BoardTargetLine.vue'
import AttackConnectionPresentationLayer from './AttackConnectionPresentationLayer.vue'
import { cardEffectPresentationCards, effectResultPresentationFactContinuation, entryEffectContinuationTransaction, entryPresentationTransactionKey, isCardEffectPresentationEvent, movingZoneFaces } from './visualTransitionProjection'
import { effectResultPresentationText, factionRuneText, moraleFlipResultText } from './effectResultPresentation'
import CombatMotionPresentationLayer from './CombatMotionPresentationLayer.vue'
import TroopsDeltaFloats from './TroopsDeltaFloats.vue'
import DrawFlightLayer from './DrawFlightLayer.vue'
import { useL12EventAudio } from './useL12EventAudio'
import DeckPulseLayer from './DeckPulseLayer.vue'
import GraveyardOverlay from './GraveyardOverlay.vue'
import { useBattleCardDisplay } from './battleCardDisplay'
import BattleWindowActions from './BattleWindowActions.vue'
import HandArea from './HandArea.vue'
import MobileHandDrawer from './MobileHandDrawer.vue'
import { l12AnimationDuration } from '../audioPreferences'
import MasterOverlay from './MasterOverlay.vue'
import { paymentDockInstruction, promptDockPrototypeEnabled } from './promptDockAdmission'
import PhaseTrack from './PhaseTrack.vue'
import { battlePlayerConnection } from './battlePlayerConnection'
import { matInteraction, type BoardMode } from './board/matInteraction'
import PlayerMat from './PlayerMat.vue'
import PlayerTurnClock from './PlayerTurnClock.vue'
import { providePassiveWaitClock } from './board/passiveWaitClock'
import OperationDeadlineNotice from './OperationDeadlineNotice.vue'
import BattlePlayerIdentity from './BattlePlayerIdentity.vue'
import PhasePlayback from './PhasePlayback.vue'
import PromptBoundary from './PromptBoundary.vue'
import PromptOverlay from './PromptOverlay.vue'
import { battlefieldSlotLabel, battlefieldTargetLabel, canShowCardFace, createInspectorResolver, findBattlefieldTarget } from './battlefieldTargetPresentation'
import { battleActionActorPresentation, battleActionDirectSubmitStatus, battleActionSelectionRange, battleActionSelectionStatus } from './battleActionPresentation'
import type { SingleCardPickerItem } from '../SingleCardPicker.vue'
// Only replacing a custom disaster needs the full catalog.
const SingleCardPicker = defineAsyncComponent(() => import('../SingleCardPicker.vue'))
import CardImage from '../CardImage.vue'
import CardDetailContent from '../CardDetailContent.vue'
import InspectorArtDialog from './InspectorArtDialog.vue'
import type { DeckCard } from '../decks'
import { getFactionPresentation } from '../factionPresentation'
import { alternateArtApi, type AlternateArt } from '../platform'
import { battleGalleryDetailDemand, createBattleGalleryReader } from './battleGalleryRead'
import { landscapeTeleportTarget, viewportRect } from '../mobileViewport'
import { useBattleViewportLayout } from './battleViewportLayout'
import { createPresentationSequenceCoordinator, type PresentationReservation } from './presentationSequenceCoordinator'
import { compactRevealReceipt, continuationReadingMs } from './publicRevealReceipt'
import { createPublicRevealPresentationTracker, findLinkedPublicContinuationParent, canShareRevealCaption, publicRevealSummary, type RevealCaption, type RevealPayments } from './publicRevealPresentation'

type GmPlacementRequest = {
  type: 'placeCard' | 'playHandCard'
  targetPlayer: number
  cardId?: string
  cardInstanceId?: string
  cardName: string
  cardType: string
  triggerEffects: boolean
}
const props = withDefaults(defineProps<{
  game: GameState
  readOnly?: boolean
  revealBothHands?: boolean
  refereeLiveView?: boolean
  spectatorLiveView?: boolean
  replayFirstPlayer?: number
  replayFocusCard?: Card | null
  replayPlaybackSpeed?: number | null
  gmPlacement?: GmPlacementRequest | null
  gmPanelOpen?: boolean
}>(), { readOnly: false, revealBothHands: false, refereeLiveView: false, spectatorLiveView: false, replayFocusCard: null, replayPlaybackSpeed: null, gmPlacement: null, gmPanelOpen: false })
const emit = defineEmits<{ gmPlacementResolved: []; settings: []; replayPresentationChange: [busy: boolean]; presentationChange: [busy: boolean] }>()
// A presentation or pointer update must not invalidate the entire combat log.
// Preserve both player order and the original public names across revisions.
const logPlayerNames = computed<string[]>((previous) => {
  const players = props.game.players
  return previous && previous.length === players.length && players.every((player, i) => previous[i] === player.name)
    ? previous : players.map(player => player.name)
})
const logFirstPlayer = computed(() => props.replayPlaybackSpeed == null ? props.game.firstPlayer : props.replayFirstPlayer)
const pendingCombatId = computed(() => props.game.phase === 'Defense' ? props.game.pendingDefense?.combatId : undefined)
const neutralLogView = computed(() => props.spectatorLiveView || props.refereeLiveView
  || props.revealBothHands || (!props.readOnly && l12State.gmEnabled))
// Preserve the desktop hierarchy while allowing the whole board to become
// genuinely denser on smaller canvases. Full inverse scaling made text remain
// physically constant and therefore grow out of proportion to cards/zones.
// Ordinary play and spectating share the same composition. Preserve dedicated
// replay controls, team status bars and sandbox tools in their reserved areas.
const fullTable = computed(() => !l12State.gmEnabled && !props.game.variant)
const stageSize = computed(() => l12State.gmEnabled
  ? { width: 2304, height: 1296 }
  : fullTable.value ? { width: 2048, height: 1152, fullTable: true, replay: props.replayPlaybackSpeed != null }
  : { width: 2048, height: 1264 })
const mobileClockHost = ref<HTMLElement | null>(null)
const portraitDock = ref(false)
const {
  scale,
  compactViewport,
  mobileLandscapeViewport,
  useMarkerRail,
  handThumbnail,
} = useBattleViewportLayout({
  stageSize,
  gmPanelOpen: () => props.gmPanelOpen,
  afterUpdate: () => window.requestAnimationFrame(() => {
    portraitDock.value = document.documentElement.hasAttribute('data-l12-battle-portrait')
    updateInspectorFloatRect()
    // 浮动详情的 transform 在本帧才写入，必须等 Vue 提交后再同步覆盖层。
    void nextTick(() => promptOverlayRef.value?.measurePromptDock())
    measureRecordDock()
  }),
})
const { shortCards, hold: holdCardDisplay } = useBattleCardDisplay(mobileLandscapeViewport)
// A single stable binding lets Vue skip the style patch on unrelated
// revisions. Rewriting these inherited variables restyles the whole board.
const boardStageBindings = computed(() => ({
  class: 'board-stage',
  style: stageStyle(stageSize.value, scale.value),
}))
function stageStyle(stageSize: { width: number; height: number }, scale: number) {
  return {
    width: `${stageSize.width}px`,
    height: `${stageSize.height}px`,
    transform: `scale(${scale})`,
    '--l12-board-unit': `${1 / Math.max(.4, Math.min(1, scale))}px`,
    '--l12-board-copy': `${adaptiveBoardToken(13, scale)}px`,
    '--l12-board-meta': `${adaptiveBoardToken(11, scale)}px`,
    '--l12-board-micro': `${adaptiveBoardToken(9, scale)}px`,
    '--l12-effect-copy': `${adaptiveBoardToken(13, scale)}px`,
  }
}
const upperMarkerHost = ref<HTMLElement | null>(null)
const lowerMarkerHost = ref<HTMLElement | null>(null)
function hasMasterMarkers(player: typeof props.game.players[number]) {
  return player.faction === 'otherworld' || Boolean(player.specialZones?.canopicTrack?.length)
}
const mobileRecordOpen = ref(false)
const mobileRecordMinimized = ref(false)
const mobileLog = ref<InstanceType<typeof BattleEventLog> | null>(null)
const savedReading = ref<LogReadingPosition>()
watch(mobileRecordOpen, async open => {
  if (!open) savedReading.value = mobileRecordMinimized.value ? mobileLog.value?.readingPosition() : undefined
  await nextTick()
  if (typeof document === 'undefined' || open !== mobileRecordOpen.value || !mobileLandscapeViewport.value) return
  if (open) focusDialog(document.querySelector('.mobile-record-overlay:not(.mobile-morale-overlay)'))
  else if (!document.querySelector('.l12-prompt-overlay .prompt-choice-panel'))
    document.querySelector<HTMLElement>(mobileRecordMinimized.value ? '.mobile-record-restore' : '.mobile-record-trigger')?.focus()
})
const passiveWaitTarget = ref<HTMLElement | null>(null)
const passiveWaitClock = providePassiveWaitClock()
const mobileMoralePickerOpen = ref(false)
const mobileMoralePickerMinimized = ref(false)
const mobileMoraleReason = ref('')
// On phones the card face stays intentionally compact. The independent left
// drawer is opened only through its persistent handle, keeping a card tap safe.
const mobileInspectorOpen = ref(false)
const selectedId = ref<string | null>(null)
const focusCard = ref<Card | null>(null)
const promptAutoFocusCard = ref<Card | null>(null)
// A hovered card can outlive the snapshot that authorized it, even when
// the instance stays in the same slot. Recheck before resolving any artwork.
const resolveInspector = createInspectorResolver()
function inspectableFace(card: Card | null) {
  return resolveInspector(props.game.players, card)
}
const explicitFace = computed(() => inspectableFace(focusCard.value))
const inspectorFocusCard = computed(() => focusCard.value ?? promptAutoFocusCard.value ?? targetSource.value)
const inspectorFace = computed(() => inspectableFace(inspectorFocusCard.value))
const publicAlternateArts = ref<AlternateArt[]>([])
const galleryViewportReady = ref(false)
const publicGalleryRead = createBattleGalleryReader(() => alternateArtApi.gallery(),
  arts => { publicAlternateArts.value = arts })
watch(() => galleryViewportReady.value ? battleGalleryDetailDemand(mobileLandscapeViewport.value, mobileInspectorOpen.value,
  explicitFace.value, inspectorFace.value) : null, card => {
  if (card) void publicGalleryRead.read()
}, { immediate: true })
type BattleDetailCard = DeckCard & { artist?: string }
function presentationImageIdentity(value?: string | null) {
  const normalized = value?.trim() ?? ''
  if (!normalized) return ''
  if (normalized.toLowerCase().startsWith('l12-card-id:')) return normalized.toLowerCase()
  try { return new URL(normalized, window.location.origin).href }
  catch { return normalized }
}
function visibleAlternateArt(card: Card) {
  const visibleImage = presentationImageIdentity(card.imageUrl)
  if (!visibleImage || card.hidden) return undefined
  return publicAlternateArts.value.find(art => art.active && art.kind !== 'gallery-card'
    && art.baseCardId.toLowerCase() === card.cardId.toLowerCase()
    && [art.imageUrl, art.cardImageId ? `l12-card-id:${art.cardImageId}` : '']
      .some(image => presentationImageIdentity(image) === visibleImage))
}
const focusDetailCard = computed<BattleDetailCard | null>(() => {
  const card = inspectorFace.value
  if (!card) return null
  const alternateArt = visibleAlternateArt(card)
  const master = card.cardType === 'master'
    ? props.game.players.find(player => player.master.masterId === card.cardId)?.master
    : undefined
  return {
    id: card.cardId,
    number: card.cardId,
    nameZh: card.name,
    cardType: card.cardType,
    isCounterTactic: card.isCounterTactic,
    product: '',
    faction: card.faction,
    imageUrl: card.imageUrl,
    cost: card.hasPrintedCost === false ? undefined : (card.currentCost ?? card.cost),
    hp: master?.hp,
    troops: card.cardType === 'legion' ? card.troops : undefined,
    disasterLevel: card.disasterLevel || undefined,
    trialValue: card.trialValue || undefined,
    traits: card.traits ?? [],
    profession: card.profession,
    effect: card.effectText,
    artist: alternateArt?.artist || undefined,
    collaboration: alternateArt?.collaboration || undefined,
  }
})
const inspectorAnchor = ref<HTMLElement | null>(null)
const recordPanel = ref<HTMLElement | null>(null)
const promptOverlayRef = ref<InstanceType<typeof PromptOverlay> | null>(null)
const inspectorFloatStyle = ref<Record<string, string>>({})
watch(() => props.replayFocusCard, card => {
  if (props.readOnly) focusCard.value = card ?? null
}, { immediate: true })
const mode = ref<BoardMode>('play')
const mulliganIds = ref<string[]>([])
function keepAllMulligan() {
  mulliganIds.value = []
  freeCommand('mulligan')
}
const defenseIds = ref<string[]>([])
const supportIds = ref<string[]>([])
// A folded inspector keeps its seat but no longer owns the screen. Selecting
// the same seat again must reopen it, even when the seat index did not change.
function inspectionSeat() {
  const current = ref<number | null>(null)
  const folded = ref(false)
  const seat = computed({
    get: () => current.value,
    set: (index: number | null) => { current.value = index; folded.value = false },
  })
  return { seat, folded }
}
const { seat: graveyardPlayer, folded: graveyardFolded } = inspectionSeat()
const playArmed = ref(false)
const { seat: masterPlayerIndex, folded: masterFolded } = inspectionSeat()
const viewingMaster = computed(() => masterPlayerIndex.value !== null && !masterFolded.value)
const viewingSeat = computed(() => viewingMaster.value || (graveyardPlayer.value !== null && !graveyardFolded.value))
const boardTargetIds = ref<string[]>([])
const paymentResourceIds = ref<string[]>([])
const boardControlMinimized = ref(false)
const inlinePromptInfoOpen = ref(false)
const inlinePromptInfoTrigger = ref<HTMLButtonElement | null>(null)
const inlinePromptInfoClose = ref<HTMLButtonElement | null>(null)
function openInlinePromptInfo() {
  inlinePromptInfoOpen.value = true
  void nextTick(() => inlinePromptInfoClose.value?.focus())
}
function closeInlinePromptInfo() {
  inlinePromptInfoOpen.value = false
  void nextTick(() => inlinePromptInfoTrigger.value?.focus())
}
const combatDecisionMinimized = ref(false)
const inspectionLayerMinimized = computed(() => promptMinimized.value || boardControlMinimized.value || mobileMoralePickerMinimized.value || combatDecisionMinimized.value)
const graveyardInspectionAllowed = computed(() => !(props.game.prompts?.length ?? 0) || inspectionLayerMinimized.value)
const phasePlaybackPhase = ref<Phase | null>(null)
const hiddenRevealCard = ref<Card | null>(null)
type PublicRevealPresentation = {
  captions: RevealCaption[]
  ownerKey: string
  sequence: number
  cards: Card[]
  text: string
  kind: 'full-card' | 'entry-continuation' | 'fact-continuation' | 'linked-public-continuation'
  transactionKey?: string
  group?: string
}
type PublicRevealQueueItem = {
  sequence: number
  cards: Card[]
  text: string
  linkedContinuationTexts: string[]
  mergedCaptions: RevealCaption[]
  event: ActionEvent
  linkedPublicContinuation: boolean
  reservation: PresentationReservation
}
const publicReveal = ref<PublicRevealPresentation | null>(null)
const publicRevealElement = ref<HTMLElement | null>(null)
const publicRevealFaces = computed(() => {
  const reveal = publicReveal.value
  return reveal ? reveal.cards.map(card => ({ card, ownerKey: reveal.ownerKey })) : []
})
type DiceReveal = ReturnType<typeof presentDice> & { sequence: number; text: string; afterDisaster: boolean }
const diceReveal = ref<(DiceReveal & { animatedValues: number[]; settled: boolean }) | null>(null)
const customDisasterSlot = ref<number | null>(null)
const promptMinimized = ref(false)
const activeCounter = computed(() => promptMinimized.value ? undefined : promptOverlayRef.value?.counter)
watch(() => activeCounter.value?.card.instanceId, (id, previous) => {
  if (id) focusCard.value = activeCounter.value?.card ?? null
  else if (previous && focusCard.value?.instanceId === previous) focusCard.value = null
})
const responseTargetIds = ref<string[]>([])
// 已声明效果的公开目标：按通行规则，效果选定对象后即为已知信息，
// 对方在决定是否响应时必须在场面上看到这些对象的高亮（用户裁定 2026-12-11）。
const declaredPublicTargetIds = computed(() => {
  const ids = new Set<string>()
  for (const item of props.game.effectStack ?? []) {
    for (const id of item.publicTargetIds ?? []) if (id) ids.add(id)
  }
  return [...ids]
})
const hasBlockingPrompt = computed(() => Boolean((props.game.prompts?.length ?? 0) > 0 || props.game.waitingPrompt))
// 仅兜底（用户 2026-11-27 裁定）：服务端投影已把账号当前名写进 game.players[].name，
// 改名后下一帧就生效；这里只在房间状态比快照更新时优先取房间名，没有房间信息就回落快照。
// 不要把这里当成名字的唯一真相源。
const boardPlayerNames = computed(() => props.game.players.map((player, index) => {
  const live = l12State.room?.players?.find(entry => entry.playerIndex === index)?.name
  return (live && live.trim()) || player.name
}))
const lastHiddenRevealSequence = ref(0)
const lastPublicRevealSequence = ref(0)
const lastDiceSequence = ref(0)
const publicRevealQueue: PublicRevealQueueItem[] = []
const diceRevealQueue: DiceReveal[] = []
const dicePresentationPending = ref(false)
const replayZonePresentationBusy = ref(false)
const replaySequencePresentationBusy = ref(false)
const replayCombatPresentationBusy = ref(false)
const combatPresentationBusy = ref(false)
const presentationReservationEpoch = ref(0)
const presentationVisualOwnerKeys = ref<ReadonlySet<string>>(new Set())
function updatePresentationVisualOwnership(instanceId: string, owned: boolean) {
  const next = new Set(presentationVisualOwnerKeys.value)
  if (owned) next.add(instanceId)
  else next.delete(instanceId)
  presentationVisualOwnerKeys.value = next
}
const cardPresentationCoordinator = createPresentationSequenceCoordinator(
  busy => { replaySequencePresentationBusy.value = busy },
  updatePresentationVisualOwnership,
  () => { presentationReservationEpoch.value++ },
)
const publicRevealPresentationTracker = createPublicRevealPresentationTracker()
const revealPayments: RevealPayments = new Map()
let publicRevealWaiting = false
let publicRevealWaitingReservation: PresentationReservation | null = null
type PublicRevealOwnerLifecycle = {
  key: string
  release: () => void
  mounted: boolean
  retiring: boolean
  readUntil?: number
}
let publicRevealOwner: PublicRevealOwnerLifecycle | null = null
const publicRevealReadyInstanceIds = ref<ReadonlySet<string>>(new Set())
let hiddenRevealTimer: ReturnType<typeof setTimeout> | null = null
let publicRevealTimer: ReturnType<typeof setTimeout> | null = null
let diceRollTimer: ReturnType<typeof setInterval> | null = null
let diceSettleTimer: ReturnType<typeof setTimeout> | null = null
let diceHideTimer: ReturnType<typeof setTimeout> | null = null
let presentationEpoch = 0
let presentationBaselineMatchId = props.game.matchId
let publicRevealOwnerSerial = 0
// Explanation cards are independent reading surfaces. Their lifecycle only
// tracks image readiness; physical card visibility belongs to physical owners.
function resetPublicRevealCardReadiness() {
  publicRevealReadyInstanceIds.value = new Set()
}
function markPublicRevealCardReady(ownerKey: string, card: Card, source: { kind: string }) {
  if (source.kind === 'placeholder'
    || publicRevealOwner?.key !== ownerKey || publicRevealOwner.retiring
    || publicReveal.value?.ownerKey !== ownerKey
    || !publicReveal.value.cards.some(item => item.instanceId === card.instanceId)) return
  const ready = new Set(publicRevealReadyInstanceIds.value)
  ready.add(card.instanceId)
  publicRevealReadyInstanceIds.value = ready
}
function markPublicRevealMounted(ownerKey: string) {
  if (publicRevealOwner?.key === ownerKey && !publicRevealOwner.retiring)
    publicRevealOwner.mounted = true
}
function onPublicRevealMounted(vnode: VNode) {
  const element = vnode.el
  if (element instanceof HTMLElement)
    markPublicRevealMounted(element.dataset.presentationOwnerKey ?? '')
}
function finalizePublicReveal(ownerKey: string) {
  const owner = publicRevealOwner
  if (!owner || owner.key !== ownerKey || !owner.retiring) return
  resetPublicRevealCardReadiness()
  publicRevealOwner = null
  owner.release()
  void showNextPublicReveal()
}
function canScalePublicRevealExit() {
  return ordinaryEntryPlayer.value != null && !combatPresentationBusy.value && !modalPresentationPaused.value
}
function preparePublicRevealExit(ownerKey: string) {
  const reveal = publicReveal.value
  const element = publicRevealElement.value
  if (!element || element.dataset.presentationOwnerKey !== ownerKey || reveal?.ownerKey !== ownerKey
    || !canScalePublicRevealExit()) return
  // Full cards own faces, continuations own text. Ignore mismatched displays.
  if ((reveal.kind === 'full-card') !== (reveal.cards.length > 0)) return
  // Captions may have merged since the timer started. Keep the whole group at
  // normal speed if any part belongs to combat or a response.
  if (reveal.captions.some(({ event }) => event.playerCombat || event.type === 'effect-response'
    || /^(attack|defense|support|combat)(-|$)/.test(event.type)
    || /^(attack|defense|support|combat)(-|$)/.test(event.playerLogTiming ?? ''))) return
  const duration = l12AnimationDuration(240)
  if (duration === 0) element.style.transition = 'none'
  else if (duration < 240) element.style.transitionDuration = `${duration}ms`
}
function finishPublicReveal(element: Element) {
  const ownerKey = element instanceof HTMLElement ? element.dataset.presentationOwnerKey : undefined
  if (ownerKey) finalizePublicReveal(ownerKey)
}
function retirePublicReveal(ownerKey: string) {
  const owner = publicRevealOwner
  if (!owner || owner.key !== ownerKey || owner.retiring) return
  owner.retiring = true
  if (publicRevealTimer) clearTimeout(publicRevealTimer)
  publicRevealTimer = null
  if (publicReveal.value?.ownerKey === ownerKey) publicReveal.value = null
  if (owner.mounted) return
  void nextTick(() => finalizePublicReveal(ownerKey))
}
function resetCardPresentations() {
  presentationEpoch++
  if (hiddenRevealTimer) clearTimeout(hiddenRevealTimer)
  if (publicRevealTimer) clearTimeout(publicRevealTimer)
  if (diceRollTimer) clearInterval(diceRollTimer)
  if (diceSettleTimer) clearTimeout(diceSettleTimer)
  if (diceHideTimer) clearTimeout(diceHideTimer)
  hiddenRevealTimer = null
  publicRevealTimer = null
  diceRollTimer = null
  diceSettleTimer = null
  diceHideTimer = null
  hiddenRevealCard.value = null
  publicReveal.value = null
  resetPublicRevealCardReadiness()
  diceReveal.value = null
  const revealOwner = publicRevealOwner
  publicRevealOwner = null
  revealOwner?.release()
  publicRevealWaitingReservation?.cancel()
  publicRevealWaitingReservation = null
  publicRevealWaiting = false
  for (const item of publicRevealQueue) item.reservation.cancel()
  publicRevealQueue.length = 0
  diceRevealQueue.length = 0
  dicePresentationPending.value = false
  cardPresentationCoordinator.reset()
  publicRevealPresentationTracker.reset()
  revealPayments.clear()
  useL12EventAudio(() => props.game.recentEvents)
  const baseline = Math.max(0, ...(props.game.recentEvents ?? []).map(event => event.sequence))
  // 同一局内的重置（重连、快照恢复、回放拖拽）只允许把已播放序号往前推：
  // 新快照的 recentEvents 窗口更短时，直接赋值会让序号回退，
  // 已播过的卡牌登场/效果动画会被再次入队，看起来就是"播放两次"。
  const resetMatchId = props.game.matchId
  const newMatch = resetMatchId !== presentationBaselineMatchId
  presentationBaselineMatchId = resetMatchId
  lastHiddenRevealSequence.value = newMatch ? baseline : Math.max(lastHiddenRevealSequence.value, baseline)
  lastPublicRevealSequence.value = newMatch ? baseline : Math.max(lastPublicRevealSequence.value, baseline)
  lastDiceSequence.value = newMatch ? baseline : Math.max(lastDiceSequence.value, baseline)
}
const cardPresentationBusy = computed(() => Boolean(hiddenRevealCard.value || publicReveal.value || diceReveal.value
  || dicePresentationPending.value || replayZonePresentationBusy.value || replaySequencePresentationBusy.value
  || combatPresentationBusy.value))
// pendingAction covers the authority round-trip; cardPresentationBusy covers
// the same transaction's visible client handoff after that round-trip. Only
// genuinely free actions use the combined gate. Prompt and defense continuations
// keep dedicated structural paths so a paused presentation cannot deadlock them.
const freeActionBusy = computed(() => Boolean(l12State.pendingAction || cardPresentationBusy.value))
const replayCardPresentationBusy = computed(() => Boolean(props.replayPlaybackSpeed && (
  hiddenRevealCard.value || publicReveal.value || replayZonePresentationBusy.value || replaySequencePresentationBusy.value || replayCombatPresentationBusy.value
)))
const synchronizingAuthoritySnapshot = computed(() => !props.replayPlaybackSpeed
  && l12State.status === 'connecting' && l12State.recoveryPhase !== 'snapshot-acknowledged')
// Recovery phases in which the socket is demonstrably not carrying our authority.
// 'idle' is deliberately excluded: visual contract fixtures mount this board with
// no socket at all, and a board that never connected is not "suspended". Once a
// connection drops, net.ts sets status 'offline' and one of these phases, so the
// board must stop pretending it can still accept actions.
const unavailableRecoveryPhases = ['disconnected', 'snapshot-mismatch', 'opening-websocket', 'authenticating', 'session-claimed', 'snapshot-received']
const boardInteractionSuspended = computed(() => !props.replayPlaybackSpeed
  && unavailableRecoveryPhases.includes(l12State.recoveryPhase))
let stopObserving: (() => void) | undefined
watch(() => !props.readOnly && !props.replayPlaybackSpeed, active => {
  stopObserving?.()
  stopObserving = active ? observeBoardBusy(() => freeActionBusy.value || boardInteractionSuspended.value) : undefined
}, { immediate: true })
onBeforeUnmount(() => stopObserving?.())
let presentationBoundaryMatchId = props.game.matchId
let presentationBoundaryRevision = props.game.revision
watch(() => [props.game.matchId, props.game.revision, synchronizingAuthoritySnapshot.value,
  props.replayPlaybackSpeed] as const, ([matchId, revision, synchronizing, playbackSpeed]) => {
  const resetFacts = matchId !== presentationBoundaryMatchId || synchronizing
    || Boolean(playbackSpeed && revision < presentationBoundaryRevision)
  if (resetFacts) {
    resetCardPresentations()
  }
  presentationBoundaryMatchId = matchId
  presentationBoundaryRevision = revision
}, { flush: 'sync' })
watch(replayCardPresentationBusy, busy => emit('replayPresentationChange', busy), { immediate: true })
watch(cardPresentationBusy, busy => emit('presentationChange', busy), { immediate: true })

function cardRevealDuration() {
  if (!props.replayPlaybackSpeed) return l12AnimationDuration(3000, 700)
  return Math.max(300, Math.round(l12AnimationDuration(1600, 420) / props.replayPlaybackSpeed))
}
function publicRevealDuration(kind: PublicRevealPresentation['kind']) {
  if (kind === 'fact-continuation' || kind === 'entry-continuation' || kind === 'linked-public-continuation') {
    const budget = continuationReadingMs(publicReveal.value?.text ?? '')
    if (!props.replayPlaybackSpeed) return l12AnimationDuration(budget, 260)
    return Math.max(160, Math.round(l12AnimationDuration(budget - 300, 220) / props.replayPlaybackSpeed))
  }
  return cardRevealDuration()
}
const { wide: variantWide } = useDirectorAccess()
const team = computed(() => !props.readOnly && props.game.variant && l12State.teamFrame?.matchId === props.game.matchId
  && l12State.teamFrame.me === props.game.you ? l12State.teamFrame : null)
const teammateActing = computed(() => team.value?.state.owner != null && team.value.state.owner !== props.game.you)
function playersShareTurn(a: number, b: number) {
  const sides = props.game.variant?.seats
  return sides ? sides[a] === sides[b] : a === b
}
function otherSide(player: number) {
  const sides = props.game.variant?.seats
  return sides ? sides.findIndex(s => s !== sides[player]) : 1 - player
}
const variantSandbox = computed(() => Boolean(!props.readOnly && props.game.variant && l12State.room?.sandbox))
const sandboxSeat = ref(0)
watch(() => props.game.matchId, () => { sandboxSeat.value = 0 })
function switchSandboxSeat(index: number) {
  if (!variantSandbox.value || !props.game.players[index] || l12State.pendingAction) return
  clearOrdinaryInteractionState()
  defenseIds.value = []
  supportIds.value = []
  mulliganIds.value = []
  sandboxSeat.value = index
}
const controlledPlayerIndex = computed(() => {
  if (variantSandbox.value) return sandboxSeat.value
  if (props.readOnly || !l12State.gmEnabled) return props.game.you
  const pendingPrompt = props.game.prompts?.[0]
  if (pendingPrompt) return pendingPrompt.playerIndex
  if (props.game.phase === 'Mulligan')
    return props.game.players.find(player => !player.mulliganDone)?.playerIndex ?? props.game.activePlayer
  if (props.game.phase === 'Defense' && props.game.pendingDefense?.stage === 'DefenseChoice')
    return otherSide(props.game.pendingDefense.attackerPlayer)
  return props.game.activePlayer
})
watch(() => [props.game.matchId, props.game.revision, variantSandbox.value, l12State.pendingAction] as const, () => {
  if (!variantSandbox.value || l12State.pendingAction) return
  const next = props.game.prompts?.[0]?.playerIndex
  if (next != null && !props.game.prompts?.some(p => p.playerIndex === sandboxSeat.value))
    switchSandboxSeat(next)
  else if (next == null && props.game.phase === 'Mulligan' && props.game.players[sandboxSeat.value]?.mulliganDone) {
    const pending = props.game.players.find(player => !player.mulliganDone)
    if (pending) switchSandboxSeat(pending.playerIndex)
  }
}, { flush: 'post' })
onMounted(() => {
  const initial = props.game.prompts?.[0]?.playerIndex
    ?? (props.game.phase === 'Mulligan' ? props.game.players.find(p => !p.mulliganDone)?.playerIndex : undefined)
  if (variantSandbox.value && initial != null && initial !== sandboxSeat.value) switchSandboxSeat(initial)
})
const me = computed(() => props.game.players[controlledPlayerIndex.value])
const enemy = computed(() => props.game.players[otherSide(controlledPlayerIndex.value)])
// Standard sandbox keeps its orientation. Variant sandbox follows the explicitly controlled seat.
const viewMe = computed(() => props.game.players[variantSandbox.value ? sandboxSeat.value : props.game.you])
const viewEnemy = computed(() => props.game.players[otherSide(viewMe.value.playerIndex)])
const noMatTargets: string[] = []
function matFaces(side: typeof viewMe) {
  return computed<ReturnType<typeof movingZoneFaces>>(previous => {
    const next = movingZoneFaces(side.value, props.game.recentEvents ?? [], presentationVisualOwnerKeys.value)
    return previous && previous.master === next.master && previous.library === next.library
      && previous.graveyard === next.graveyard ? previous : next
  })
}
const myMovingFaces = matFaces(viewMe)
const enemyMovingFaces = matFaces(viewEnemy)
// Phones keep one hand lane. Interactive GM sandbox follows the controlled actor;
// ordinary players and every read-only view keep the observing player's hand there.
const mobilePrimaryHandPlayerIndex = computed(() => !props.readOnly && l12State.gmEnabled
  ? controlledPlayerIndex.value
  : viewMe.value.playerIndex)
const showBothHands = computed(() => props.readOnly && (props.revealBothHands || props.refereeLiveView))
const myBadge = computed(() => props.game.playerBadges?.find(item => item.playerIndex === viewMe.value.playerIndex))
const enemyBadge = computed(() => props.game.playerBadges?.find(item => item.playerIndex === viewEnemy.value.playerIndex))
const playerConnection = (playerIndex: number) => battlePlayerConnection(l12State, playerIndex)
const connectionLabel = (playerIndex: number) => {
  const connected = playerConnection(playerIndex)
  return connected === null ? (props.readOnly ? '记录快照' : '状态同步中') : connected ? '在线' : '已断开'
}
const factionLabel = (faction: string) => getFactionPresentation(faction).label
function isControlledPlayer(playerIndex: number) { return playerIndex === controlledPlayerIndex.value }
const defenseTargetType = computed(() => props.game.pendingDefense?.stage === 'DefenseChoice'
  ? props.game.pendingDefense.target.type : null)
const teamMain = computed(() => props.game.phase === 'Main'
  && playersShareTurn(props.game.activePlayer, controlledPlayerIndex.value))
const isMyMain = computed(() => teamMain.value && !teammateActing.value)
const ordinaryEntryPlayer = computed(() => !props.readOnly && !props.replayPlaybackSpeed
  && props.game.phase === 'Main' && !hasBlockingPrompt.value && !props.game.pendingDefense
  && !props.game.effectStack?.length && !l12State.gmEnabled && !l12State.spectating
  ? props.game.activePlayer : undefined)
const {
  card: mobileTrialAbilityCard, entries: mobileTrialAbilityEntries, minimized: mobileTrialAbilityMinimized,
  enabled: mobileTrialActionsEnabled,
  open: openMobileTrialAbility, close: closeMobileTrialAbility, disabled: mobileTrialAbilityDisabled,
  title: mobileTrialAbilityTitle, activate: activateMobileTrialAbility,
} = useMobileTrialAbility(props, {
  canInspect: seat => mobileLandscapeViewport.value && isControlledPlayer(seat) && !hasBlockingPrompt.value,
  canActivate: () => isMyMain.value && !freeActionBusy.value,
  blockedReason(seat) {
    if (!isControlledPlayer(seat)) return '当前仅可查看'
    if (!isMyMain.value) return '仅在我方主要阶段可以发动'
    if (hasBlockingPrompt.value) return '请先完成当前提示'
    if (l12State.pendingAction) return '上一操作正在处理中'
    if (cardPresentationBusy.value) return '当前演示尚未结束'
    return ''
  },
  activate: activateAbilityFor,
})
function selectMobileTrialFor(playerIndex: number, card: Card) {
  selectPublicCardFor(playerIndex, card)
  openMobileTrialAbility(playerIndex, card)
}
const activeMorale = computed(() =>
  me.value.spendableResourceCount ?? (me.value.morale.filter(card => !card.tapped).length
  + (me.value.temporaryMorale ?? 0)
  + (props.game.activePlayer === me.value.playerIndex
    ? me.value.field.flat().filter(card => card?.cardId === 'S01-0212' && !card.tapped && !card.hidden).length : 0)),
)
const isCounter = (card?: Card | null) => isCounterTacticCard(card)
const isInfiltrator = (card?: Card | null) => card?.cardId === 'S01-0004'
const promotionFoundationIdsFor = (card: Card) => me.value.promotionOptions?.[card.instanceId] ?? []
const canPromote = (card: Card) => promotionFoundationIdsFor(card).length > 0
const playableIds = computed(() => {
  if (!isMyMain.value || hasBlockingPrompt.value) return []
  const hasLegionDestination = me.value.field.some((row, rowIndex) => isLegionPlacementRowAllowed(rowIndex)
    && row.some(card => !card || canReplaceOwnCoveredCounter(card, me.value.playerIndex, controlledPlayerIndex.value, rowIndex)))
  const hasInfiltratorDestination = hasLegionDestination || enemy.value.field.some(row => row.some(card => !card))
  return (me.value.hand ?? [])
    .filter(card => !card.playBlockedReason)
    .filter(card => !(props.game.activeDisaster?.cardId === 'S02-DS01' && card.cardType === 'legion'
      && card.profession && card.profession === me.value.libraryTop?.profession))
    .filter(card => canPromote(card) || ((card.minimumPlayCost ?? card.playCost ?? card.currentCost ?? card.cost) <= activeMorale.value
      && (card.cardType !== 'legion' || (isInfiltrator(card) ? hasInfiltratorDestination : hasLegionDestination))))
    .map(card => card.instanceId)
})
const selectedHandCard = computed(() => me.value.hand?.find(card => card.instanceId === selectedId.value) ?? null)
const promotionHint = computed(() => {
  if (props.readOnly || !isMyMain.value || hasBlockingPrompt.value || mode.value !== 'play' || !playArmed.value) return ''
  const card = selectedHandCard.value
  if (!card?.promotionCost || !canPromote(card)) return ''
  const { printed, paid, source } = card.promotionCost
  return `晋升 · 神力原价${printed}${source ? `，${source}减${printed - paid}` : ''}，实付${paid}`
})
const handPlacementCanReplaceCounter = computed(() => selectedHandCard.value?.cardType === 'legion' || isCounter(selectedHandCard.value))
const allowedLegionPlacementRows = computed(() => [0, 1].filter(row => (props.game.legionPlacementRows ?? [0, 1]).includes(row)))
function isLegionPlacementRowAllowed(row: number) { return allowedLegionPlacementRows.value.includes(row) }
const handPlacementRow = computed(() => isCounter(selectedHandCard.value) ? 1
  : selectedHandCard.value?.cardType === 'legion' && allowedLegionPlacementRows.value.length === 1
    ? allowedLegionPlacementRows.value[0] : null)
function seatInteraction(playerIndex: number, opponent: boolean) {
  const card = selectedHandCard.value
  return matInteraction({
    controlled: isControlledPlayer(playerIndex), blocked: hasBlockingPrompt.value,
    readOnly: props.readOnly, main: isMyMain.value, busy: freeActionBusy.value,
    combat: Boolean(combat.value), mode: mode.value, selected: Boolean(selectedId.value),
    armed: playArmed.value, gmTarget: props.gmPlacement?.targetPlayer === playerIndex,
    legion: card?.cardType === 'legion', hasRow: allowedLegionPlacementRows.value.length > 0,
    counter: isCounter(card), opposingInfiltrator: opponent && isInfiltrator(card),
  })
}
const upperInteraction = computed(() => seatInteraction(viewEnemy.value.playerIndex, true))
const lowerInteraction = computed(() => seatInteraction(viewMe.value.playerIndex, false))
const promotionFoundationTargetIds = computed(() => {
  const card = selectedHandCard.value
  return card ? promotionFoundationIdsFor(card) : []
})
const selectedAttackTargets = computed(() => selectedId.value ? (props.game.legalAttackTargets?.[selectedId.value] ?? []) : [])
const aimedTarget = ref<string | null>(null)
const previewEnabled = computed(() => mode.value === 'attack' && !!selectedId.value && isMyMain.value
  && !props.readOnly && !freeActionBusy.value && !boardInteractionSuspended.value && !hasBlockingPrompt.value
  && !props.game.pendingDefense && selectedAttackTargets.value.length > 0)
watch([previewEnabled, selectedId, controlledPlayerIndex, () => props.game.revision, () => props.game.matchId],
  () => { aimedTarget.value = null }, { flush: 'sync' })
const attackPreview = computed(() => previewEnabled.value ? previewAttack(me.value, enemy.value,
  selectedId.value, selectedAttackTargets.value, aimedTarget.value, !!props.game.variant, props.game.masterAttackPreview) : null)
function pointAtAttackTarget(event: Event) {
  if (!previewEnabled.value || ('pointerType' in event && event.pointerType === 'touch')) return
  const leaving = event.type === 'pointerout' || event.type === 'focusout'
  const node = leaving ? (event as FocusEvent).relatedTarget : event.target
  const tile = node instanceof Element ? node.closest<HTMLElement>('.formation-slot.targetable, .mini-master.targetable') : null
  if (!tile || !(event.currentTarget as HTMLElement).contains(tile)
    || tile.dataset.tutorialPlayerIndex !== String(enemy.value.playerIndex)) {
    if (leaving) aimedTarget.value = null
    return
  }
  aimedTarget.value = tile.classList.contains('mini-master') ? 'master' : tile.dataset.tutorialCardInstance ?? null
}
function cycleAttackPreview() {
  const ids = selectedAttackTargets.value
  aimedTarget.value = ids[ids.indexOf(aimedTarget.value ?? '') + 1] ?? null
}
const attackableIds = computed(() => Object.keys(props.game.legalAttackTargets ?? {}))
function promptPresentationSourceInstanceId(prompt: Prompt) {
  const candidates = [...new Set([prompt.sourceInstanceId, prompt.data?.sourceInstanceId]
    .map(value => value?.trim()).filter((value): value is string => Boolean(value)))]
  return candidates.length === 1 ? candidates[0] : null
}
const deferredEntryPromptIds = computed(() => {
  // The coordinator owns the only pending/active presentation set. Reading the
  // epoch makes this projection update when a Zone reservation starts, settles,
  // aborts or is reset without copying that lifecycle into a second registry.
  presentationReservationEpoch.value
  return new Set((props.game.prompts ?? []).filter(prompt => {
    const sourceInstanceId = promptPresentationSourceInstanceId(prompt)
    return Boolean(sourceInstanceId && cardPresentationCoordinator.reservationState({
      role: 'entry-movement', sourceInstanceId,
    }))
  }).map(prompt => prompt.promptId))
})
// Route one actionable decision at a time. Keep the server queue intact,
// including entries temporarily owned by a card animation.
const presentationPrompts = computed(() => (props.game.prompts ?? [])
  .filter(prompt => !deferredEntryPromptIds.value.has(prompt.promptId)
    && (!props.game.variant || ((!variantSandbox.value || prompt.playerIndex === controlledPlayerIndex.value)
      && !(teammateActing.value && prompt.kind === 'response')))).slice(0, 1))
const responsePlayableIds = computed(() => {
  const response = presentationPrompts.value.find(prompt => prompt.kind === 'response')
  return response?.validChoices.filter(id => id !== 'pass') ?? []
})
const handPlayableIds = computed(() => {
  if (isMyMain.value && !hasBlockingPrompt.value) return playableIds.value
  if (responsePlayableIds.value.length) return responsePlayableIds.value
  if (!hasBlockingPrompt.value && props.game.phase === 'Defense' && props.game.pendingDefense?.stage === 'DefenseChoice' && !playersShareTurn(controlledPlayerIndex.value, props.game.pendingDefense.attackerPlayer) && defenseTargetType.value === 'master')
    return (me.value.hand ?? []).filter(card => card.cardType === 'legion').map(card => card.instanceId)
  return []
})
const boardTargetPrompt = computed(() => {
  const fieldIds = new Set(props.game.players.flatMap(player => player.field.flat().filter(Boolean).map(card => card!.instanceId)))
  return presentationPrompts.value.find(prompt => {
    if (prompt.data?.choiceMode === 'mixed-board-payment') return true
    if (prompt.data?.choiceMode === 'board-target') return prompt.validChoices.filter(id => id !== 'skip').every(id => fieldIds.has(id))
    if (!['target', 'targets', 'optional-target', 'optional-targets', 'active-target'].includes(prompt.kind)) return false
    const choices = prompt.validChoices.filter(id => id !== 'skip')
    return choices.length > 0 && choices.every(id => fieldIds.has(id))
  }) ?? null
})
const boardTargetableIds = computed(() => boardTargetPrompt.value?.validChoices.filter(id => id !== 'skip') ?? [])
const distribution = computed(() => props.readOnly ? null : damagePreview(boardTargetPrompt.value, boardTargetIds.value))
const distributionFolded = computed(() => Boolean(distribution.value && boardControlMinimized.value))
const highlightedTargetIds = computed(() => distributionFolded.value ? [] : supportDefense.value ? supportIds.value : boardTargetIds.value)
const boardTargetSelectionSummary = computed(() => {
  const prompt = boardTargetPrompt.value
  if (!prompt) return ''
  const preview = distribution.value
  if (preview) return `分配预览 ${preview.assigned} / ${preview.total} · 剩余 ${preview.remaining}`
  return inlinePromptSelectionSummary(prompt, boardTargetIds.value)
})
const boardSlotPrompt = computed(() => presentationPrompts.value.find(prompt =>
  (prompt.kind === 'slot' || prompt.data?.choiceMode === 'board-slot')
  && prompt.validChoices.some(id => id !== 'skip')
  && prompt.validChoices.filter(id => id !== 'skip').every(id => /^\d+:\d+$/.test(id)),
) ?? null)
const boardSlotTargetPlayerIndex = computed(() => {
  const raw = boardSlotPrompt.value?.data?.targetPlayerIndex
  const parsed = raw === undefined ? Number.NaN : Number(raw)
  return Number.isInteger(parsed) ? parsed : controlledPlayerIndex.value
})
const resourceSelectionPrompt = computed(() => presentationPrompts.value.find(prompt =>
  prompt.kind === 'resource-payment' || prompt.data?.choiceMode === 'resource-payment'
  || prompt.kind === 'resource-return' || prompt.data?.choiceMode === 'resource-return'
  || prompt.data?.choiceMode === 'resource-selection' || prompt.data?.choiceMode === 'board-selection'
  || prompt.kind === 'target-morale',
) ?? null)
// Resource choices use the board itself, so they bypass PromptOverlay.
const allowRecordDock = promptDockPrototypeEnabled(typeof location === 'undefined' ? '' : location.search)
const paymentDock = ref<Record<string,string>>()
const handDock = ref<Record<string,string>>()
const handIds = ref<string[]>([])
const handTask = computed(() => {
  const prompt = presentationPrompts.value[0]
  if (!prompt || props.readOnly || props.gmPlacement || props.game.phase === 'Mulligan') return null
  return handDecision(prompt, controlledPlayerIndex.value,
    (me.value.hand ?? []).filter(card => canShowCardFace(card)).map(card => card.instanceId))
})
const handPrompt = computed(() => handTask.value?.prompt ?? null)
const handInstruction = computed(() => {
  const p = handPrompt.value
  if (!p) return ''
  if (!handTask.value?.discard) return p.text || promptActionText(p)
  const count = p.minChoose === p.maxChoose ? p.maxChoose : p.minChoose + '–' + p.maxChoose
  return (p.kind === 'discard-or-decline' ? '额外弃置 ' : '弃置 ') + count + ' 张手牌'
})
const handAlternative = computed(() => {
  const task = handTask.value
  if (!task?.alternate) return ''
  const { prompt, alternate } = task
  if (alternate === 'decline') return '放弃支付'
  return promptChoiceText(prompt, alternate, alternate === 'cancel' ? '返回重选' : '跳过')
})
const handConsequence = computed(() => {
  const p = handPrompt.value
  if (p?.kind === 'discard-cost') return p.presentation?.instruction?.replace(/。请选择1张手牌作为费用。$/, '') || ''
  if (p?.kind !== 'discard-or-decline') return ''
  const consequence = p.presentation?.choiceConsequences?.decline || p.presentation?.instruction || '放弃则本次防御无效'
  return consequence.replace(/^不弃置手牌，/, '放弃则').replace(/^放弃则本次/, '放弃则').replace(/。$/, '')
})
const targetDock = ref<Record<string,string>>()
const fieldDecision = computed(() => {
  const p = boardTargetPrompt.value
  if (!p || props.readOnly || p.data?.choiceMode === 'mixed-board-payment') return null
  return p
})
const targetSource = computed<Card | null>(() => {
  const p = fieldDecision.value
  if (!p) return null
  const id = promptPresentationSourceInstanceId(p)
  if (!id) return null
  const card = findBattlefieldTarget(props.game, controlledPlayerIndex.value, id)?.card
    ?? me.value.hand?.find(c => c.instanceId === id)
    ?? (me.value.relic?.instanceId === id ? me.value.relic : undefined)
  if (card && canShowCardFace(card) && (!p.sourceCardId || p.sourceCardId === card.cardId)) return card
  return null
})
const distributionSource = computed(() => {
  const p = boardTargetPrompt.value
  if (!p || !distribution.value) return ''
  if (targetSource.value) return targetSource.value.name
  const id = promptPresentationSourceInstanceId(p)
  const source = id && props.game.effectStack?.find(item => item.sourceInstanceId === id
    && (!p.sourceCardId || p.sourceCardId === item.sourceCardId))
  return (source && source.sourceName) || p.presentation?.title?.trim() || ''
})
const pickedTargets = computed(() => {
  const p = fieldDecision.value
  if (!p) return []
  return boardTargetIds.value.flatMap(id => {
    if (!p.validChoices.includes(id)) return []
    const target = findBattlefieldTarget(props.game, controlledPlayerIndex.value, id)
    if (!target) return []
    const { card, label } = target
    const known = canShowCardFace(card)
    const raw = p.data?.[`${id}:previewTroops`]
    const estimate = known && raw && /^\d{1,9}$/.test(raw) ? Number(raw) : undefined
    return [{ id, label, name: known ? card.name : '盖伏卡牌', estimate,
      troops: known && card.cardType === 'legion' ? Math.max(0, card.troops) : undefined }]
  })
})
const lastTarget = computed(() => pickedTargets.value.at(-1))
function troopsChange(target: typeof pickedTargets.value[number], compact = false) {
  const { troops, estimate } = target
  if (troops == null) return ''
  if (estimate == null) return '兵力 ' + troops
  if (estimate === troops) return (compact ? '将维持 ' : '兵力将维持 ') + troops
  const verb = estimate < troops ? '降至' : '升至'
  return (compact ? '将' : '兵力将从 ' + troops + ' ') + verb + ' ' + estimate
}
const targetNotes = computed(() => {
  const p = fieldDecision.value
  if (!p) return []
  const source = targetSource.value
  const title = inlinePromptTitle(p)
  const extra = source && title.startsWith(source.name + '：') ? title.slice(source.name.length + 1) : ''
  const lines = [extra, promptSituationCopy(p), inlinePromptInstruction(p), promptSubmissionCopy(p)]
  return [...new Set(lines.filter(text => text && text !== inlinePromptTitle(p)
    && !/^〈[^〉]+〉的效果正在等待处理。$/.test(text)
    && text !== '请选择。' && text !== '请选择本次效果的合法对象。'
    && text !== '请根据当前情况完成选择并确认。'
    && !(lastTarget.value?.estimate != null && /^选择兵力[-+−]\d+的目标$/.test(text))
    && text !== '将以所选对象继续处理效果。'))]
})
const targetLineVisible = computed(() => !distribution.value && targetSource.value && lastTarget.value && !props.game.pendingDefense
  && !boardControlMinimized.value && !boardInteractionSuspended.value && !inlinePromptInfoOpen.value
  && !mobileInspectorOpen.value && !mobileRecordOpen.value && !mobileMoralePickerOpen.value)
function resetTargets() {
  const p = fieldDecision.value
  if (p && !decisionLocked.value) {
    boardTargetIds.value = reconcileSelection(p, [])
    focusCard.value = targetSource.value
  }
}
const defenseDock = ref(false)
const defenseChoice = computed(() => !hasBlockingPrompt.value && props.game.phase === 'Defense' && props.game.pendingDefense?.stage === 'DefenseChoice'
  && !playersShareTurn(controlledPlayerIndex.value, props.game.pendingDefense.attackerPlayer) && !props.readOnly)
const masterDefense = computed(() => defenseChoice.value && defenseTargetType.value === 'master')
const supportDefense = computed(() => defenseChoice.value && defenseTargetType.value === 'legion')
function blockerBadge(playerIndex: number) {
  return masterDefense.value && isControlledPlayer(playerIndex) ? '✓' : undefined
}
function measureRecordDock() {
  const host = recordPanel.value
  const rect = allowRecordDock && !mobileLandscapeViewport.value && (resourceSelectionPrompt.value || defenseChoice.value || fieldDecision.value || handPrompt.value)
    && !props.readOnly && host?.isConnected ? host.getBoundingClientRect() : null
  const fits = rect && rect.width >= 132 && rect.height >= 175
  defenseDock.value = !!fits && defenseChoice.value && !resourceSelectionPrompt.value
  if (!defenseDock.value && !mobileLandscapeViewport.value) combatDecisionMinimized.value = false
  const dock = rect && fits ? {
    left: rect.left + 'px', width: rect.width + 'px', bottom: (window.innerHeight - rect.bottom) + 'px',
    maxHeight: rect.height + 'px',
  } : undefined
  paymentDock.value = resourceSelectionPrompt.value ? dock : undefined
  handDock.value = handPrompt.value ? dock : undefined
  if (handPrompt.value && !mobileLandscapeViewport.value) boardControlMinimized.value = false
  targetDock.value = fieldDecision.value ? dock : undefined
  if (resourceSelectionPrompt.value && !paymentDock.value && !mobileLandscapeViewport.value)
    boardControlMinimized.value = false
}
watch([recordPanel, mobileLandscapeViewport, defenseChoice, resourceSelectionPrompt, fieldDecision, handPrompt, () => props.readOnly], (_, __, cleanup) => {
  measureRecordDock()
  if (!recordPanel.value || (!resourceSelectionPrompt.value && !defenseChoice.value && !fieldDecision.value && !handPrompt.value) || typeof ResizeObserver === 'undefined') return
  const observer = new ResizeObserver(measureRecordDock)
  observer.observe(recordPanel.value)
  cleanup(() => observer.disconnect())
}, { flush:'post' })
function paymentDockSituation(prompt: Prompt) {
  const text = promptSituationCopy(prompt)
  return text === prompt.presentation?.paymentSummary?.trim() || text === inlinePromptTitle(prompt) ? '' : text
}
// Fold only known, redundant single-resource wording. Mixed costs, paid
// resources, optional ranges and additional consequences stay fully visible.
const simpleMorale = computed(() => {
  const p = resourceSelectionPrompt.value
  if (!p) return
  const ids = new Set(me.value.morale.map(item => item.instanceId))
  if (!p.validChoices.every(id => ids.has(id) || id === 'skip' || id === 'cancel')) return
  return moraleDecisionCopy(p)
})
// Only a single, fully described cost can replace the hand lane. Keep the
// existing detailed picker for combined costs, extra consequences and inspection.
const moraleDecision = computed(() => {
  const p = resourceSelectionPrompt.value
  if (props.readOnly || !p || !simpleMorale.value || (!mobileLandscapeViewport.value && !paymentDock.value)) return
  return plainMoraleDecision(p, me.value)
})
const showMoraleDecision = computed(() => Boolean(moraleDecision.value && !boardControlMinimized.value))
function resetMoraleDecision() {
  const prompt = resourceSelectionPrompt.value
  if (prompt && moraleDecision.value && !decisionLocked.value) paymentResourceIds.value = reconcileSelection(prompt, [])
}
const paymentInstruction = computed(() => {
  const prompt = resourceSelectionPrompt.value
  return prompt ? paymentDockInstruction(inlinePromptInstruction(prompt), promptSituationCopy(prompt), prompt.presentation?.paymentSummary) : ''
})
function inlinePromptRange(prompt: Prompt) {
  return battleActionSelectionRange(prompt.minChoose, prompt.maxChoose)
}
function inlinePromptActor(prompt: Prompt) {
  return battleActionActorPresentation(prompt.playerIndex, controlledPlayerIndex.value).label
}
function inlinePromptActorState(prompt: Prompt) {
  return battleActionActorPresentation(prompt.playerIndex, controlledPlayerIndex.value).state
}
function inlinePromptSelectedLabel(prompt: Prompt, id: string) {
  return promptSelectedLabel(prompt, id, {
    controlledPlayerIndex: controlledPlayerIndex.value,
    game: props.game,
    moraleChoices: mobileMoraleChoices.value,
  })
}
// Payment controls use the same inclusive count bounds for both payment and return.
function paymentProgress(prompt: Prompt, selected: number) {
  const count = battleActionSelectionStatus(selected, prompt.maxChoose)
  if (selected < prompt.minChoose) return `${count} · 还差 ${prompt.minChoose - selected} 项`
  return selected <= prompt.maxChoose ? `${count} · 可确认` : `${count} · 请改选`
}
function inlinePromptSelectionSummary(prompt: Prompt, selectedIds: string[]) {
  const count = prompt.promptId === resourceSelectionPrompt.value?.promptId
    ? paymentProgress(prompt, selectedIds.length)
    : battleActionSelectionStatus(selectedIds.length, prompt.maxChoose)
  const labels = selectedIds.map(id => inlinePromptSelectedLabel(prompt, id)).filter(Boolean)
  return labels.length ? `${count}：${labels.join('、')}` : count
}
const decisionSlots = computed(() => {
  const prompt = boardSlotPrompt.value
  if (!prompt) return []
  const side = playersShareTurn(boardSlotTargetPlayerIndex.value, controlledPlayerIndex.value) ? 'self' : 'opponent'
  return prompt.validChoices.filter(choice => choice !== 'skip').map(choice => {
    const [row, slot] = choice.split(':').map(Number)
    return { row, slot, label: battlefieldSlotLabel(side, row, slot, me.value.field[0].length) }
  }).filter(item => item.label)
})
const boardSlotChoices = computed(() => decisionSlots.value.map(item => item.label).join('、'))
const minimizedBoardTask = computed(() => {
  const prompt = boardTargetPrompt.value ?? boardSlotPrompt.value ?? resourceSelectionPrompt.value ?? handPrompt.value
  if (!prompt) return '恢复当前选择'
  if (moraleDecision.value) return `继续${moraleDecision.value.returning ? '返还' : '支付'} · ${paymentResourceIds.value.length}/${prompt.maxChoose}`
  if (distribution.value) return `恢复分配 · 剩余 ${distribution.value.remaining}`
  return `${inlinePromptBrief(prompt)}；${inlinePromptRange(prompt)}${inlinePromptPayment(prompt) ? `；${inlinePromptPayment(prompt)}` : ''}`
})
const minimizedMoraleTask = computed(() => mobilePaymentPrompt.value
  ? `${inlinePromptBrief(mobilePaymentPrompt.value)}；${inlinePromptRange(mobilePaymentPrompt.value)}${inlinePromptPayment(mobilePaymentPrompt.value) ? `；${inlinePromptPayment(mobilePaymentPrompt.value)}` : ''}`
  : '恢复士气查看')
const inlineInfoPrompt = computed(() => boardTargetPrompt.value ?? boardSlotPrompt.value ?? resourceSelectionPrompt.value ?? handPrompt.value)
function inlinePromptCurrentSummary(prompt: Prompt) {
  if (prompt.promptId === boardTargetPrompt.value?.promptId) return boardTargetSelectionSummary.value
  if (prompt.promptId === boardSlotPrompt.value?.promptId) return `可选位置：${boardSlotChoices.value}`
  if (prompt === handPrompt.value) return inlinePromptSelectionSummary(prompt, handIds.value)
  return inlinePromptSelectionSummary(prompt, paymentResourceIds.value)
}
function inlinePromptBrief(prompt: Prompt, compact = false) {
  const selected = prompt.promptId === boardTargetPrompt.value?.promptId ? boardTargetIds.value.length
    : prompt === handPrompt.value ? handIds.value.length
    : prompt.promptId === resourceSelectionPrompt.value?.promptId ? paymentResourceIds.value.length : null
  const status = selected === null
    ? battleActionDirectSubmitStatus()
    : battleActionSelectionStatus(selected, prompt.maxChoose)
  if (compact) {
    if (boardInteractionSuspended.value) return '选择已暂停'
    if (l12State.pendingAction) return '等待服务器确认'
    if (prompt === boardTargetPrompt.value && distribution.value)
      return `剩余 ${distribution.value.remaining}`
    if (selected === null) return battleActionDirectSubmitStatus()
    return prompt.maxChoose === 0 ? status : `已选 ${selected}/${prompt.maxChoose}`
  }
  return `${inlinePromptActor(prompt)} · ${inlinePromptTitle(prompt)} · ${status}`
}
function inlinePromptExitSummary(prompt: Prompt, choice: string) {
  return promptExitSummary(prompt, choice)
}
function inlinePromptConsequenceLead(prompt: Prompt) {
  return prompt.promptId === boardSlotPrompt.value?.promptId ? '选中后' : '确认后'
}
const { mobilePaymentPrompt, mixedBoardPayment, selectedPaymentIds, paymentChoiceIds,
    togglePaymentResource, confirmResourcePayment, cancelResourcePayment } = usePaymentSelection(
  resourceSelectionPrompt, boardTargetPrompt, paymentResourceIds, boardTargetIds,
  () => Boolean(decisionLocked.value), continuePrompt,
)
// The compact resource strip is always a readable entry point on a phone.  A
// real resource prompt additionally turns the same large sheet into a selector;
// merely viewing morale never changes game state.
const mobileMoralePickerEnabled = computed(() => mobileLandscapeViewport.value)
const mobileMoraleInteractive = computed(() => Boolean(mobilePaymentPrompt.value))
const mobileTemporaryCount = computed(() => temporaryMoraleCount(viewMe.value))
type MobileMoraleCandidate = {
  tint?: string
  lock?: string | null
  id: string
  label: string
  detail: string
  iconUrl: string
  state: 'rune' | 'morale' | 'god-power' | 'black-lotus' | 'temporary'
  activity: 'active' | 'rested' | 'fixed'
  selectable: boolean
  disabledReason: string
}
const mobileRuneChoices = computed<MobileMoraleCandidate[]>(() => {
  if (viewMe.value.faction !== 'otherworld') return []
  const runeIds = paymentChoiceIds.value.filter(id => /^rune:\d+$/.test(id))
  const runeCount = Math.max(0, viewMe.value.specialZones?.runes ?? 0)
  const highestPromptRune = Math.max(0, ...runeIds.map(id => Number(id.split(':')[1]) || 0))
  const slotCount = Math.max(runeCount, highestPromptRune)
  return Array.from({ length: slotCount }, (_, offset) => {
    const index = offset + 1
    const id = `rune:${index}`
    const owned = index <= runeCount
    const selectable = mobileMoraleInteractive.value && paymentChoiceIds.value.includes(id)
    return {
      id,
      label: `彼界符文 ${index}`,
      detail: selectable ? '可用于当前选择' : !owned ? '尚未获得这枚符文' : mobileMoraleInteractive.value ? '当前支付不能使用这枚符文' : '当前拥有；需要符文时可选择',
      iconUrl: roundCardUrl('S02-06S1') ?? '',
      state: 'rune' as const,
      activity: 'fixed' as const,
      selectable,
      disabledReason: selectable ? '' : !owned ? '尚未获得这枚符文' : mobileMoraleInteractive.value ? '当前支付不能使用这枚符文' : '查看状态时无需选择',
    }
  })
})
const mobileMoraleChoices = computed<MobileMoraleCandidate[]>(() => {
  const choiceIds = mobileMoraleInteractive.value
    ? paymentChoiceIds.value
    : [
        ...Array.from({ length: mobileTemporaryCount.value }, (_, i) => 'temporary-morale:' + (i + 1)),
        ...orderedMorale(viewMe.value).map(resource => resource.instanceId),
      ]
  return choiceIds.flatMap<MobileMoraleCandidate>(id => {
  if (id.startsWith('temporary-morale:')) return [{
    id,
    label: '临时士气',
    detail: '休整时消失',
     iconUrl: siteBrandIconUrl,
     state: 'temporary' as const,
     activity: 'active' as const,
     selectable: mobileMoraleInteractive.value && paymentChoiceIds.value.includes(id),
     disabledReason: mobileMoraleInteractive.value && paymentChoiceIds.value.includes(id) ? '' : mobileMoraleInteractive.value ? '当前支付不能使用这枚临时士气' : '查看状态时无需选择',
  }]
  const owner = [viewMe.value, viewEnemy.value].find(player => player.morale.some(resource => resource.instanceId === id))
  const resource = owner?.morale.find(item => item.instanceId === id)
  if (!owner || !resource) return []
  const godPower = Boolean(resource.isGodPower)
  const blackLotus = isBlackLotusMorale(resource)
  return [{
    id,
    label: godPower ? '神力' : blackLotus ? '黑色莲花' : '士气',
    detail: `${blackLotus ? '专属士气' : getFactionPresentation(owner.faction).label} · ${resource.tapped ? '休整' : '活跃'}`,
     iconUrl: godPower ? godPowerLogoUrl : blackLotus ? blackLotusLogoUrl : (factionLogoUrls[owner.faction] ?? ''),
     tint: getFactionPresentation(owner.faction).color,
     lock: resetLockLabel(resource, props.game.round ?? 0),
     state: godPower ? 'god-power' as const : blackLotus ? 'black-lotus' as const : 'morale' as const,
     activity: resource.tapped ? 'rested' as const : 'active' as const,
     selectable: mobileMoraleInteractive.value && paymentChoiceIds.value.includes(id),
     disabledReason: mobileMoraleInteractive.value && paymentChoiceIds.value.includes(id) ? '' : mobileMoraleInteractive.value ? (resource.tapped ? '这枚士气正在休整' : '当前支付不能使用这枚士气') : '查看状态时无需选择',
  }]
  })
})
const visibleInlinePromptIds = computed(() => [
  boardTargetPrompt.value?.promptId,
  boardSlotPrompt.value?.promptId,
  resourceSelectionPrompt.value?.promptId,
  handPrompt.value?.promptId,
].filter((promptId): promptId is string => Boolean(promptId)))
const activeBoardPromptIds = computed(() => [...new Set([
  boardTargetPrompt.value?.promptId,
  boardSlotPrompt.value?.promptId,
  resourceSelectionPrompt.value?.promptId,
  handPrompt.value?.promptId,
  ...(props.game.prompts ?? []).filter(item => item !== presentationPrompts.value[0]).map(item => item.promptId),
].filter((promptId): promptId is string => Boolean(promptId)))])
const activeBoardPromptId = computed(() => visibleInlinePromptIds.value[0] ?? null)
// The engine rolls once per team. The existing dice display indexes values by seat.
const promptGame = computed(() => {
  const game = props.game
  if (!game.variant) return game
  const you = controlledPlayerIndex.value
  return { ...game, you,
    initiativeRolls: game.variant.seats.map(side => game.initiativeRolls[side]),
    prompts: game.prompts?.filter(p => (!variantSandbox.value || p.playerIndex === you)
      && !(teammateActing.value && p.kind === 'response')) }
})
const promptOverlayMounted = computed(() => !props.readOnly
  || props.game.phase === 'DisasterPreparation' || props.game.phase === 'Initiative')
// Replays are read-only timelines, not interactive prompts.  The normal
// preparation/initiative overlay would obscure the public card presentation
// and pause its reservation while no player can answer it.  Live read-only
// viewers (without a replay clock) still retain the phase banner.
const replayPromptOverlayMounted = computed(() => Boolean(promptOverlayMounted.value
  && !(props.readOnly && props.replayPlaybackSpeed)))
const visibleBoardPromptIds = computed(() => !props.readOnly && !boardControlMinimized.value
  ? visibleInlinePromptIds.value : [])
const visibleBoardPromptId = computed(() => visibleBoardPromptIds.value[0] ?? null)
const routedPromptModal = computed(() => {
  const inlinePromptIds = new Set(activeBoardPromptIds.value)
  const prompt = presentationPrompts.value.find(item => !inlinePromptIds.has(item.promptId))
  // PromptOverlay sends ordinary peer waits to a passive status slot. The
  // authority still blocks freeCommand through hasBlockingPrompt, but the
  // peer must see the public entry land before the owner answers.
  return Boolean(prompt || (!(props.game.prompts?.length ?? 0) && props.game.waitingPrompt?.kind === 'initiative')
    || props.game.phase === 'Mulligan' || props.game.phase === 'DisasterPreparation')
})
const visiblePromptModal = computed(() => Boolean(promptOverlayMounted.value && (!props.game.variant || variantWide.value)
  && !(props.readOnly && props.replayPlaybackSpeed)
  && routedPromptModal.value && !promptMinimized.value))
function cardIsVisibleInAuthoritySurface(instanceId: string) {
  const visibleCard = (card: Card | null | undefined) => card?.instanceId === instanceId && !card.hidden
  if (visibleCard(props.game.activeDisaster)) return true
  return props.game.players.some(player => {
    if (instanceId === `master-${player.playerIndex}` && !player.master.deployedAsLegion) return true
    if (player.field.flat().some(visibleCard)) return true
    if ((player.hand ?? []).some(visibleCard)) {
      const isObservedHand = player.playerIndex === props.game.you
      const isExplicitlyRevealed = showBothHands.value || l12State.gmEnabled
      if (isObservedHand || isExplicitlyRevealed) return true
    }
    if (visibleCard(player.relic) || (player.extraRelics ?? []).some(visibleCard)) return true
    if ((player.specialZones?.trials ?? []).some(visibleCard)) return true
    if (visibleCard(player.libraryTop) || visibleCard(player.graveyard?.at(-1))) return true
    if (!graveyardFolded.value && graveyardPlayer.value === player.playerIndex && (player.graveyard ?? []).some(visibleCard)) return true
    return false
  })
}
const decisionSourceCard = computed(() => {
  const prompt = presentationPrompts.value[0]
  if (targetSource.value) return targetSource.value
  if (props.readOnly || prompt?.data?.uiPattern !== 'effect-decision') return
  const id = prompt.sourceInstanceId || prompt.data?.sourceInstanceId
  if (!id) return
  return props.game.players.flatMap(player => player.field.flat())
    .find(card => card?.instanceId === id && !card.hidden && (!prompt.sourceCardId || prompt.sourceCardId === card.cardId))
})
const autoInspectorFaceSuppressed = computed(() => {
  const card = promptAutoFocusCard.value
  if (!card || focusCard.value) return false
  return presentationVisualOwnerKeys.value.has(card.instanceId)
    || publicRevealReadyInstanceIds.value.has(card.instanceId)
    || (decisionSourceCard.value?.instanceId !== card.instanceId && cardIsVisibleInAuthoritySurface(card.instanceId))
})
const inspectorProvenance = computed(() => focusCard.value ? 'explicit' : promptAutoFocusCard.value ? 'prompt-auto' : 'none')
watch(activeBoardPromptId, () => { boardControlMinimized.value = false; inlinePromptInfoOpen.value = false })
watch([() => props.game.phase, () => props.game.pendingDefense?.stage, () => props.game.turnSerial,
  () => props.game.pendingDefense?.combatId, () => props.game.pendingDefense?.attackerInstanceId], () => {
  combatDecisionMinimized.value = false
  if (props.game.pendingDefense) playArmed.value = false
})
// User decision 2026-12-03: an inspector only counts as a blocking layer when a real
// modal is actually open.  The old condition also fired on the preparation phases and on
// any waiting prompt, so simply having a focused card (every slot write sets one) paused
// every presentation layer for most of a match - entry, tap and draw animations froze.
const modalInspectorVisible = computed(() => Boolean(
  !mobileLandscapeViewport.value
  && inspectorFocusCard.value && !activeCounter.value
  && (viewingSeat.value
    // A library search presents full card faces across the board. Keep the
    // auto-focused source and previous hover in the underlying detail column.
    || (visiblePromptModal.value && !promptOverlayRef.value?.libraryVisible
      && !['search', 'library-search'].includes(presentationPrompts.value[0]?.kind ?? '')))
))
const modalPresentationPaused = computed(() => Boolean(
  visibleBoardPromptId.value
  // PromptOverlay is a modal while it is expanded. Card presentations that
  // arrive with its prompt stay queued until the player closes or minimizes it.
  || visiblePromptModal.value
  || viewingSeat.value
  || customDisasterSlot.value !== null || mobileRecordOpen.value || mobileMoralePickerOpen.value
  || Boolean(mobileTrialAbilityCard.value && !mobileTrialAbilityMinimized.value)
  || modalInspectorVisible.value,
))
// The visible seat stays fixed even if a response transfers the controls.
function isAlliedTurn(actor: number) { return playersShareTurn(actor, viewMe.value.playerIndex) }
const mySideActive = computed(() => isAlliedTurn(props.game.activePlayer))
const turnHandoff = computed(() => {
  if (props.replayPlaybackSpeed != null) return
  const { activePlayer, players, round, turnSerial } = props.game
  const actor = players[activePlayer]
  if (!actor) return
  const side = props.readOnly ? 'neutral' : mySideActive.value ? 'mine' : 'opponent'
  const label = props.readOnly ? actor.name || ('玩家 ' + (activePlayer + 1)) : mySideActive.value ? '我方' : '对方'
  return { player: activePlayer, round, serial: turnSerial, faction: actor.faction, side, label } as const
})
const turnHandoffBlocked = computed(() => Boolean(
  hasBlockingPrompt.value || props.game.pendingDefense || combatPresentationBusy.value
  || (mobileLandscapeViewport.value && mobileInspectorOpen.value) || selectedId.value || props.game.winner != null
  || ['Initiative', 'DisasterPreparation', 'Mulligan', 'GameOver', 'Defense'].includes(props.game.phase),
))
const passivePresentationPaused = computed(() => Boolean(
  publicReveal.value || diceReveal.value || hiddenRevealCard.value || modalPresentationPaused.value,
))
function updateInspectorFloatRect() {
  if (!modalInspectorVisible.value || !inspectorAnchor.value) return
  const rect = viewportRect(inspectorAnchor.value)
  const logicalWidth = inspectorAnchor.value.offsetWidth || rect.width
  const logicalHeight = inspectorAnchor.value.offsetHeight || rect.height
  const anchorScale = logicalWidth > 0 ? rect.width / logicalWidth : 1
  // Short desktop windows leave a wide, empty strip beside the mulligan.
  // Use its reserved 17.5vw lane and grow upwards from the same bottom edge.
  const readingScale = props.game.phase === 'Mulligan' && logicalWidth && logicalHeight
    ? Math.min(.7, window.innerWidth * .15 / logicalWidth, window.innerHeight * .8 / logicalHeight)
    : anchorScale
  const floatScale = Math.max(anchorScale, readingScale)
  inspectorFloatStyle.value = {
    // The board is letterboxed on ultrawide displays. Clamp the projected
    // rail to the left of the dialog so it cannot intercept its choices.
    left: `min(${rect.left}px, 1vw)`,
    top: `${Math.max(0, rect.top - logicalHeight * (floatScale - anchorScale))}px`,
    width: `${logicalWidth}px`,
    height: `${logicalHeight}px`,
    transform: `scale(${floatScale})`,
    '--l12-board-copy': `${adaptiveBoardToken(13, floatScale)}px`,
    '--l12-board-meta': `${adaptiveBoardToken(11, floatScale)}px`,
    '--l12-board-micro': `${adaptiveBoardToken(9, floatScale)}px`,
    '--l12-effect-copy': `${adaptiveBoardToken(13, floatScale)}px`,
  }
}
watch(modalInspectorVisible, visible => {
  if (visible) updateInspectorFloatRect()
}, { flush: 'sync' })
const sessionDisasters = computed(() => props.game.sessionDisasters ?? [])

const wideInspector = computed(() => fullTable.value && !mobileLandscapeViewport.value && !!inspectorFace.value)
const inspectorPanel = ref<HTMLElement | null>(null)
const canZoomArt = computed(() => wideInspector.value && !autoInspectorFaceSuppressed.value
  && !modalInspectorVisible.value && !boardInteractionSuspended.value)
const artZoomed = ref(false)
// Keep the reader's place across updates of the same card. Never keep a second
// copy of the inspected face after a card, seat or visibility change.
watch([() => props.game.matchId, () => props.game.you, () => inspectorFace.value?.instanceId,
  () => inspectorFace.value?.cardId, wideInspector], () => {
  artZoomed.value = false
  if (wideInspector.value && inspectorPanel.value) inspectorPanel.value.scrollTop = 0
})
watch(canZoomArt, allowed => { if (!allowed) artZoomed.value = false })

const osirisVictoryCard = computed(() => me.value.graveyard?.find(card => card.cardId === 'S01-02M2') ?? null)
const osirisVictoryAbility = computed(() => me.value.master.abilities?.find(entry => entry.id === 'isisVictory')
  ?? osirisVictoryCard.value?.abilities?.find(entry => entry.id === 'isisVictory'))
const canActivateOsiris = computed(() => Boolean(!props.readOnly && isMyMain.value && !freeActionBusy.value
  && osirisVictoryCard.value && osirisVictoryAbility.value
  && osirisVictoryAbility.value.enabled !== false && !osirisVictoryAbility.value.triggerOnly))
const osirisVictoryDisabledReason = computed(() => osirisVictoryAbility.value?.disabledReason
  ?? '需要伊西斯、墓地的复苏的奥西里斯与5种已完成的卡诺匹斯圣物')
const sessionDisasterSlots = computed<(DisasterCardView | null)[]>(() =>
  Array.from({ length: 4 }, (_, index) => sessionDisasters.value[index] ?? null),
)
const resolvedDisasterIds = computed(() => new Set((props.game.removedDisasters ?? []).map(card => card.instanceId)))
// A 1x srcset candidate also serves denser displays. The source PNG stays
// as the fallback for missing assets and clients without WebP support.
function useOriginalDisasterImage(event: Event) {
  const image = event.currentTarget as HTMLImageElement
  if (image.hasAttribute('srcset')) image.removeAttribute('srcset')
}

function sessionDisasterState(card: DisasterCardView | null) {
  return disasterSlotState(card, props.game.activeDisaster?.instanceId, resolvedDisasterIds.value)
}
function focusSessionDisaster(card: DisasterCardView, index?: number) {
  if (isVisibleDisasterCard(card)) focusCard.value = card
  if (index !== undefined && props.game.disasterMode === 'custom' && l12State.gmEnabled && !props.readOnly && index < 3)
    customDisasterSlot.value = index
}
function replaceCustomDisaster(card: SingleCardPickerItem) {
  if (customDisasterSlot.value === null) return
  gmAction({ type: 'replaceDisaster', targetPlayer: controlledPlayerIndex.value, slot: customDisasterSlot.value, cardId: card.id })
  customDisasterSlot.value = null
}
const boardSlotPreview = computed<Card | null>(() => {
  const prompt = boardSlotPrompt.value
  const id = prompt?.data?.previewCardId
  if (!prompt || !id || prompt.data?.previewPresentation !== 'handled-card') return null
  const target = findBattlefieldTarget(props.game, props.game.you, id)
  if ((target && !canShowCardFace(target.card)) || prompt.data?.[`${id}:cardId`] === 'hidden-card') return null
  return {
    instanceId: id,
    cardId: prompt.data?.[`${id}:cardId`] ?? '',
    name: prompt.data?.[id] ?? '展示牌',
    cardType: prompt.data?.[`${id}:cardType`] ?? '',
    isCounterTactic: prompt.data?.[`${id}:isCounterTactic`] === 'true',
    faction: prompt.data?.[`${id}:faction`] ?? '',
    traits: prompt.data?.[`${id}:traits`]?.split('|').filter(Boolean) ?? [],
    profession: prompt.data?.[`${id}:profession`] || undefined,
    imageUrl: prompt.data?.[`${id}:image`],
    effectText: prompt.data?.[`${id}:effect`] ?? '',
    cost: Number(prompt.data?.[`${id}:cost`] ?? 0),
    baseTroops: Number(prompt.data?.[`${id}:baseTroops`] ?? 0),
    troops: Number(prompt.data?.[`${id}:troops`] ?? 0),
    disasterLevel: Number(prompt.data?.[`${id}:disasterLevel`] ?? 0),
    tapped: false,
    summonRound: 0,
  }
})
function followSelection(source: () => Prompt | null, selected: { value: string[] }) {
  watch([() => decisionKey(source()), () => source()?.validChoices.slice(),
    () => source()?.data?.lockedChoices, controlledPlayerIndex, () => props.game.matchId,
    boardInteractionSuspended], ([key,,, actor, match, suspended], old) => {
    const keep = !suspended && !old?.[5] && key === old?.[0] && actor === old?.[3] && match === old?.[4]
    selected.value = reconcileSelection(source(), keep ? selected.value : [])
  }, { immediate: true })
}
followSelection(() => handPrompt.value, handIds)
followSelection(() => boardTargetPrompt.value, boardTargetIds)
followSelection(() => resourceSelectionPrompt.value, paymentResourceIds)

const decisionLocked = computed(() => boardInteractionSuspended.value || l12State.pendingAction)
watch(boardInteractionSuspended, suspended => {
  if (!suspended) return
  inlinePromptInfoOpen.value = false
  mobileMoralePickerOpen.value = false
  mobileMoralePickerMinimized.value = false
  boardControlMinimized.value = false
  mobileInspectorOpen.value = false
}, { flush: 'sync' })

function canConfirmSelection(prompt: Prompt, ids: string[]) {
  return !decisionLocked.value && selectionReady(prompt, ids)
}

const decisionTargets = computed(() => {
  const prompt = boardTargetPrompt.value
  if (!prompt) return []
  const locked = lockedIds(prompt)
  return boardTargetableIds.value.flatMap(id => {
    const target = findBattlefieldTarget(props.game, controlledPlayerIndex.value, id)
    if (!target) return []
    const selected = boardTargetIds.value.includes(id)
    const fixed = locked.includes(id)
    const full = boardTargetIds.value.length >= prompt.maxChoose && (prompt.maxChoose !== 1 || locked.length > 0)
    return [{ card: target.card, label: inlinePromptSelectedLabel(prompt, id), selected, fixed, disabled: fixed || (!selected && full) }]
  })
})
function decisionSource(prompt: Prompt) {
  const id = promptPresentationSourceInstanceId(prompt)
  const card = id && findBattlefieldTarget(props.game, controlledPlayerIndex.value, id)?.card
  return card && canShowCardFace(card) ? card.name : ''
}
function decisionTitle(prompt: Prompt) {
  const title = inlinePromptTitle(prompt)
  const source = decisionSource(prompt)
  return source && !title.includes(source) ? source + ' · ' + title : title
}
function clearOrdinaryInteractionState() {
  selectedId.value = null
  mode.value = 'play'
  playArmed.value = false
  defenseIds.value = []
  supportIds.value = []
  graveyardPlayer.value = null
  masterPlayerIndex.value = null
  focusCard.value = null
  mobileInspectorOpen.value = false
  customDisasterSlot.value = null
  closeMobileTrialAbility()
}
// Consecutive authority prompts may never pass through an unblocked state.
// Track their transactions before animation routing filters any prompt: an old
// explicit inspector must not pause the entry that the next prompt awaits.
// Revisions, clocks and same-prompt choice updates do not start a new transaction.
const blockingPromptIdentity = computed(() => JSON.stringify([
  hasBlockingPrompt.value,
  (props.game.prompts ?? []).map(prompt => [prompt.promptId, prompt.activationId ?? '',
    prompt.step ?? -1, prompt.createdRevision ?? -1, prompt.playerIndex]),
]))
watch(blockingPromptIdentity, () => {
  if (hasBlockingPrompt.value) clearOrdinaryInteractionState()
}, { immediate: true, flush: 'sync' })
// The server can reuse an id for another step. A reader or a minimized
// sheet must never be carried from a pending choice to its successor.
watch(() => decisionKey(inlineInfoPrompt.value), () => {
  inlinePromptInfoOpen.value = false
  boardControlMinimized.value = false
  mobileInspectorOpen.value = false
})
watch(activeBoardPromptId, promptId => {
  if (!promptId) return
  graveyardPlayer.value = null
  masterPlayerIndex.value = null
  focusCard.value = null
  customDisasterSlot.value = null
})
watch(() => decisionKey(mobilePaymentPrompt.value), () => {
  if (mobilePaymentPrompt.value) boardControlMinimized.value = false
  mobileMoralePickerOpen.value = false
  mobileMoralePickerMinimized.value = false
})
watch(mobileMoralePickerEnabled, enabled => {
  if (!enabled) mobileMoralePickerOpen.value = false
})
watch(moraleDecision, decision => {
  if (!decision) return
  mobileMoralePickerOpen.value = false
  mobileMoralePickerMinimized.value = false
  inlinePromptInfoOpen.value = false
})
// Keep a folded opening choice across clock ticks, never across games or hands.
watch([() => props.game.matchId, () => props.game.phase, () => me.value.mulliganDone], () => {
  mulliganIds.value = []
})
watch(() => props.game.phase === 'Mulligan' ? me.value.hand?.map(card => card.instanceId) : null, hand => {
  if (hand && mulliganIds.value.some(id => !hand.includes(id)))
    mulliganIds.value = mulliganIds.value.filter(id => hand.includes(id))
})
watch(controlledPlayerIndex, () => {
  selectedId.value = null
  focusCard.value = null
  mode.value = 'play'
  playArmed.value = false
  mulliganIds.value = []
  defenseIds.value = []
  supportIds.value = []
  graveyardPlayer.value = null
  masterPlayerIndex.value = null
  promptMinimized.value = false
  closeMobileTrialAbility()
})
// Keep each presentation consumer independent, sharing only its sequence key.
const recentEventSequence = computed(() => props.game.recentEvents?.map(event => event.sequence).join(',') ?? '')
watch(mobileLandscapeViewport, mobile => {
  if (!mobile) {
    // Desktop has no restore controls for the mobile dock. Keep the selection
    // and prompt binding intact while returning its inline controls.
    boardControlMinimized.value = false
    mobileMoralePickerMinimized.value = false
    closeMobileTrialAbility()
  }
})
watch(recentEventSequence, () => {
  const event = [...(props.game.recentEvents ?? [])].reverse().find(item => item.type === 'hidden-reveal' && item.cards?.length)
  if (!event?.cards?.[0] || event.sequence <= lastHiddenRevealSequence.value) return
  lastHiddenRevealSequence.value = event.sequence
  hiddenRevealCard.value = event.cards[0]
  if (hiddenRevealTimer) clearTimeout(hiddenRevealTimer)
  hiddenRevealTimer = setTimeout(() => { hiddenRevealCard.value = null }, cardRevealDuration())
})
watch(recentEventSequence, () => {
  const specialVictory = [...(props.game.recentEvents ?? [])].reverse().find(item => item.type === 'special-victory'
    && item.cards?.some(card => card.cardId === 'S01-02M2'))
  if (!specialVictory) return
  graveyardPlayer.value = null
  masterPlayerIndex.value = null
  if (!mobileLandscapeViewport.value || !mobileInspectorOpen.value) focusCard.value = null
  promptMinimized.value = false
})
async function showNextPublicReveal() {
  if (publicReveal.value || publicRevealOwner || publicRevealWaiting
    || !publicRevealQueue.length || modalPresentationPaused.value) return
  const next = publicRevealQueue.shift()
  if (!next) return
  const epoch = presentationEpoch
  publicRevealWaiting = true
  publicRevealWaitingReservation = next.reservation
  next.reservation.setPaused(modalPresentationPaused.value)
  const release = await next.reservation.waitUntilGranted()
  if (epoch !== presentationEpoch) {
    release()
    return
  }
  publicRevealWaiting = false
  publicRevealWaitingReservation = null
  const ownerKey = `${epoch}:${next.sequence}:${++publicRevealOwnerSerial}`
  publicRevealOwner = { key: ownerKey, release, mounted: false, retiring: false }
  const entryTransactionKey = entryEffectContinuationTransaction(next.event,
    cardPresentationCoordinator.ownsEntryMovementTransaction)
  const presentationFacts = effectResultPresentationFactContinuation(next.event,
    cardPresentationCoordinator.ownsPresentationFact)
  const continuation = Boolean(entryTransactionKey || presentationFacts)
  const linkedPublicContinuation = next.linkedPublicContinuation
  const kind = linkedPublicContinuation ? 'linked-public-continuation'
    : presentationFacts ? 'fact-continuation' : entryTransactionKey ? 'entry-continuation' : 'full-card'
  resetPublicRevealCardReadiness()
  // Only a proven producer pair contributes text to one receipt.
  const captions = [
    { event: next.event, text: [next.text, ...next.linkedContinuationTexts].join('\n') },
    ...next.mergedCaptions,
  ]
  publicReveal.value = {
    ownerKey,
    sequence: next.sequence,
    cards: continuation || linkedPublicContinuation ? [] : next.cards,
    captions,
    text: publicRevealSummary(captions, revealPayments),
    kind,
    transactionKey: presentationFacts ? `facts:${presentationFacts.join(',')}` : entryTransactionKey ?? undefined,
    group: next.event.playerLogGroupId?.trim() || undefined,
  }
  if (publicRevealTimer) clearTimeout(publicRevealTimer)
  const duration = publicRevealDuration(publicReveal.value.kind)
  const scaleExit = canScalePublicRevealExit()
  publicRevealTimer = setTimeout(function expire() {
    if (epoch !== presentationEpoch || publicRevealOwner?.key !== ownerKey) return
    const remaining = (publicRevealOwner.readUntil ?? 0) - performance.now()
    if (remaining > 0) {
      publicRevealTimer = setTimeout(expire, remaining)
      return
    }
    // Only natural expiry can shorten the exit. Vue still owns after-leave.
    if (scaleExit) preparePublicRevealExit(ownerKey)
    retirePublicReveal(ownerKey)
  }, duration)
}
function publicRevealText(event: ActionEvent) {
  const factionRune = factionRuneText(event)
  if (factionRune) return factionRune
  const flip = moraleFlipResultText(event, props.game.recentEvents ?? [])
  if (flip) return flip
  if (event.type === 'effect-result') {
    const source = presentationCards(event)[0]
    return compactRevealReceipt(event, source, props.game.recentEvents ?? []) ?? effectResultPresentationText(event, source)
  }
  const override = event.effectText?.trim()
  if (override) return override
  const text = event.text.trim()
  const card = event.cards?.[0]
  if (card && /花魁的馈赠/.test(text)) return `花魁的馈赠将〈${card.name}〉加入手牌`
  return text
}
// Disaster reveals have their own authoritative back-to-face movement.  Keep
// them out of the secondary public-card overlay so the two animations cannot
// cover or cancel each other.
function isDisasterRevealEvent(event: ActionEvent) { return isDisasterReveal(event) }
function presentationCards(event: ActionEvent) {
  return cardEffectPresentationCards(event)
}
function showNextDiceReveal() {
  dicePresentationPending.value = Boolean(diceReveal.value || diceRevealQueue.length)
  if (diceReveal.value || !diceRevealQueue.length || modalPresentationPaused.value || replayZonePresentationBusy.value) return
  if (diceRevealQueue[0]?.afterDisaster && replaySequencePresentationBusy.value) return
  const next = diceRevealQueue.shift()
  if (!next) return
  const { values } = next
  diceReveal.value = { ...next, values, animatedValues: values.map(() => 1 + Math.floor(Math.random() * 6)), settled: false }
  diceRollTimer = setInterval(() => {
    if (diceReveal.value) diceReveal.value.animatedValues = values.map(() => 1 + Math.floor(Math.random() * 6))
  }, l12AnimationDuration(90, 50))
  diceSettleTimer = setTimeout(() => {
    if (diceRollTimer) clearInterval(diceRollTimer)
    diceRollTimer = null
    if (diceReveal.value) {
      diceReveal.value.animatedValues = [...values]
      diceReveal.value.settled = true
    }
  }, l12AnimationDuration(900, 180))
  diceHideTimer = setTimeout(() => {
    diceReveal.value = null
    diceHideTimer = null
    showNextDiceReveal()
  }, l12AnimationDuration(2200, 700))
}
watch(recentEventSequence, () => {
  const fresh = (props.game.recentEvents ?? [])
    .filter(event => !isDisasterRevealEvent(event) && event.cards?.length && event.sequence > lastPublicRevealSequence.value
      && (isCardEffectPresentationEvent(event) || factionRuneText(event)
        || ((event.playerIndex === null || event.playerIndex !== props.game.you
          // A spectator's board orientation does not make that seat their own.
          || (props.spectatorLiveView && event.type === 'reveal' && event.cards.some(canShowCardFace)))
          // Declaring or stacking an effect can mention a future reveal (e.g. 符文之力).
          // Only its actual reveal belongs in the opponent's public-card queue.
          && event.type !== 'effect-activation' && event.type !== 'stack-push'
          && (event.type === 'reveal' || event.text.includes('展示')
            || (event.type === 'search' && /展示|加入手牌/.test(event.effectText || event.text)))))
      && !(event.type === 'effect-trigger' && /展示|公开/.test(event.text) && !startsDisasterEffect(event)))
    .sort((left, right) => left.sequence - right.sequence)
  const batchParents = new Map<number, PublicRevealQueueItem>()
  // 同批并排：一次状态推送里产生的多条展示、或服务端同一 playerLogGroupId 的条目，
  // 合并进同一次公开展示（多张卡并排 + 多行文字），而不是逐条各占 3000 ms。
  // 只影响演出编排，不改任何权威事实与可见性授权。
  for (const event of fresh) {
    if (event.sequence <= lastPublicRevealSequence.value) continue
    const publicRevealDecision = publicRevealPresentationTracker.classify(event)
    const afterFlip = startsDisasterEffect(event)
    const parent = !afterFlip && findLinkedPublicContinuationParent(publicRevealDecision, batchParents, publicRevealQueue)
    if (parent) {
      parent.linkedContinuationTexts.push(publicRevealText(event))
      lastPublicRevealSequence.value = Math.max(lastPublicRevealSequence.value, event.sequence)
      continue
    }
    const group = event.playerLogGroupId?.trim() ?? ''
    // EFF-13：同一批的多目标结算可能跨 revision 陆续到达（例如逐个目标续程），
    // 到达时上一批还挂在屏幕上。此时直接并进当前展示，而不是排队等它播完。
    const liveReveal = publicReveal.value
    const caption = {event, text:publicRevealText(event)}
    if (!afterFlip && group && liveReveal?.kind === 'full-card' && !publicRevealQueue.length && liveReveal.group === group
      && canShareRevealCaption(liveReveal.captions, caption)
      && publicRevealOwner && !publicRevealOwner.retiring) {
      const mergedLive = [...liveReveal.cards]
      for (const card of presentationCards(event))
        if (!mergedLive.some(item => item.instanceId === card.instanceId)) mergedLive.push(card)
      if (mergedLive.length <= 4) {
        const captions = [...liveReveal.captions, caption]
        const text = publicRevealSummary(captions, revealPayments)
        publicReveal.value = { ...liveReveal, cards: mergedLive, captions, text }
        if (text !== liveReveal.text)
          publicRevealOwner.readUntil = performance.now() + publicRevealDuration('fact-continuation')
        lastPublicRevealSequence.value = Math.max(lastPublicRevealSequence.value, event.sequence)
        continue
      }
    }
    // Never move a result ahead of another queued event, even when its group matches.
    const tail = publicRevealQueue.at(-1)
    const sameGroup = group && tail?.event.playerLogGroupId?.trim() === group
    const sameBatch = tail && tail.cards.length < 3 && batchParents.get(tail.sequence) === tail
    const mergeTarget: PublicRevealQueueItem | null = !afterFlip && tail && (sameGroup || sameBatch) ? tail : null
    if (mergeTarget && canShareRevealCaption([
      {event:mergeTarget.event, text:mergeTarget.text}, ...mergeTarget.mergedCaptions,
    ], caption)) {
      const merged = [...mergeTarget.cards]
      for (const card of presentationCards(event))
        if (!merged.some(item => item.instanceId === card.instanceId)) merged.push(card)
      // 窄屏并排上限 4 张：超过就另起一次展示，避免合并把卡片挤出视口。
      if (merged.length <= 4) {
        mergeTarget.cards = merged
        if (event.sequence !== mergeTarget.sequence)
          mergeTarget.mergedCaptions.push(caption)
        lastPublicRevealSequence.value = Math.max(lastPublicRevealSequence.value, event.sequence)
        continue
      }
    }
    const entryTransactionKey = entryPresentationTransactionKey(event)
    const entrySourceInstanceId = entryTransactionKey
      ? event.playerLogSemantic?.sourceInstanceId ?? event.cards?.[0]?.instanceId
      : undefined
    const queueItem: PublicRevealQueueItem = {
      sequence: event.sequence,
      cards: presentationCards(event),
      text: caption.text,
      linkedContinuationTexts: [],
      mergedCaptions: [],
      event,
      linkedPublicContinuation: publicRevealDecision.kind === 'linked-continuation',
      reservation: cardPresentationCoordinator.reserve(event.sequence, 10),
    }
    if (entryTransactionKey) queueItem.reservation.setMetadata({
      role: 'entry-effect',
      sourceInstanceId: entrySourceInstanceId,
      transactionKey: entryTransactionKey,
    })
    queueItem.reservation.setPaused(modalPresentationPaused.value)
    publicRevealQueue.push(queueItem)
    batchParents.set(event.sequence, queueItem)
    lastPublicRevealSequence.value = Math.max(lastPublicRevealSequence.value, event.sequence)
  }
  void showNextPublicReveal()
})
function openMobileMoralePicker() {
  if (moraleDecision.value && !props.readOnly) {
    boardControlMinimized.value = false
    return
  }
  mobileMoralePickerMinimized.value = false
  mobileMoraleReason.value = ''
  inlinePromptInfoOpen.value = false
  mobileMoralePickerOpen.value = true
}
function chooseMobileMorale(choice:MobileMoraleCandidate){
  if(!choice.selectable){mobileMoraleReason.value=choice.disabledReason||'当前不能选择';return}
  mobileMoraleReason.value=''
  togglePaymentResource(choice.id)
}
function inspectDialogCard(card: Card) {
  focusCard.value = card
  // Selecting an object only updates the persistent inspector content.
}
function inspectMasterCard(playerIndex: number) {
  const player = props.game.players[playerIndex]
  if (!player) return
  const card:Card={
    instanceId: `master-${playerIndex}`,
    cardId: player.master.masterId,
    name: player.master.masterName,
    cardType: 'master',
    faction: player.faction,
    imageUrl: player.master.masterImageUrl,
    effectText: player.master.effectText,
    cost: 0,
    baseTroops: 0,
    troops: 0,
    disasterLevel: 0,
    tapped: Boolean(player.master.tapped),
    summonRound: 0,
    abilities: player.master.abilities,
  }
  inspectDialogCard(card)
}
function focusMasterCard(playerIndex:number){
  const player=props.game.players[playerIndex]
  if(!player)return
  focusCard.value={instanceId:`master-${playerIndex}`,cardId:player.master.masterId,name:player.master.masterName,cardType:'master',faction:player.faction,imageUrl:player.master.masterImageUrl,effectText:player.master.effectText,cost:0,baseTroops:0,troops:0,disasterLevel:0,tapped:Boolean(player.master.tapped),summonRound:0,abilities:player.master.abilities}
}
watch([modalPresentationPaused, replayZonePresentationBusy], ([modalPaused, zoneBusy], [wasModalPaused]) => {
  for (const item of publicRevealQueue) item.reservation.setPaused(modalPaused)
  publicRevealWaitingReservation?.setPaused(modalPaused)
  if (modalPaused && !wasModalPaused) {
    // A presentation that was already visible yields permanently to a newly
    // opened modal.  It is never pushed back into the queue for replay.
    if (publicRevealOwner) retirePublicReveal(publicRevealOwner.key)
    if (diceRollTimer) clearInterval(diceRollTimer)
    if (diceSettleTimer) clearTimeout(diceSettleTimer)
    if (diceHideTimer) clearTimeout(diceHideTimer)
    diceRollTimer = null
    diceSettleTimer = null
    diceHideTimer = null
    diceReveal.value = null
  }
  if (!modalPaused) {
    void showNextPublicReveal()
    if (!zoneBusy) showNextDiceReveal()
  }
})
watch(replaySequencePresentationBusy, busy => {
  if (!busy && diceRevealQueue[0]?.afterDisaster) showNextDiceReveal()
})
watch(recentEventSequence, (_, previousWindow) => {
  const fresh = (props.game.recentEvents ?? [])
    .filter(event => event.type === 'dice' && event.sequence > lastDiceSequence.value)
    .sort((left, right) => left.sequence - right.sequence)
  if (!fresh.length) return
  const previous = new Set(previousWindow.split(','))
  for (const event of fresh) {
    if (event.sequence <= lastDiceSequence.value) continue
    lastDiceSequence.value = event.sequence
    const roll = presentDice(event.text, logPlayerNames.value, viewMe.value.playerIndex, neutralLogView.value)
    if (!roll.values.length) continue
    const text = roll.labels.length ? event.text.match(/^〈[^〉]+〉/)?.[0] ?? '掷骰' : event.text
    const afterDisaster = props.game.recentEvents?.some(source => source.sequence < event.sequence
      && startsDisasterEffect(source) && !previous.has(String(source.sequence))) ?? false
    diceRevealQueue.push({ sequence: event.sequence, ...roll, text, afterDisaster })
    dicePresentationPending.value = true
  }
  // Child movement reservations must be visible before dice from the same snapshot.
  showNextDiceReveal()
}, { flush: 'post' })
const combat = computed(() => {
  const pending = props.game.pendingDefense
  if (!pending) return null
  const attackerOwner = props.game.players[pending.attackerPlayer]
  const targetOwner = props.game.players[otherSide(pending.attackerPlayer)]
  const attacker = [...attackerOwner.field.flat(), ...(attackerOwner.resolving ?? [])]
    .find(card => card?.instanceId === pending.attackerInstanceId)
  if (!attacker) return null
  const target = pending.target.type === 'master'
    ? null : [...targetOwner.field.flat(), ...(targetOwner.resolving ?? [])]
      .find(card => card?.instanceId === pending.target.instanceId)
  const supports = me.value.field.flat().filter(card => card && supportIds.value.includes(card.instanceId)) as Card[]
  return {
    attacker, target, attackerOwner, targetOwner, supports, stage: pending.stage,
    attackValue: pending.attackValue > 0 ? pending.attackValue : attacker.troops,
    attackUnit: pending.attackValue > 0 ? '进攻值' : '兵力',
    targetName: target?.name ?? targetOwner.master.masterName,
    targetValue: target ? target.troops + supports.reduce((sum, card) => sum + card.troops, 0) : targetOwner.master.hp,
    targetUnit: target ? '兵力' : '血量',
  }
})
// Keep a defender's selection across clock snapshots, but never carry it to another attack.
watch([defenseChoice, defenseTargetType, () => props.game.pendingDefense?.combatId,
  () => props.game.pendingDefense?.attackerInstanceId, () => props.game.pendingDefense?.target.instanceId], () => {
  supportIds.value = []
  combatDecisionMinimized.value = false
  defenseIds.value = []
  if (defenseChoice.value && combat.value && !combat.value.attacker.hidden)
    focusCard.value = combat.value.attacker
}, { immediate:true })
watch(() => me.value.hand, hand => {
  if (masterDefense.value && defenseIds.value.length)
    defenseIds.value = defenseIds.value.filter(id => hand?.some(card => card.instanceId === id && card.cardType === 'legion'))
})
const combatStageLabel = computed(() => {
  const stage = props.game.pendingDefense?.stage
  if (stage === 'AttackerAttackTiming') return '进攻宣告'
  if (stage === 'DefenderAttackTiming') return '进攻响应'
  if (stage === 'DefenseChoice') return '抵挡与支援'
  if (stage === 'CombatDamage') return '伤害结算'
  if (stage === 'KillTriggers' || stage === 'DefenderKillTriggers') return '击杀结算'
  if (stage === 'AttackerDeathTriggers' || stage === 'DefenderDeathTriggers' || stage === 'FinalizeDeaths') return '阵亡结算'
  if (stage === 'AttackerAfterAttack' || stage === 'DefenderAfterAttack') return '进攻后结算'
  if (stage === 'Complete') return '战斗完成'
  return '战斗结算'
})
// Turn ownership stays relative to the board observer, even when a prompt
// hands the decision to the other seat. Automatic steps have no decision.
// A response may be timed on the other player's turn. Keep a single clock
// mounted and let the server snapshot decide whose time is running.
const mobileClockSeat = computed(() => {
  const players = l12State.rankedClock?.players ?? []
  const acting = players.filter(player => player.acting)
  return (acting.find(player => player.playerIndex === viewMe.value.playerIndex)
    ?? acting[0] ?? players.find(player => !player.connected && player.reconnectRemainingMs != null)
    ?? players.find(player => player.playerIndex === props.game.activePlayer)
    ?? players[0])?.playerIndex
})
const mobileTurn = computed(() => {
  const { phase, activePlayer, you, prompts, waitingPrompt, pendingDefense, effectStack } = props.game
  if (!mobileLandscapeViewport.value || props.readOnly || ['Initiative','Mulligan','DisasterPreparation','GameOver'].includes(phase)) return null
  const side = (seat: number) => seat === you ? '我方' : playersShareTurn(seat, you) ? '队友' : '对方'
  const promptSeat = prompts?.[0]?.playerIndex ?? waitingPrompt?.playerIndex
  const seat = promptSeat ?? (pendingDefense?.stage === 'DefenseChoice'
    ? otherSide(pendingDefense.attackerPlayer)
    : phase === 'Main' && !pendingDefense && !effectStack?.length ? activePlayer : undefined)
  return {
    title: mySideActive.value ? '我方回合' : '对方回合',
    label: seat != null ? side(seat) + '操作' : pendingDefense ? combatStageLabel.value : '处理中',
    state: seat == null ? 'neutral' : playersShareTurn(seat, you) ? 'mine' : 'opponent',
  }
})
const eligibleSupportIds = computed(() => supportDefense.value
  ? supportCandidates(me.value.field, props.game.pendingDefense?.target.instanceId) : [])
watch(eligibleSupportIds, ids => {
  if (supportIds.value.some(id => !ids.includes(id)))
    supportIds.value = supportIds.value.filter(id => ids.includes(id))
})
const supportReady = computed(() => {
  if (!combat.value || defenseTargetType.value !== 'legion' || supportIds.value.length === 0) return false
  return combat.value.targetValue >= combat.value.attackValue
})

const logPerspective = computed(() => JSON.stringify([props.game.matchId, props.game.you, controlledPlayerIndex.value,
  neutralLogView.value, props.readOnly, props.spectatorLiveView, props.refereeLiveView, props.revealBothHands]))
watch(logPerspective, () => {
  focusCard.value = props.readOnly ? props.replayFocusCard : null
  promptAutoFocusCard.value = null
  hiddenRevealCard.value = null
  savedReading.value = undefined
  inspectedTarget = null
  mobileRecordMinimized.value = false
  mobileRecordOpen.value = false
})

// An inspector can sit above a decision. Restore the same live option, never a
// replacement with a similar name, or a control obscured by a newer prompt.
let inspectedTarget: HTMLElement | null = null
function rememberTarget(event: FocusEvent) {
  if (!mobileLandscapeViewport.value || !(event.target instanceof HTMLElement)) return
  if (event.target.closest('.mobile-card-inspector,.mobile-card-inspector-handle')) return
  inspectedTarget = event.target.closest<HTMLElement>('.formation-slot,.prompt-card-candidate,.mobile-primary-hand .card-tile,.mobile-record-overlay button,.mobile-record-overlay a')
}
onMounted(() => { if (typeof document !== 'undefined') document.addEventListener('focusin', rememberTarget) })
onBeforeUnmount(() => { if (typeof document !== 'undefined') document.removeEventListener('focusin', rememberTarget) })
watch(mobileInspectorOpen, async open => {
  await nextTick()
  if (open !== mobileInspectorOpen.value) return
  if (open) {
    document.querySelector<HTMLElement>('.mobile-card-inspector header button')?.focus({ preventScroll: true })
    return
  }
  const panel = document.querySelector<HTMLElement>('.l12-prompt-overlay .prompt-choice-panel')
  const target = inspectedTarget
  if (inlinePromptInfoOpen.value) {
    const button = target?.closest('.decision-targets') && target.isConnected ? target : inlinePromptInfoClose.value
    button?.focus({ preventScroll: true })
    return
  }
  if (target?.isConnected && target.getClientRects().length && (!panel || panel.contains(target)))
    target.focus({ preventScroll: true })
  else if (panel) panel.focus({ preventScroll: true })
  else if (mobileRecordOpen.value) focusDialog(document.querySelector('.mobile-record-overlay:not(.mobile-morale-overlay)'))
  else if (!document.querySelector('.hand-drawer'))
    document.querySelector<HTMLElement>('.mobile-card-inspector-handle-global')?.focus({ preventScroll: true })
})

const handDrawer = ref<InstanceType<typeof MobileHandDrawer> | null>(null)
function dismissMobileLayer() {
  if (mobileInspectorOpen.value) {
    mobileInspectorOpen.value = false
    return true
  }
  if (handDrawer.value?.dismiss()) return true
  if (inlinePromptInfoOpen.value) {
    closeInlinePromptInfo()
    return true
  }
  if (mobileMoralePickerOpen.value || mobileRecordOpen.value) {
    closeCompactDrawers()
    return true
  }
  // Only the real minimise control may hide a choice. No implicit answer.
  const fold = document.querySelector<HTMLButtonElement>('.l12-prompt-overlay .prompt-minimize')
  if (fold && !fold.disabled && fold.getClientRects().length) {
    fold.click()
    return true
  }
  if (mobilePlacementId.value) {
    const card = selectedHandCard.value!
    selectHand(card)
    void nextTick(() => focusHandTile(card.instanceId))
    return true
  }
  return false
}
function focusHandTile(id: string) {
  const current = Array.from(document.querySelectorAll<HTMLElement>('.mobile-primary-hand .card-tile'))
    .find(tile => tile.dataset.cardInstanceId === id)
  if (current && current.getClientRects().length && !current.closest('[inert]')) {
    current.focus({ preventScroll: true })
    return true
  }
  return false
}
useMobileBattleReturn(() => mobileLandscapeViewport.value && !props.readOnly, dismissMobileLayer)

// The compact drawers float over the board instead of being modals, so Escape and
// a click outside must close them: a phone player has no other way back.
let compactDrawerOpener: HTMLElement | null = null
watch([mobileRecordOpen, mobileMoralePickerOpen, inlinePromptInfoOpen], (open, wasOpen) => {
  if (typeof document === 'undefined') return
  if (open.some(Boolean) && !wasOpen.some(Boolean)) {
    compactDrawerOpener = (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
  }
})
const moraleSheet = ref<HTMLElement | null>(null)
watch(mobileMoralePickerOpen, async open => {
  const opener = compactDrawerOpener
  await nextTick()
  if (typeof document === 'undefined' || open !== mobileMoralePickerOpen.value ||
    !mobileLandscapeViewport.value || boardInteractionSuspended.value) return
  if (open) focusDialog(moraleSheet.value)
  else if (mobileMoralePickerMinimized.value) document.querySelector<HTMLElement>('.mobile-morale-restore')?.focus()
  else if (opener?.isConnected && !opener.closest('[inert]') && !l12State.pendingAction &&
    !document.querySelector('.l12-prompt-overlay .prompt-choice-panel')) opener.focus({ preventScroll: true })
})
function closeCompactDrawers() {
  const opener = compactDrawerOpener
  compactDrawerOpener = null
  if (mobileMoralePickerOpen.value) {
    mobileMoralePickerOpen.value = false
    mobileMoralePickerMinimized.value = true
    return
  }
  else if (mobileRecordOpen.value) { mobileRecordOpen.value = false; mobileRecordMinimized.value = true }
  if (typeof document === 'undefined' || !opener) return
  if (mobileRecordMinimized.value) return
  requestAnimationFrame(() => { if (opener.isConnected && opener.getClientRects().length) opener.focus() })
}
function dismissFieldSelection() {
  if (!selectedId.value || mode.value !== 'play' || playArmed.value || hasBlockingPrompt.value
    || combat.value || boardInteractionSuspended.value || props.readOnly) return false
  if (!props.game.players.some(player => player.field.some(row => row.some(card => card?.instanceId === selectedId.value)))) return false
  selectedId.value = null
  return true
}
function onCompactDrawerKeydown(event: KeyboardEvent) {
  if (event.key !== 'Escape' || event.defaultPrevented || document.querySelector('dialog[open],.battle-modal-mask')) return
  if (showMoraleDecision.value && !mobileInspectorOpen.value && !mobileRecordOpen.value && !mobileMoralePickerOpen.value
    && !inlinePromptInfoOpen.value && !document.querySelector('[role="dialog"]:not([inert])')) {
    boardControlMinimized.value = true
    event.preventDefault()
    return
  }
  if (!mobileRecordOpen.value && !mobileMoralePickerOpen.value && !inlinePromptInfoOpen.value) {
    if (selectedId.value && !mobileInspectorOpen.value && !viewingSeat.value
      && !document.querySelector('[role="dialog"]:not([inert])') && dismissFieldSelection()) event.preventDefault()
    return
  }
  event.preventDefault()
  if (inlinePromptInfoOpen.value) closeInlinePromptInfo()
  else closeCompactDrawers()
}
function onCompactDrawerPointerDown(event: PointerEvent) {
  if (selectedId.value && event.button === 0 && event.target instanceof Element && event.target.closest('.board-viewport')
    && !event.target.closest('.field-actions, .formation-slot.source, button, a, input, [role="dialog"]')) {
    dismissFieldSelection()
  }
  if (!mobileRecordOpen.value && !mobileMoralePickerOpen.value) return
  const target = event.target instanceof HTMLElement ? event.target : null
  if (!target) return
  if (mobileInspectorOpen.value || target.closest('.mobile-card-inspector, .mobile-card-inspector-handle-global')) return
  if (target.closest('.mobile-record-overlay, .mobile-record-trigger, .mobile-record-restore, .mobile-morale-restore, .mobile-info-restore')) return
  closeCompactDrawers()
}
onMounted(() => {
  // This lifecycle block is also extracted and evaluated by DOM-less contract harnesses.
  if (typeof document !== 'undefined') {
    document.addEventListener('keydown', onCompactDrawerKeydown)
    document.addEventListener('pointerdown', onCompactDrawerPointerDown, true)
  }
  // useBattleViewportLayout's earlier mounted hook has now identified mobile mode.
  galleryViewportReady.value = true
  lastHiddenRevealSequence.value = Math.max(0, ...(props.game.recentEvents ?? []).map(event => event.sequence))
  lastPublicRevealSequence.value = lastHiddenRevealSequence.value
  lastDiceSequence.value = lastHiddenRevealSequence.value
})
onBeforeUnmount(() => {
  if (typeof document !== 'undefined') {
    document.removeEventListener('keydown', onCompactDrawerKeydown)
    document.removeEventListener('pointerdown', onCompactDrawerPointerDown, true)
  }
  publicGalleryRead.dispose()
  resetCardPresentations()
  emit('replayPresentationChange', false)
})

function dispatchCommand(type: string, extra: Record<string, unknown> = {}) {
  if (props.readOnly) return
  if (l12State.pendingAction) return
  if (props.game.variant && (!variantWide.value || (teammateActing.value
    && (type !== 'resolvePrompt' || props.game.prompts?.some(p => p.promptId === extra.promptId && p.kind === 'response'))))) return
  if (type === 'mulligan') extra.cardInstanceIds = mulliganIds.value
  if (type === 'resolveDefense') {
    if (!Object.hasOwn(extra, 'cardInstanceIds'))
      extra.cardInstanceIds = defenseTargetType.value === 'legion' ? [...supportIds.value] : [...defenseIds.value]
  }
  if (variantSandbox.value || l12State.gmEnabled) sandboxAction(controlledPlayerIndex.value, { type, ...extra })
  else gameAction({ type, ...extra })
  if (type === 'resolveDefense') { defenseIds.value = []; supportIds.value = [] }
}
function freeCommand(type: string, extra: Record<string, unknown> = {}) {
  if (hasBlockingPrompt.value || freeActionBusy.value) return
  dispatchCommand(type, extra)
}
function continuePrompt(prompt: Prompt, extra: Record<string, unknown> = {}) {
  const live = props.game.prompts?.find(candidate => candidate.promptId === prompt.promptId)
  if (!live || decisionKey(live) !== decisionKey(prompt)) return
  if (boardInteractionSuspended.value || !presentationPrompts.value.some(candidate => decisionKey(candidate) === decisionKey(prompt))) return
  const { type, ...payload } = withPromptBinding(live, extra)
  dispatchCommand(type, payload)
}
const defenseDecisionContinuation = computed(() => Boolean(props.game.phase === 'Defense'
  && props.game.pendingDefense?.stage === 'DefenseChoice'
  && !playersShareTurn(controlledPlayerIndex.value, props.game.pendingDefense.attackerPlayer)))
const gameActionsBusy = computed(() => Boolean(boardInteractionSuspended.value || l12State.pendingAction
  || (cardPresentationBusy.value && !defenseDecisionContinuation.value)))
function gameActionsCommand(type: string, extra: Record<string, unknown> = {}) {
  if (boardInteractionSuspended.value) return
  if (defenseDecisionContinuation.value) {
    if (hasBlockingPrompt.value) return
    dispatchCommand(type, extra)
    return
  }
  freeCommand(type, extra)
}
function toggle(list: string[], id: string) {
  const index = list.indexOf(id)
  if (index >= 0) list.splice(index, 1); else list.push(id)
}
const expandableHand = computed(() => mobileLandscapeViewport.value && !props.readOnly
  && !props.gmPlacement && !boardInteractionSuspended.value && !hasBlockingPrompt.value
  && props.game.phase !== 'Mulligan' && props.game.phase !== 'GameOver'
  && !mobileRecordOpen.value && !mobileMoralePickerOpen.value && !publicReveal.value && !diceReveal.value
  && Boolean(me.value.hand?.length))
const handUnavailable = computed(() => freeActionBusy.value ? '请等待当前操作完成'
  : isMyMain.value || handPlayableIds.value.length ? '' : '当前阶段仅可查看')
// The explicit play step must already have armed this exact live card.
// A drop uses the same highlighted slot and click path as ordinary placement.
const mobilePlacementId = computed(() => {
  const card = selectedHandCard.value
  if (!expandableHand.value || !card || !playArmed.value || mode.value !== 'play'
    || !isMyMain.value || combat.value || freeActionBusy.value || mobileInspectorOpen.value
    || !canShowCardFace(card) || !playableIds.value.includes(card.instanceId)) return
  if (card.cardType === 'legion' || isCounter(card)) return card.instanceId
})
function dropHandCard(id: string, slot: HTMLElement) {
  if (id !== mobilePlacementId.value || !slot.isConnected || !slot.matches('.formation-slot.available')
    || slot.closest('[inert]') || Number(slot.dataset.tutorialPlayerIndex) !== controlledPlayerIndex.value) return
  slot.click()
}
function prepareHandInspection(id: string, tile: HTMLElement) {
  if (!expandableHand.value || mobileInspectorOpen.value || !tile.closest('.mobile-primary-hand')) return
  const card = me.value.hand?.find(item => item.instanceId === id)
  if (!card || !canShowCardFace(card)) return
  inspectedTarget = tile
  handInspection.value = id
  return true
}
function selectExpandedCard(card: Card) {
  if (!expandableHand.value || !playableHandIdsFor(controlledPlayerIndex.value).includes(card.instanceId)) return
  const live = me.value.hand?.find(item => item.instanceId === card.instanceId)
  if (!live || !canShowCardFace(live)) return
  selectHandFor(controlledPlayerIndex.value, live)
  void nextTick(() => {
    const selected = document.querySelector<HTMLElement>('.mobile-primary-hand .hand-card-wrap.selected')
    if (selected?.dataset.flipId === live.instanceId) selected.scrollIntoView({ block: 'nearest', inline: 'nearest' })
  })
}
// Limit payment information to a visible card in the controlled hand.
const mobileBattleCost = computed(() => {
  const face = explicitFace.value
  if (!face || face.hasPrintedCost === false || face.cardType === 'master') return
  const live = me.value.hand?.find(card => card.instanceId === face.instanceId)
  if (!live || !canShowCardFace(live)) return
  const play = Math.max(0, live.playCost ?? live.currentCost ?? live.cost)
  if (play !== live.cost) return { play, printed: live.cost }
})
const mobileStatusTexts = computed(() => {
  const card = explicitFace.value
  if (!card) return []
  const lines = new Set(statusTexts(card))
  if (card.activeKeywords?.length) lines.add(card.activeKeywords.join('、'))
  for (const effect of card.statusEffects ?? []) {
    if (!effect.label?.trim() || effect.kind === 'conditional-attack') continue
    const label = effect.label.trim() + (effect.kind === 'keyword-disabled' ? '已无效' : '')
    lines.add(effect.source ? `${label}（来源：${effect.source}）` : label)
  }
  const visible = (card.attachedCards ?? []).filter(canShowCardFace)
  if (visible.length) lines.add(`叠放 ${visible.length} 张 · ${visible.map(item => item.name).join('、')}`)
  return [...lines]
})
const handInspection = ref<string | null>(null)
watch(() => {
  if (!handInspection.value || !mobileInspectorOpen.value || !expandableHand.value) return null
  const card = me.value.hand?.find(item => item.instanceId === handInspection.value)
  return card && canShowCardFace(card) ? card : null
}, card => {
  if (!handInspection.value) return
  if (card) focusCard.value = card
  else {
    if (focusCard.value?.instanceId === handInspection.value) {
      mobileInspectorOpen.value = false
      focusCard.value = null
    }
    handInspection.value = null
  }
})
function pickHandCard(card: Card) {
  const task = handTask.value
  const id = card.instanceId
  if (!task || decisionLocked.value || !task.ids.includes(id) || inlinePromptInfoOpen.value) return
  focusCard.value = card
  boardControlMinimized.value = false
  const locked = lockedIds(task.prompt)
  if (locked.includes(id)) return
  if (handIds.value.includes(id)) handIds.value = handIds.value.filter(other => other !== id)
  else if (task.prompt.maxChoose === 1 && !locked.length) handIds.value = [id]
  else if (handIds.value.length < task.prompt.maxChoose) handIds.value.push(id)
}
function submitHandChoice(alternative = false) {
  const task = handTask.value
  if (!task || decisionLocked.value || inlinePromptInfoOpen.value) return
  const { prompt, alternate } = task
  if (alternative) {
    if (alternate) continuePrompt(prompt, { cardInstanceIds: [alternate] })
  } else if (canConfirmSelection(prompt, handIds.value)) {
    continuePrompt(prompt, { cardInstanceIds: [...handIds.value] })
  }
}
function selectedHandIdsFor(playerIndex: number) {
  if (props.readOnly) return []
  if (!isControlledPlayer(playerIndex)) return []
  if (activeCounter.value) return [activeCounter.value.card.instanceId]
  if (handPrompt.value) return handIds.value
  if (props.game.phase === 'Mulligan') return mulliganIds.value
  if (targetSource.value) return [targetSource.value.instanceId]
  if (!hasBlockingPrompt.value && props.game.phase === 'Defense' && props.game.pendingDefense?.stage === 'DefenseChoice') return defenseIds.value
  return selectedId.value ? [selectedId.value] : []
}
function playableHandIdsFor(playerIndex: number) {
  if (handTask.value && isControlledPlayer(playerIndex)) return handTask.value.ids
  return !props.readOnly && isControlledPlayer(playerIndex) && !freeActionBusy.value ? handPlayableIds.value : []
}
function selectHandFor(playerIndex: number, card: Card) {
  if (props.readOnly) { focusCard.value = card; return }
  if (isControlledPlayer(playerIndex) && promptOverlayRef.value?.pickCounter(card.instanceId)) return
  if (handPrompt.value?.playerIndex === playerIndex) return pickHandCard(card)
  if (isControlledPlayer(playerIndex)) selectHand(card)
  else focusCard.value = card
}
function playFromHandFor(playerIndex: number, card: Card) {
  if (props.readOnly) return
  if (isControlledPlayer(playerIndex)) playFromHand(card)
}
function slotFor(playerIndex: number, row: number, slot: number, card: Card | null) {
  if (card && isControlledPlayer(playerIndex)) masterPlayerIndex.value = null
  // A render callback must not invent inspector focus: it runs on every field repaint,
  // which used to leave a focused card set for the whole match.
  if (card && props.gmPlacement) focusCard.value = card
  if (props.gmPlacement && props.gmPlacement.targetPlayer === playerIndex) {
    if (card) { focusCard.value = card; return }
    gmAction({
      type: props.gmPlacement.type,
      targetPlayer: playerIndex,
      row,
      slot,
      triggerEffects: props.gmPlacement.triggerEffects,
      ...(props.gmPlacement.cardId ? { cardId: props.gmPlacement.cardId } : {}),
      ...(props.gmPlacement.cardInstanceId ? { cardInstanceId: props.gmPlacement.cardInstanceId } : {}),
    })
    emit('gmPlacementResolved')
    return
  }
  if (card && isControlledPlayer(playerIndex) && promptOverlayRef.value?.pickCounter(card.instanceId)) return
  if (isControlledPlayer(playerIndex)) ownSlot(row, slot, card)
  else enemySlot(row, slot, card)
}
function masterFor(playerIndex: number) {
  if (isControlledPlayer(playerIndex)) masterPlayerIndex.value = playerIndex
  else enemyMaster()
}
function fieldActionFor(playerIndex: number, action: 'attack' | 'move' | 'freeMove' | 'cavalryMove', card: Card) {
  if (isControlledPlayer(playerIndex)) fieldAction(action, card)
}
// 渗透者的费用由发动者支付，战场和卡牌所有者都不限制哪一方可以发动。
const opposingInfiltratorId = computed(() => {
  if (props.readOnly || !isMyMain.value || freeActionBusy.value || hasBlockingPrompt.value
    || mode.value !== 'play' || !selectedId.value || combat.value || activeMorale.value < 2) return null
  return enemy.value.field.flat().find(card => card && !card.hidden && isInfiltrator(card)
    && card.instanceId === selectedId.value)?.instanceId ?? null
})
function activateAbilityFor(playerIndex: number, card: Card, ability: string) {
  if (isControlledPlayer(playerIndex)
    || (ability === 'destroyInfiltrator' && card.instanceId === opposingInfiltratorId.value))
    activateAbility(card, ability)
}
function activateFactionAbilityFor(playerIndex: number, ability: string) {
  if (isControlledPlayer(playerIndex)) activateFactionAbility(ability)
}
function selectPublicCardFor(playerIndex: number, card: Card) {
  focusCard.value = card
  if (isControlledPlayer(playerIndex)) {
    masterPlayerIndex.value = null
    selectPublicCard(card)
  }
}
function inspectActiveDisaster() {
  if (!props.game.activeDisaster) return
  focusCard.value = props.game.activeDisaster
}
function targetableIdsFor(playerIndex: number) {
  if (boardTargetPrompt.value) return distributionFolded.value ? [] : boardTargetableIds.value
  if (isControlledPlayer(playerIndex) && supportDefense.value)
    return eligibleSupportIds.value
  return isControlledPlayer(playerIndex) ? promotionFoundationTargetIds.value : selectedAttackTargets.value
}
function selectionModeFor(playerIndex: number) {
  return Boolean(boardTargetPrompt.value || (isControlledPlayer(playerIndex)
    && supportDefense.value) || (isControlledPlayer(playerIndex)
    && (boardSlotPrompt.value || promotionFoundationTargetIds.value.length)))
}
function selectHand(card: Card) {
  focusCard.value = card
  if (hasBlockingPrompt.value) return
  if (props.game.phase === 'Mulligan') {
    if (!props.readOnly && !me.value.mulliganDone && !l12State.pendingAction) toggle(mulliganIds.value, card.instanceId)
    return
  }
  if (props.game.phase === 'Defense' && defenseTargetType.value === 'master') {
    if (masterDefense.value && !decisionLocked.value && handPlayableIds.value.includes(card.instanceId))
      toggle(defenseIds.value, card.instanceId)
    return
  }
  selectedId.value = selectedId.value === card.instanceId ? null : card.instanceId
  mode.value = 'play'
  playArmed.value = !mobileLandscapeViewport.value && selectedId.value === card.instanceId && (card.cardType === 'legion' || isCounter(card)) && playableIds.value.includes(card.instanceId)
}
function resolveBoardSlotPrompt(playerIndex: number, row: number, slot: number) {
  const prompt = boardSlotPrompt.value
  if (!prompt || !playersShareTurn(boardSlotTargetPlayerIndex.value, playerIndex)) return false
  const choice = `${row}:${slot}`
  if (prompt.validChoices.includes(choice)) continuePrompt(prompt, { choice })
  return true
}
function ownSlot(row: number, slot: number, card: Card | null) {
  if (resolveBoardSlotPrompt(me.value.playerIndex, row, slot)) return
  if (resourceSelectionPrompt.value) {
    if (card && paymentChoiceIds.value.includes(card.instanceId)) togglePaymentResource(card.instanceId)
    return
  }
  if (boardTargetPrompt.value) { if (card) selectBoardTarget(card); return }
  if (hasBlockingPrompt.value) { if (card) focusCard.value = card; return }
  if (props.game.phase === 'Defense' && defenseTargetType.value === 'legion') {
    if (!decisionLocked.value && row === 1 && card && eligibleSupportIds.value.includes(card.instanceId)) {
      toggle(supportIds.value, card.instanceId)
      focusCard.value = card
    }
    return
  }
  if (card && mode.value === 'play' && playArmed.value && selectedHandCard.value
    && promotionFoundationIdsFor(selectedHandCard.value).includes(card.instanceId)) {
    freeCommand('playCard', { cardInstanceId: selectedHandCard.value.instanceId, choice: `promotion:${card.instanceId}` })
    selectedId.value = null
    playArmed.value = false
    return
  }
  if (mode.value === 'play' && playArmed.value && isCounter(selectedHandCard.value) && row !== 1) return
  if (mode.value === 'play' && playArmed.value && selectedHandCard.value?.cardType === 'legion'
    && !isLegionPlacementRowAllowed(row)) return
  if (card && mode.value === 'play' && playArmed.value && selectedHandCard.value && handPlacementCanReplaceCounter.value
    && canReplaceOwnCoveredCounter(card, me.value.playerIndex, controlledPlayerIndex.value, row)) {
    freeCommand('playCard', { cardInstanceId: selectedHandCard.value.instanceId, row, slot, targetPlayerIndex: me.value.playerIndex })
    selectedId.value = null
    playArmed.value = false
    return
  }
  if (card) {
    selectedId.value = selectedId.value === card.instanceId ? null : card.instanceId
    focusCard.value = card
    mode.value = 'play'
    playArmed.value = false
    return
  }
  if (!selectedId.value || mode.value === 'attack') return
  if (mode.value === 'move' && !isLegionPlacementRowAllowed(row)) return
  if (mode.value === 'play' && !playArmed.value) return
  const commandType = mode.value === 'freeMove' ? 'move'
    : mode.value === 'move' || mode.value === 'cavalryMove' ? mode.value : 'playCard'
  freeCommand(commandType, {
    cardInstanceId: selectedId.value, row, slot,
    ...(mode.value === 'play' ? { targetPlayerIndex: me.value.playerIndex } : {}),
  })
  selectedId.value = null
  mode.value = 'play'
  playArmed.value = false
}
function confirmMobileMoralePayment(skip = false) {
  if (mixedBoardPayment.value) resolveBoardTarget(skip)
  else confirmResourcePayment(skip)
  mobileMoralePickerOpen.value = false
}
function cancelMobileMoralePayment() {
  if (mixedBoardPayment.value) {
    const prompt = mobilePaymentPrompt.value
    if (prompt?.validChoices.includes('cancel'))
      continuePrompt(prompt, { cardInstanceIds: ['cancel'] })
  } else cancelResourcePayment()
  mobileMoralePickerOpen.value = false
}
function enemySlot(row: number, slot: number, card: Card | null) {
  if (card) focusCard.value = card
  if (resolveBoardSlotPrompt(enemy.value.playerIndex, row, slot)) return
  if (resourceSelectionPrompt.value) {
    if (card && paymentChoiceIds.value.includes(card.instanceId)) togglePaymentResource(card.instanceId)
    return
  }
  if (boardTargetPrompt.value) { if (card) selectBoardTarget(card); return }
  if (hasBlockingPrompt.value) return
  if (mode.value === 'play' && playArmed.value && selectedHandCard.value && isInfiltrator(selectedHandCard.value) && !card) {
    if (!isLegionPlacementRowAllowed(row)) return
    freeCommand('playCard', { cardInstanceId: selectedHandCard.value.instanceId, row, slot, targetPlayerIndex: enemy.value.playerIndex })
    selectedId.value = null
    playArmed.value = false
    return
  }
  if (mode.value === 'play' && card && !card.hidden && isInfiltrator(card) && !props.readOnly && isMyMain.value) {
    selectedId.value = selectedId.value === card.instanceId ? null : card.instanceId
    focusCard.value = card
    playArmed.value = false
    return
  }
  if (card) attackSelected({ type: 'legion', instanceId: card.instanceId })
}
function attackSelected(target: Parameters<typeof attackOrder>[2]) {
  if (mode.value !== 'attack') return
  const order = attackOrder(selectedId.value, selectedAttackTargets.value, target)
  if (!order) return
  freeCommand('attack', order)
  selectedId.value = null
  mode.value = 'play'
}
function selectBoardTarget(card: Card) {
  const prompt = boardTargetPrompt.value
  if (distributionFolded.value) {
    if (canShowCardFace(card)) focusCard.value = card
    return
  }
  if (decisionLocked.value || !prompt || !boardTargetableIds.value.includes(card.instanceId)) return
  if (mobileInspectorOpen.value) mobileInspectorOpen.value = false
  focusCard.value = mobileLandscapeViewport.value ? card : targetSource.value ?? card
  boardTargetIds.value = selectTargetId(prompt, boardTargetIds.value, card.instanceId)
}
function resolveBoardTarget(skip = false) {
  const prompt = boardTargetPrompt.value
  if (!prompt) return
  const ids = skip ? ['skip'] : [...boardTargetIds.value]
  if (skip ? !prompt.validChoices.includes('skip') : !canConfirmSelection(prompt, ids)) return
  continuePrompt(prompt, { cardInstanceIds: ids })
}
function attackMaster() {
  if (hasBlockingPrompt.value) return
  attackSelected({ type: 'master' })
}
function enemyMaster() {
  if (hasBlockingPrompt.value) return
  if (mode.value === 'attack' && selectedId.value) return attackMaster()
  masterPlayerIndex.value = enemy.value.playerIndex
}
function activateMaster(ability: string) {
  if (hasBlockingPrompt.value) return
  if (ability === 'isisVictory') return activateOsirisVictory()
  freeCommand('activateAbility', { cardInstanceId: me.value.master.masterId, ability })
  masterPlayerIndex.value = null
}
function playFromHand(card: Card) {
  if (hasBlockingPrompt.value) return
  if (!playableIds.value.includes(card.instanceId)) return
  selectedId.value = card.instanceId
  focusCard.value = card
  mode.value = 'play'
  if (card.cardType === 'legion' || isCounter(card)) {
    playArmed.value = true
    return
  }
  freeCommand('playCard', { cardInstanceId: card.instanceId })
  selectedId.value = null
}
function fieldAction(action: Exclude<BoardMode, 'play'>, card: Card) {
  if (hasBlockingPrompt.value) return
  selectedId.value = card.instanceId
  focusCard.value = card
  mode.value = action
  playArmed.value = false
}
function cancelLocalAttackSelection() {
  if (mode.value !== 'attack' || combat.value || hasBlockingPrompt.value) return
  selectedId.value = null
  mode.value = 'play'
  playArmed.value = false
}
function selectPublicCard(card: Card) {
  if (hasBlockingPrompt.value) return
  selectedId.value = selectedId.value === card.instanceId ? null : card.instanceId
  focusCard.value = card
  mode.value = 'play'
}
function activateAbility(card: Card, ability: string) {
  if (hasBlockingPrompt.value) return
  if (ability === 'isisVictory') { activateOsirisVictory(); return }
  freeCommand('activateAbility', { cardInstanceId: card.instanceId, ability })
  selectedId.value = null
}
function activateOsirisVictory() {
  const osiris = osirisVictoryCard.value
  if (!osiris || !canActivateOsiris.value) return
  graveyardPlayer.value = null
  masterPlayerIndex.value = null
  focusCard.value = null
  promptMinimized.value = false
  selectedId.value = null
  freeCommand('activateAbility', { cardInstanceId: osiris.instanceId, ability: 'isisVictory' })
}
function activateFactionAbility(ability: string) {
  if (hasBlockingPrompt.value) return
  freeCommand('activateAbility', { cardInstanceId: `faction-${me.value.playerIndex}`, ability })
}
function statusTexts(card: Card) {
  return buildStatusTexts(card, instanceId => props.game.players.flatMap(player => player.field.flat())
    .find(candidate => candidate?.instanceId === instanceId) ?? undefined)
}</script>

<template>
  <VariantBoardBar v-if="game.variant && variantWide" class="variant-stage-bar"
    :class="{ 'with-gm-toggle': (variantSandbox || l12State.gmEnabled) && !gmPanelOpen, 'with-gm-panel': gmPanelOpen }"
    :game="game" :team="boardInteractionSuspended ? null : team" :seat="controlledPlayerIndex" :read-only="readOnly"
    :sandbox="variantSandbox" :can-act="((teamMain && !hasBlockingPrompt) || !!game.prompts?.some(p => p.playerIndex === game.you && p.kind === 'response')) && !boardInteractionSuspended && !l12State.pendingAction"
    @seat="switchSandboxSeat" @city="(cardInstanceId, ability) => freeCommand('activateAbility', { cardInstanceId, ability })"
    @operate="teamAction" @refresh="teamAction('refresh', team?.state.revision ?? 0)">
    <template #card="{ cardId }"><CardImage :card-id="cardId" :alt="cardId" intent="board" /></template>
  </VariantBoardBar>
  <div class="board-viewport" :data-table="fullTable ? true : undefined" :data-turn="mySideActive ? 'own' : 'rival'" :data-variant="game.variant?.variantId" :data-card-view="shortCards ? 'short' : 'full'"
    @pointerdown.capture="holdCardDisplay" @dragstart="holdCardDisplay" :class="{ 'compact-viewport': compactViewport, 'mobile-landscape-board': mobileLandscapeViewport, 'read-only-board': readOnly, 'referee-both-hands': readOnly && refereeLiveView && showBothHands, 'gm-panel-docked': gmPanelOpen && !compactViewport, 'board-target-active': Boolean(gmPlacement || boardTargetPrompt), 'board-slot-active': Boolean(boardSlotPrompt), 'board-control-expanded': !boardControlMinimized && Boolean(gmPlacement || boardTargetPrompt || boardSlotPrompt), 'board-unavailable': boardInteractionSuspended }" :data-l12-battle-layout="mobileLandscapeViewport ? 'mobile' : 'desktop'" :data-l12-mobile-landscape="mobileLandscapeViewport ? 'true' : undefined" :data-l12-board-unavailable="boardInteractionSuspended ? 'true' : undefined">
    <MobileBattleDock v-if="mobileLandscapeViewport" :suspended="boardInteractionSuspended" :full-table="fullTable" :replay="replayPlaybackSpeed != null" />
    <Teleport :to="landscapeTeleportTarget()">
      <div v-if="boardInteractionSuspended && game.phase !== 'GameOver'" class="board-unavailable-veil" data-l12-board-unavailable="true" role="alert" aria-live="assertive">
        <div class="recovery-message"
          :class="{ syncing: l12State.recoveryPhase === 'snapshot-mismatch' || l12State.recoveryPhase === 'snapshot-received' || l12State.recoveryPhase === 'session-claimed' }">
          <p><span class="recovery-spinner" aria-hidden="true"></span>{{ ['snapshot-mismatch', 'snapshot-received', 'session-claimed'].includes(l12State.recoveryPhase) ? '正在同步对局' : '正在恢复连接' }}</p>
          <small v-if="l12State.pendingAction">上次操作尚未确认，恢复后将核对</small>
          <small v-else-if="inlineInfoPrompt">之前的选择已失效，恢复后请重新选择。</small>
          <small v-else>操作已暂停<span v-if="l12State.retryCount && !['snapshot-mismatch', 'snapshot-received', 'session-claimed'].includes(l12State.recoveryPhase)"> · 第 {{ l12State.retryCount }} 次重连</span></small>
        </div>
      </div>
      <button v-if="mobileLandscapeViewport" type="button" class="mobile-card-inspector-handle mobile-card-inspector-handle-global" :class="{ open: mobileInspectorOpen }" :aria-expanded="mobileInspectorOpen" :aria-label="mobileInspectorOpen ? '收起详情' : '展开卡牌详情'" @click="mobileInspectorOpen = !mobileInspectorOpen">{{ mobileInspectorOpen ? '收起详情' : '卡牌详情' }}</button>
    </Teleport>
    <div v-bind="boardStageBindings">
      <div class="stage-layout" :inert="boardInteractionSuspended">
        <aside class="board-rail left-rail" :class="{ 'compact-secondary': useMarkerRail && (hasMasterMarkers(viewMe) || hasMasterMarkers(viewEnemy)) }">
          <span v-if="mobileLandscapeViewport" class="mobile-detail-handle-reservation" aria-hidden="true" />
          <div v-if="mobileTurn" class="mobile-turn-status" :class="mobileTurn.state">
            <span>{{ mobileTurn.title }}</span><span>{{ mobileTurn.label }}</span>
          </div>
          <div v-if="useMarkerRail && hasMasterMarkers(viewEnemy)" ref="upperMarkerHost" class="mobile-marker-rail opponent" />
          <section v-if="mobileLandscapeViewport && viewEnemy.specialZones?.trials?.length" class="mobile-extra-zone mobile-extra-zone-opponent" aria-label="对方额外区">
            <div>
              <button v-for="trial in viewEnemy.specialZones.trials" :key="trial.instanceId" type="button" class="mobile-extra-card"
                :class="{ concealed: trial.hidden, inactive: !trial.hidden && !trial.trialCompleted }"
                :disabled="trial.hidden" :title="trial.hidden ? '对方未揭示的试炼' : trial.name"
                @mouseenter="!trial.hidden && (focusCard = trial)" @click.stop="!trial.hidden && selectMobileTrialFor(viewEnemy.playerIndex, trial)">
                <img v-if="trial.hidden" class="trial-card-back" src="/assets/l12/trial-back-v3.webp" alt="对方未揭示的试炼" />
                <CardImage v-else :card-id="trial.cardId" :legacy-url="trial.imageUrl" :alt="trial.name" intent="board" eager />
                <b v-if="isCurrentTrial(viewEnemy.specialZones?.trials, trial)" aria-label="当前试炼进度">{{ trial.trialProgress ?? viewEnemy.specialZones?.trialLevel ?? 0 }}</b>
              </button>
            </div>
          </section>
          <div v-if="!mobileLandscapeViewport || sessionDisasters.length || game.activeDisaster" class="left-disaster-row"
            :class="{ 'near-disaster': game.disasterValue >= 8 }">
            <section v-if="sessionDisasters.length" class="grand-panel session-disaster-panel" aria-label="本局天灾">
              <h3>本局天灾</h3>
              <div class="session-disaster-strip">
                <button v-for="(card, index) in sessionDisasterSlots" :key="card?.instanceId ?? `hidden-disaster-${index}`"
                  :class="[sessionDisasterState(card), { hidden: !card || card.hidden, replaceable: game.disasterMode === 'custom' && l12State.gmEnabled && index < 3 }]" :disabled="!card || card.hidden" :title="card && !card.hidden ? (game.disasterMode === 'custom' && l12State.gmEnabled && index < 3 ? `${card.name} · 点击更换` : card.name) : '未揭示天灾'"
                  @click="card && focusSessionDisaster(card, index)" @mouseenter="card && isVisibleDisasterCard(card) && (focusCard = card)">
                  <img v-if="!card || card.hidden" :src="destructionRoundBackUrl" alt="未揭示天灾"/>
                  <img v-else :srcset="sessionDisasterIconUrl(card.cardId)" :src="disasterRoundUrl(card.cardId, card.imageUrl)"
                    :alt="card.name || '天灾'" @error="useOriginalDisasterImage"/>
                </button>
              </div>
            </section>
            <section class="grand-panel current-disaster-panel" data-ui-contract="left-current-disaster">
              <span v-if="!mobileLandscapeViewport" class="phase-disaster-value" data-ui-contract="phase-disaster-value">
                <b>{{ game.disasterValue }}</b>
                <span><img src="/assets/l12/disaster-icon-source.png" alt=""/>天灾值</span>
                <i aria-hidden="true"><em v-for="n in 9" :key="n" :class="{ filled: n <= game.disasterValue }" /></i>
              </span>
                <button type="button" class="current-disaster-card" :class="{ revealed: game.activeDisaster }" data-l12-zone="disaster" :disabled="!game.activeDisaster"
                  @mouseenter="game.activeDisaster && (focusCard = game.activeDisaster)" @click="inspectActiveDisaster">
                  <span v-if="game.activeDisaster" class="disaster-scene">
                    <CardImage :card-id="game.activeDisaster.cardId" :legacy-url="game.activeDisaster.imageUrl" :alt="game.activeDisaster.name" intent="board" eager />
                  </span>
                  <img v-else src="/assets/l12/card-back-disaster-v3.webp" alt="天灾牌背" />
                  <span class="mobile-current-disaster-copy"><b>当前天灾</b><i>{{ game.disasterMode === 'none' ? '未启用天灾' : game.activeDisaster?.name || '尚未揭示' }}</i></span>
                </button>
            </section>
            <section v-if="mobileLandscapeViewport" class="mobile-current-disaster-value" aria-label="当前天灾值">
              <img src="/assets/l12/disaster-icon-source.png" alt="" />
              <span>天灾值</span><b>{{ game.disasterValue }}</b>
            </section>
          </div>
          <section v-if="mobileLandscapeViewport && viewMe.specialZones?.trials?.length" class="mobile-extra-zone mobile-extra-zone-my" aria-label="我方额外区">
            <div>
              <button v-for="trial in viewMe.specialZones.trials" :key="trial.instanceId" type="button" class="mobile-extra-card"
                :class="{ concealed: trial.hidden, inactive: !trial.hidden && !trial.trialCompleted }"
                :title="trial.hidden ? '我方未揭示的试炼' : trial.name"
                @mouseenter="focusCard = trial" @click.stop="selectMobileTrialFor(viewMe.playerIndex, trial)">
                <img v-if="trial.hidden" class="trial-card-back" src="/assets/l12/trial-back-v3.webp" alt="我方未揭示的试炼" />
                <CardImage v-else :card-id="trial.cardId" :legacy-url="trial.imageUrl" :alt="trial.name" intent="board" eager />
                <b v-if="isCurrentTrial(viewMe.specialZones?.trials, trial)" aria-label="当前试炼进度">{{ trial.trialProgress ?? viewMe.specialZones?.trialLevel ?? 0 }}</b>
              </button>
            </div>
          </section>
          <div v-if="useMarkerRail && hasMasterMarkers(viewMe)" ref="lowerMarkerHost" class="mobile-marker-rail my" />
          <section class="grand-panel phase-column" aria-label="回合阶段">
            <b class="phase-owner">{{ readOnly ? game.players[game.activePlayer]?.name : mySideActive ? '我方回合' : '对方回合' }}</b>
            <PhaseTrack vertical :phase="phasePlaybackPhase ?? game.phase" :round="game.round" :active-side="mySideActive ? 'my' : 'opponent'" />
          </section>
          <div class="left-detail-layout">
            <div class="left-card-column">
              <div ref="inspectorAnchor" class="card-inspector-anchor" data-ui-contract="selected-card-inspector-anchor">
              <Teleport :to="landscapeTeleportTarget()" :disabled="!modalInspectorVisible">
                <div class="board-rail inspector-style-scope">
                  <div class="inspector-stack" data-ui-contract="selected-card-inspector-stack" :style="modalInspectorVisible ? inspectorFloatStyle : undefined" :class="{ 'card-inspector-floating': modalInspectorVisible }">
                    <section ref="inspectorPanel" class="grand-panel card-inspector archive-detail" data-ui-contract="selected-card-inspector" :key="modalInspectorVisible ? inspectorFace?.instanceId : undefined" :data-inspector-provenance="inspectorProvenance" :class="{ 'wide-inspector': wideInspector, 'horizontal-inspector': inspectorFace && isHorizontalCardType(inspectorFace.cardType), 'card-inspector-auto-face-suppressed': autoInspectorFaceSuppressed }">
                      <template v-if="inspectorFace && focusDetailCard">
                        <CardDetailContent :card="focusDetailCard" :show-catalog-only="false" />
                        <button v-if="canZoomArt" type="button" class="inspector-zoom" title="查看大图"
                          :aria-label="'查看大图 · ' + focusDetailCard.nameZh" aria-haspopup="dialog" @click.stop="artZoomed = true">
                          <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10" cy="10" r="6.5"/><path d="m15 15 6 6M7 10h6m-3-3v6"/></svg>
                        </button>
                        <InspectorArtDialog v-if="artZoomed && canZoomArt" :card="focusDetailCard" @close="artZoomed = false" />
                        <section v-if="statusTexts(inspectorFace).length" class="archive-effect battle-card-status"><b>当前状态</b><ul class="inspector-statuses"><li v-for="text in statusTexts(inspectorFace)" :key="text">{{ text }}</li></ul></section>
                      </template>
                      <div v-else class="empty-inspector">悬停或选择卡牌<br/>查看卡牌详情</div>
                    </section>
                    <BattleSpectatorSummary :spectators="game.spectators" />
                  </div>
                </div>
              </Teleport>
              </div>
              <div class="selected-card-utility-slot" data-ui-contract="selected-card-utility-dock">
                <BattleDockPortal lane="utility"><BattleUtilityDock @settings="emit('settings')" /></BattleDockPortal>
              </div>
            </div>
          </div>
        </aside>

        <main class="board-center" :class="{ 'choosing-morale': mobileLandscapeViewport && showMoraleDecision, 'timed-board': Boolean(l12State.rankedClock) }" data-l12-game-stage
          @pointerover="pointAtAttackTarget" @pointerout="pointAtAttackTarget"
          @focusin="pointAtAttackTarget" @focusout="pointAtAttackTarget"
          :data-field-decision="supportDefense ? 'support' : fieldDecision && !boardControlMinimized ? true : undefined">
          <HandArea :short-cards="shortCards" v-if="l12State.gmEnabled || showBothHands" class="opponent-hand" :class="{ 'mobile-primary-hand': mobilePrimaryHandPlayerIndex === viewEnemy.playerIndex }" :cards="viewEnemy.hand" :hand-thumbnail="handThumbnail" :player-index="viewEnemy.playerIndex"
            :selected-ids="selectedHandIdsFor(viewEnemy.playerIndex)"
            :selection-badge="handPrompt?.playerIndex === viewEnemy.playerIndex ? (handTask?.discard ? '弃置' : '已选') : blockerBadge(viewEnemy.playerIndex)"
            :playable-ids="playableHandIdsFor(viewEnemy.playerIndex)" :dim-unplayable="isControlledPlayer(viewEnemy.playerIndex) && game.phase !== 'Mulligan'"
            :show-play-action="!readOnly && !hasBlockingPrompt && isControlledPlayer(viewEnemy.playerIndex) && isMyMain && !freeActionBusy" :confirm-all-playable="mobileLandscapeViewport" :mobile-layout="mobileLandscapeViewport"
            :revision="game.revision" :placement-id="isControlledPlayer(viewEnemy.playerIndex) ? mobilePlacementId : undefined"
            @inspect="(id, tile) => { if (prepareHandInspection(id, tile)) mobileInspectorOpen = true }" @place="dropHandCard"
            @select="selectHandFor(viewEnemy.playerIndex, $event)" @play="playFromHandFor(viewEnemy.playerIndex, $event)" @focus="focusCard = $event" />
          <HandArea :short-cards="shortCards" v-else class="opponent-hand" :class="{ 'mobile-primary-hand': mobilePrimaryHandPlayerIndex === viewEnemy.playerIndex }" hidden :count="viewEnemy.handCount || 0" :player-index="viewEnemy.playerIndex" />
          <div class="board-status-lane opponent-status-lane" data-ui-contract="shared-external-clock-track">
            <PlayerTurnClock class="board-player-clock opponent-player-clock" ref="passiveWaitClock" :player-index="viewEnemy.playerIndex" side="opponent"
              :active="playersShareTurn(game.activePlayer, viewEnemy.playerIndex)" :team-turn="game.players.length > 2" :phase="game.phase" :ranked-clock="l12State.rankedClock" />
          </div>
          <div class="felt-board" data-l12-game-board data-ui-contract="persistent-board-safe-layout">
            <span class="presentation-zone-anchor" data-l12-zone="resolving" aria-hidden="true" />
            <!-- Capture the previous physical faces before Vue patches either seat. -->
            <ZoneMovementPresentationLayer :events="game.recentEvents ?? []" :match-id="game.matchId"
              :players="game.players" :prompts="game.prompts ?? []" :revision="game.revision"
              :synchronizing="synchronizingAuthoritySnapshot"
              :paused="modalPresentationPaused"
              :allow-compact-entry="ordinaryEntryPlayer !== undefined && isMyMain"
              :ordinary-entry-player="ordinaryEntryPlayer" :read-entry-wait="recentSocketWaitMs"
              :viewer-player-index="game.you" :playback-speed="replayPlaybackSpeed"
              :sequence-coordinator="cardPresentationCoordinator"
              @busy-change="replayZonePresentationBusy = $event" />
            <CardStateTransitionLayer :players="game.players" :events="game.recentEvents ?? []" :match-id="game.matchId" :revision="game.revision"
              :synchronizing="synchronizingAuthoritySnapshot"
              :paused="modalPresentationPaused"
              :playback-speed="replayPlaybackSpeed" :sequence-coordinator="cardPresentationCoordinator" />
            <PlayerMat :short-cards="shortCards" class="battlefield-half opponent-half" :player="viewEnemy" :marker-host="upperMarkerHost" :moving-faces="enemyMovingFaces" side="opponent" :controllable="isControlledPlayer(viewEnemy.playerIndex)"
              :mobile-layout="mobileLandscapeViewport"
              :active="playersShareTurn(game.activePlayer, viewEnemy.playerIndex) && !combat && !(mode === 'attack' && selectedId)" :viewer-player-index="game.you"
              :master-open="viewingMaster"
              :morale-decision="Boolean(moraleDecision)" :morale-source="simpleMorale?.source"
              :opposing-infiltrator-id="opposingInfiltratorId" :legion-placement-rows="allowedLegionPlacementRows"
              :selected-id="selectedId" :actions-enabled="upperInteraction.actionsEnabled" :placement-mode="upperInteraction.placementMode"
              :attack-mode="upperInteraction.attackMode" :move-mode="upperInteraction.moveMode"
              :free-move-mode="upperInteraction.freeMoveMode" :cavalry-move-mode="upperInteraction.cavalryMoveMode"
              :placement-can-replace-counter="handPlacementCanReplaceCounter" :placement-row="gmPlacement ? (isCounter(selectedHandCard) ? 1 : null) : handPlacementRow"
              :turn-serial="game.turnSerial" :round="game.round" :hidden-reveal-card="hiddenRevealCard" :interaction-prompt-active="Boolean(hasBlockingPrompt)"
              :selection-mode="selectionModeFor(viewEnemy.playerIndex)" :targetable-ids="targetableIdsFor(viewEnemy.playerIndex)"
              :prompt-slot-ids="playersShareTurn(boardSlotTargetPlayerIndex, viewEnemy.playerIndex) ? (boardSlotPrompt?.validChoices ?? noMatTargets) : noMatTargets"
              :attackable-ids="isControlledPlayer(viewEnemy.playerIndex) ? attackableIds : noMatTargets" :response-playable-ids="isControlledPlayer(viewEnemy.playerIndex) ? responsePlayableIds : noMatTargets"
              :damage-by-target="distributionFolded ? undefined : distribution?.byTarget" :damage-unit="distribution?.unit"
              :support-selection="supportDefense" :selected-target-ids="highlightedTargetIds" :public-target-ids="declaredPublicTargetIds" :response-target-ids="responseTargetIds" :counter-choice="activeCounter?.card.instanceId" :counter-source="activeCounter?.source" :decision-source-id="decisionSourceCard?.instanceId"
              :can-activate-osiris="isControlledPlayer(viewEnemy.playerIndex) && canActivateOsiris"
              :osiris-victory-disabled-reason="osirisVictoryDisabledReason"
              :combat-attacker-id="combat?.attackerOwner.playerIndex === viewEnemy.playerIndex ? combat.attacker.instanceId : null"
              :combat-target-id="combat?.targetOwner.playerIndex === viewEnemy.playerIndex ? combat.target?.instanceId : null"
              :combat-target-master="combat?.targetOwner.playerIndex === viewEnemy.playerIndex && !combat.target"
              :payment-choice-ids="readOnly ? undefined : paymentChoiceIds" :payment-selected-ids="mobileLandscapeViewport ? selectedPaymentIds : paymentResourceIds"
              :mobile-morale-picker="mobileMoralePickerEnabled"
              :master-targetable="!isControlledPlayer(viewEnemy.playerIndex) && !combat && selectedAttackTargets.includes('master')"
              @slot="(row, slot, card) => slotFor(viewEnemy.playerIndex, row, slot, card)" @master="masterFor(viewEnemy.playerIndex)"
              @focus="focusCard = $event" @inspect="inspectDialogCard" @graveyard="graveyardInspectionAllowed && (graveyardPlayer = $event)"
              @card-action="(action, card) => fieldActionFor(viewEnemy.playerIndex, action, card)"
              @ability="(card, ability) => activateAbilityFor(viewEnemy.playerIndex, card, ability)"
              @faction-ability="ability => activateFactionAbilityFor(viewEnemy.playerIndex, ability)"
              @select-card="card => selectPublicCardFor(viewEnemy.playerIndex, card)" @payment-resource="togglePaymentResource" @open-morale-payment="openMobileMoralePicker" />
            <div class="board-seam" data-ui-contract="phase-safe-track">
              <span class="board-midline-anchor" aria-hidden="true" />
            </div>
            <PhasePlayback :events="game.recentEvents ?? []" @phase-change="phasePlaybackPhase = $event" />
            <ActionPresentationLayer :events="game.recentEvents ?? []" :match-id="game.matchId" :player-names="boardPlayerNames"
              :turn="turnHandoff" :turn-blocked="turnHandoffBlocked"
              :synchronizing="synchronizingAuthoritySnapshot || boardInteractionSuspended"
              :paused="passivePresentationPaused" />
            <TroopsRollLayer :events="game.recentEvents ?? []" :match-id="game.matchId" />
            <BoardTargetLine v-if="attackPreview && selectedId && aimedTarget" :key="aimedTarget"
              :source="selectedId" :target="aimedTarget === 'master' ? 'master-' + enemy.playerIndex : aimedTarget" />
            <BoardTargetLine v-if="targetLineVisible && targetSource && lastTarget"
              :key="[targetSource.instanceId, lastTarget.id, game.revision].join(':')"
              :source="targetSource.instanceId" :target="lastTarget.id" />
            <AttackConnectionPresentationLayer :pending-defense="game.pendingDefense" :events="game.recentEvents ?? []" :players="game.players"
              :defense-choice="defenseChoice" :support-ids="supportDefense ? supportIds : undefined" :board-scale="scale"
              :match-id="game.matchId" :revision="game.revision" :viewer-player-index="game.you"
              :synchronizing="synchronizingAuthoritySnapshot" :paused="modalPresentationPaused" />
            <TroopsDeltaFloats :events="game.recentEvents ?? []" :match-id="game.matchId" :paused="modalPresentationPaused" />
            <DrawFlightLayer :events="game.recentEvents ?? []" :match-id="game.matchId" :paused="modalPresentationPaused"
              :revision="game.revision" :synchronizing="synchronizingAuthoritySnapshot" />
            <DeckPulseLayer :events="game.recentEvents ?? []" :match-id="game.matchId" :paused="modalPresentationPaused" />
            <CombatMotionPresentationLayer :events="game.recentEvents ?? []" :match-id="game.matchId"
              :playback-speed="replayPlaybackSpeed" :sequence-coordinator="cardPresentationCoordinator"
              :paused="modalPresentationPaused" :synchronizing="synchronizingAuthoritySnapshot" :revision="game.revision"
              @busy-change="replayCombatPresentationBusy = $event"
              @presentation-change="combatPresentationBusy = $event" />
            <Teleport :to="landscapeTeleportTarget()">
              <Transition name="public-reveal" @after-leave="finishPublicReveal">
                <div v-if="publicReveal && !visibleBoardPromptId" :key="publicReveal.ownerKey"
                  ref="publicRevealElement" class="public-reveal-animation"
                  :class="{ 'public-reveal-animation--text-only': !publicReveal.cards.length }"
                  data-ui-contract="public-card-reveal-animation" :data-presentation-kind="publicReveal.kind"
                  :data-entry-transaction-key="publicReveal.transactionKey" :data-presentation-owner-key="publicReveal.ownerKey"
                  @vue:mounted="onPublicRevealMounted">
                  <div v-if="publicReveal.cards.length" class="public-reveal-cards">
                    <CardImage v-for="entry in publicRevealFaces" :key="`${entry.ownerKey}:${entry.card.instanceId}`" :card-id="entry.card.cardId" :legacy-url="entry.card.imageUrl" :alt="entry.card.name" intent="detail" eager
                      :class="{ horizontal: isHorizontalCardType(entry.card.cardType), 'public-reveal-card-ready': publicRevealReadyInstanceIds.has(entry.card.instanceId), 'public-reveal-card-pending': !publicRevealReadyInstanceIds.has(entry.card.instanceId) }"
                      @load="markPublicRevealCardReady(entry.ownerKey, entry.card, $event)" />
                  </div>
                  <strong class="l12-effect-body l12-effect-body--prominent">{{ publicReveal.text }}</strong>
                </div>
              </Transition>
              <Transition name="dice-reveal">
                <div v-if="diceReveal && !visibleBoardPromptId" :key="diceReveal.sequence" class="dice-reveal-animation" :class="{ settled: diceReveal.settled }" data-ui-contract="dice-event-animation">
                  <div class="dice-reveal-values">
                    <span v-for="(value, index) in diceReveal.animatedValues" :key="index" class="dice-reveal-die">
                      <small v-if="diceReveal.labels[index]">{{ diceReveal.labels[index] }}</small>
                      <b>{{ value }}</b>
                    </span>
                  </div>
                  <strong :class="{ 'dice-pair-caption': diceReveal.labels.length }">
                    {{ diceReveal.text }}<template v-if="diceReveal.settled && diceReveal.outcome"> · {{ diceReveal.outcome }}</template>
                  </strong>
                </div>
              </Transition>
            </Teleport>
            <BattleDockPortal lane="context">
              <div v-if="promotionHint" class="board-mode-hint promotion-price" role="status">{{ promotionHint }}</div>
            </BattleDockPortal>
            <BattleDockPortal lane="context"><div v-if="mode === 'attack' && selectedId && !combat && !hasBlockingPrompt" class="board-mode-hint" data-ui-contract="cancel-local-attack-selection">
              <span v-if="attackPreview" class="attack-estimate" aria-live="polite">
                <template v-if="attackPreview.kind === 'legion'">
                  <b :class="{ behind: attackPreview.difference < 0 }">{{ attackPreview.attack }} vs {{ attackPreview.defense }}
                    <template v-if="attackPreview.difference"> · {{ attackPreview.difference > 0 ? '+' : '' }}{{ attackPreview.difference }}</template>
                    <small v-else>兵力相同</small>
                  </b>
                  <small>当前兵力 · 未计支援与后续效果</small>
                </template>
                <template v-else>
                  <b><small>主宰伤害</small> {{ attackPreview.damage }}
                    <template v-if="attackPreview.after !== null"> · {{ attackPreview.hp }} → {{ attackPreview.after }}</template>
                  </b>
                  <small>预估 · 未计抵挡与后续效果</small>
                </template>
              </span>
              <span v-else>请选择进攻对象</span><button type="button" @click="cancelLocalAttackSelection">取消</button>
              <button v-if="mobileLandscapeViewport && previewEnabled" type="button" @click="cycleAttackPreview">预估</button>
            </div></BattleDockPortal>
            <BattleDockPortal lane="context"><div v-if="combat && !activeBoardPromptId && !game.prompts?.length" class="combat-presentation" :class="{ 'combat-presentation--passive': game.pendingDefense?.stage !== 'DefenseChoice' }">
              <div v-if="defenseChoice && mobileLandscapeViewport && !combatDecisionMinimized" class="defense-versus">
                <b>{{ combat.attacker.name }}</b><span>进攻{{ masterDefense ? '主宰' : combat.targetName }}</span>
              </div>
              <div v-else-if="!defenseChoice || (!mobileLandscapeViewport && !defenseDock)" class="combat-versus">
                <small v-if="mobileLandscapeViewport" class="combat-stage-label">{{ combatStageLabel }}</small>
                <span :class="combat.attackerOwner.playerIndex === game.you ? 'mine' : 'opponent'">{{ combat.attackerOwner.playerIndex === game.you ? '我方' : '对方' }} · {{ combat.attacker.name }}</span>
                <b>{{ combat.attackValue }}<small>{{ combat.attackUnit }}</small></b>
                <em aria-label="进攻">→</em>
                <span :class="combat.targetOwner.playerIndex === game.you ? 'mine' : 'opponent'">{{ combat.targetOwner.playerIndex === game.you ? '我方' : '对方' }} · {{ combat.targetName }}</span>
                <b>{{ combat.targetValue }}<small>{{ combat.targetUnit }}</small></b>
              </div>
              <button v-if="mobileLandscapeViewport && defenseChoice && !combatDecisionMinimized"
                class="combat-decision-minimize" type="button" aria-label="最小化支援或抵挡选择" @click="combatDecisionMinimized = true">−</button>
              <BattleDockPortal lane="primary">
                <Teleport :to="recordPanel || 'body'" :disabled="!defenseDock">
                  <button v-if="defenseDock && combatDecisionMinimized" type="button" class="defense-dock-restore"
                    @click="combatDecisionMinimized = false">恢复{{ defenseTargetType === 'master' ? '抵挡' : '支援' }}<template v-if="masterDefense"> · 已选 {{ defenseIds.length }} 张</template><template v-else> · 已选 {{ supportIds.length }} 个</template></button>
                  <div v-if="defenseChoice && !combatDecisionMinimized"
                    class="combat-resolution-panel" :class="{ 'defense-docked': defenseDock, 'master-defense': masterDefense, 'support-defense': supportDefense }">
                    <button v-if="defenseDock" class="defense-dock-fold" type="button" aria-label="最小化支援或抵挡选择" @click="combatDecisionMinimized = true">最小化</button>
                    <GameActions :attacker-name="combat.attacker.name" :target-name="combat.targetName" :game="game" :me="me" :mode="mode" :selected-id="selectedId"
                      :mulligan-count="mulliganIds.length" :defense-ids="defenseIds" :defense-target-type="defenseTargetType"
                      :support-ids="supportIds" :can-support="eligibleSupportIds.length > 0" :support-ready="supportReady" :busy="gameActionsBusy" @command="gameActionsCommand" />
                  </div>
                </Teleport>
              </BattleDockPortal>
            </div></BattleDockPortal>
            <BattleDockPortal lane="context"><button v-if="mobileLandscapeViewport && combat && defenseChoice && combatDecisionMinimized"
              class="combat-decision-restore" type="button" @click="combatDecisionMinimized = false"><template v-if="masterDefense">恢复抵挡 · {{ defenseIds.length }} 张</template><template v-else>恢复支援 · {{ supportIds.length }} 个</template></button></BattleDockPortal>
            <PlayerMat :short-cards="shortCards" class="battlefield-half my-half" :player="viewMe" :marker-host="lowerMarkerHost" :moving-faces="myMovingFaces" side="my" :controllable="isControlledPlayer(viewMe.playerIndex)"
              :mobile-layout="mobileLandscapeViewport"
              :active="playersShareTurn(game.activePlayer, viewMe.playerIndex) && !combat && !(mode === 'attack' && selectedId)" :viewer-player-index="game.you"
              :master-open="viewingMaster"
              :morale-decision="Boolean(moraleDecision)" :morale-source="simpleMorale?.source"
              :opposing-infiltrator-id="opposingInfiltratorId" :legion-placement-rows="allowedLegionPlacementRows"
              :turn-serial="game.turnSerial" :round="game.round" :hidden-reveal-card="hiddenRevealCard" :interaction-prompt-active="Boolean(hasBlockingPrompt)"
              :selected-id="selectedId" :actions-enabled="lowerInteraction.actionsEnabled" :placement-mode="lowerInteraction.placementMode"
              :attack-mode="lowerInteraction.attackMode" :move-mode="lowerInteraction.moveMode"
              :free-move-mode="lowerInteraction.freeMoveMode" :cavalry-move-mode="lowerInteraction.cavalryMoveMode"
              :placement-can-replace-counter="handPlacementCanReplaceCounter" :placement-row="gmPlacement ? (isCounter(selectedHandCard) ? 1 : null) : handPlacementRow"
              :selection-mode="selectionModeFor(viewMe.playerIndex)" :targetable-ids="targetableIdsFor(viewMe.playerIndex)"
              :prompt-slot-ids="playersShareTurn(boardSlotTargetPlayerIndex, viewMe.playerIndex) ? (boardSlotPrompt?.validChoices ?? noMatTargets) : noMatTargets"
              :attackable-ids="isControlledPlayer(viewMe.playerIndex) ? attackableIds : noMatTargets" :response-playable-ids="isControlledPlayer(viewMe.playerIndex) ? responsePlayableIds : noMatTargets"
              :damage-by-target="distributionFolded ? undefined : distribution?.byTarget" :damage-unit="distribution?.unit"
              :support-selection="supportDefense" :selected-target-ids="highlightedTargetIds" :public-target-ids="declaredPublicTargetIds" :response-target-ids="responseTargetIds" :counter-choice="activeCounter?.card.instanceId" :counter-source="activeCounter?.source" :decision-source-id="decisionSourceCard?.instanceId" :payment-choice-ids="readOnly ? undefined : paymentChoiceIds" :payment-selected-ids="mobileLandscapeViewport ? selectedPaymentIds : paymentResourceIds" :mobile-morale-picker="mobileMoralePickerEnabled"
              :can-activate-osiris="isControlledPlayer(viewMe.playerIndex) && canActivateOsiris"
              :osiris-victory-disabled-reason="osirisVictoryDisabledReason"
              :combat-attacker-id="combat?.attackerOwner.playerIndex === viewMe.playerIndex ? combat.attacker.instanceId : null"
              :combat-target-id="combat?.targetOwner.playerIndex === viewMe.playerIndex ? combat.target?.instanceId : null"
              :combat-target-master="combat?.targetOwner.playerIndex === viewMe.playerIndex && !combat.target"
              :master-targetable="!isControlledPlayer(viewMe.playerIndex) && !combat && selectedAttackTargets.includes('master')"
              @slot="(row, slot, card) => slotFor(viewMe.playerIndex, row, slot, card)" @master="masterFor(viewMe.playerIndex)"
              @focus="focusCard = $event" @inspect="inspectDialogCard" @graveyard="graveyardInspectionAllowed && (graveyardPlayer = $event)"
              @card-action="(action, card) => fieldActionFor(viewMe.playerIndex, action, card)"
              @select-card="card => selectPublicCardFor(viewMe.playerIndex, card)"
              @ability="(card, ability) => activateAbilityFor(viewMe.playerIndex, card, ability)"
              @faction-ability="ability => activateFactionAbilityFor(viewMe.playerIndex, ability)"
              @payment-resource="togglePaymentResource" @open-morale-payment="openMobileMoralePicker" />
          </div>
          <div class="board-status-lane my-status-lane" data-ui-contract="shared-external-clock-track">
            <PlayerTurnClock class="board-player-clock my-player-clock" :player-index="viewMe.playerIndex" side="my"
              :active="playersShareTurn(game.activePlayer, viewMe.playerIndex)" :team-turn="game.players.length > 2" :phase="game.phase" :ranked-clock="l12State.rankedClock" />
          </div>
          <MobileHandDrawer ref="handDrawer" v-if="expandableHand && !showMoraleDecision" :key="controlledPlayerIndex" :cards="me.hand ?? []"
            :selected="selectedHandIdsFor(controlledPlayerIndex)" :playable="playableHandIdsFor(controlledPlayerIndex)"
            :unavailable="handUnavailable" :reading="mobileInspectorOpen"
            @restore-card="focusHandTile" @select="selectExpandedCard" @inspect="handInspection = $event.instanceId; mobileInspectorOpen = true" />
          <HandArea :short-cards="shortCards" v-if="spectatorLiveView && !showBothHands" class="spectator-hand" :class="{ 'mobile-primary-hand': mobilePrimaryHandPlayerIndex === viewMe.playerIndex }" hidden :count="viewMe.handCount || 0" :player-index="viewMe.playerIndex" />
          <HandArea :short-cards="shortCards" v-else :class="{ 'mobile-primary-hand': mobilePrimaryHandPlayerIndex === viewMe.playerIndex }" :cards="viewMe.hand" :hand-thumbnail="handThumbnail" :player-index="viewMe.playerIndex" :selected-ids="selectedHandIdsFor(viewMe.playerIndex)"
            :selection-badge="handPrompt?.playerIndex === viewMe.playerIndex ? (handTask?.discard ? '弃置' : '已选') : blockerBadge(viewMe.playerIndex)"
            :playable-ids="playableHandIdsFor(viewMe.playerIndex)" :dim-unplayable="isControlledPlayer(viewMe.playerIndex) && game.phase !== 'Mulligan'"
            :show-play-action="!readOnly && !hasBlockingPrompt && isControlledPlayer(viewMe.playerIndex) && isMyMain && !freeActionBusy" :confirm-all-playable="mobileLandscapeViewport" :mobile-layout="mobileLandscapeViewport"
            :revision="game.revision" :placement-id="isControlledPlayer(viewMe.playerIndex) ? mobilePlacementId : undefined"
            @inspect="(id, tile) => { if (prepareHandInspection(id, tile)) mobileInspectorOpen = true }" @place="dropHandCard"
            @select="selectHandFor(viewMe.playerIndex, $event)" @play="playFromHandFor(viewMe.playerIndex, $event)" @focus="focusCard = $event" />
          <Teleport to="body" :disabled="mobileLandscapeViewport">
            <MoraleDecisionPanel v-if="showMoraleDecision && moraleDecision && simpleMorale && resourceSelectionPrompt"
              :key="decisionKey(resourceSelectionPrompt)" :style="mobileLandscapeViewport ? undefined : paymentDock"
              :mobile="mobileLandscapeViewport" :decision="moraleDecision" :prompt="resourceSelectionPrompt"
              :title="simpleMorale.title.replace('张可选士气','张士气')" :source="simpleMorale.source" :player="me" :round="game.round"
              :selected="paymentResourceIds" :busy="decisionLocked" :ready="canConfirmSelection(resourceSelectionPrompt,paymentResourceIds)"
              @toggle="togglePaymentResource" @reset="resetMoraleDecision" @minimize="boardControlMinimized = true"
              @confirm="confirmResourcePayment(false)" @skip="confirmResourcePayment(true)" @cancel="cancelResourcePayment" />
          </Teleport>
        </main>

        <aside class="board-rail right-rail">
          <!-- Phone status lanes are intentionally not over the hands.  A timed
               match instead receives its own reserved pair of compact clocks in
               this otherwise unused section of the right rail. -->
          <BattleDockPortal lane="tools"><section class="grand-panel player-panel" data-ui-contract="complete-player-summary">
            <div v-if="mobileLandscapeViewport" class="mobile-player-summary-strip" aria-label="玩家信息">
              <BattlePlayerIdentity side-label="对方" :player="viewEnemy" :tier-label="battleTierLabel(enemyBadge)"
                :placement-title="identityLabel(enemyBadge?.placementTitle)" :master-title="identityLabel(enemyBadge?.masterTitle)"
                :faction="viewEnemy.faction" :faction-label="factionLabel(viewEnemy.faction)" :connection-label="connectionLabel(viewEnemy.playerIndex)" :connected="playerConnection(viewEnemy.playerIndex)" compact-facts />
              <div class="mobile-roster">
                <div v-for="(seat, n) in [viewEnemy, viewMe]" :key="seat.playerIndex">
                  <small>{{ n ? '我方' : '对方' }} · {{ battleTierLabel(n ? myBadge : enemyBadge) }}
                    <i :title="connectionLabel(seat.playerIndex)" :aria-label="connectionLabel(seat.playerIndex)"
                      :class="{ offline: playerConnection(seat.playerIndex) !== true }" />
                  </small>
                  <strong :title="seat.name" dir="auto">{{ seat.name }}</strong>
                  <span :aria-label="'手牌 ' + (seat.handCount ?? seat.hand?.length ?? 0)">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" aria-hidden="true">
                      <path d="M4 18 1 6 5 5M8 18 6 4 10 3M10 20 12 4 23 6 20 22Z"/>
                    </svg>{{ seat.handCount ?? seat.hand?.length ?? 0 }}
                  </span>
                </div>
              </div>
            </div>
            <template v-else>
              <BattlePlayerIdentity side-label="对方" :player="viewEnemy" :rank="battleRank(enemyBadge)" :tier-label="battleTierLabel(enemyBadge)"
                :placement-title="identityLabel(enemyBadge?.placementTitle)" :master-title="identityLabel(enemyBadge?.masterTitle)"
                :faction="viewEnemy.faction" :faction-label="factionLabel(viewEnemy.faction)" :connection-label="connectionLabel(viewEnemy.playerIndex)" :connected="playerConnection(viewEnemy.playerIndex)" />
              <hr/>
              <BattlePlayerIdentity side-label="我方" :player="viewMe" :rank="battleRank(myBadge)" :tier-label="battleTierLabel(myBadge)"
                :placement-title="identityLabel(myBadge?.placementTitle)" :master-title="identityLabel(myBadge?.masterTitle)"
                :faction="viewMe.faction" :faction-label="factionLabel(viewMe.faction)" :connection-label="connectionLabel(viewMe.playerIndex)" :connected="playerConnection(viewMe.playerIndex)" />
            </template>
          </section></BattleDockPortal>
          <BattleDockPortal lane="context"><button v-if="mobileLandscapeViewport" type="button" class="mobile-record-trigger" @click="mobileRecordOpen = true; mobileRecordMinimized = false">对局记录</button></BattleDockPortal>
          <BattleDockPortal lane="tools"><section v-if="mobileLandscapeViewport && mobileClockSeat != null"
            ref="mobileClockHost" class="mobile-timed-clocks" aria-label="当前对局计时">
            <PlayerTurnClock class="mobile-rail-clock" :player-index="mobileClockSeat"
              :side="mobileClockSeat === viewMe.playerIndex ? 'my' : 'opponent'"
              :active="playersShareTurn(game.activePlayer, mobileClockSeat)" :team-turn="game.players.length > 2" :phase="game.phase" :ranked-clock="l12State.rankedClock" />
          </section></BattleDockPortal>
          <BattleStackBar v-if="!mobileLandscapeViewport && !activeCounter" :stack="game.effectStack ?? []" :names="logPlayerNames" :you="viewMe.playerIndex" :teams="game.variant?.seats" :neutral="neutralLogView" />
          <section ref="recordPanel" class="grand-panel log-panel record-log"><h3>对局记录</h3>
            <BattleEventLog :first-player="logFirstPlayer" :pending-combat-id="pendingCombatId" :key="logPerspective" :events="game.recentEvents ?? []" :you="viewMe.playerIndex" :names="logPlayerNames" :neutral-view="neutralLogView" :is-allied-turn="game.variant ? isAlliedTurn : undefined" @focus="focusCard = $event" />
            <BattleDockPortal lane="context">
              <div ref="passiveWaitTarget" class="passive-wait-slot" data-ui-contract="passive-wait-slot" />
            </BattleDockPortal>
            <BattleDockPortal lane="context"><nav :ref="bindInspectionReturns" class="battle-inspection-returns" aria-label="恢复查阅窗口" /></BattleDockPortal>
          </section>
          <BattleDockPortal lane="primary"><OperationDeadlineNotice v-if="!combat && !readOnly" :clock-host="portraitDock ? mobileClockHost : null" :ranked-clock="l12State.rankedClock" :player-index="viewMe.playerIndex" :phase="game.phase" /><section v-if="!combat && !readOnly" class="grand-panel action-panel" aria-label="操作" :class="{ 'mobile-context-actions': mobileLandscapeViewport }"><GameActions :game="game" :me="me" :mode="mode" :selected-id="selectedId"
            :mulligan-count="mulliganIds.length" :defense-ids="defenseIds" :defense-target-type="defenseTargetType"
            :support-ids="supportIds" :can-support="eligibleSupportIds.length > 0" :support-ready="supportReady" :busy="gameActionsBusy" @command="gameActionsCommand" /></section></BattleDockPortal>
        </aside>
      </div>
      <Teleport :to="landscapeTeleportTarget()">
        <section v-if="mobileLandscapeViewport && mobileRecordOpen" class="mobile-record-overlay mobile-safe-overlay" @keydown.tab.stop="handleDialogKeydown($event, $event.currentTarget as HTMLElement, closeCompactDrawers)" role="dialog" aria-modal="true" aria-label="对局记录">
          <header><h2>对局记录</h2><BattleWindowActions class="mobile-record-actions" kind="mobile-record"
            @minimize="mobileRecordOpen = false; mobileRecordMinimized = true" @close="mobileRecordOpen = false; mobileRecordMinimized = false" /></header>
          <BattleEventLog :first-player="logFirstPlayer" :pending-combat-id="pendingCombatId" ref="mobileLog" :key="logPerspective" :resume="savedReading" :events="game.recentEvents ?? []" :you="viewMe.playerIndex" :names="logPlayerNames" :neutral-view="neutralLogView" :is-allied-turn="game.variant ? isAlliedTurn : undefined" @focus="focusCard = $event" />
        </section>
      </Teleport>
      <BattleDockPortal lane="context"><button v-if="mobileLandscapeViewport && mobileRecordMinimized" class="mobile-record-restore" type="button" @click="mobileRecordOpen = true; mobileRecordMinimized = false">恢复对局记录</button></BattleDockPortal>
      <Teleport :to="landscapeTeleportTarget()">
        <Transition name="mobile-card-inspector">
          <aside v-if="mobileLandscapeViewport && mobileInspectorOpen" class="mobile-card-inspector mobile-safe-overlay" @keydown.esc.stop.prevent="mobileInspectorOpen = false" @keydown.tab.stop="handleDialogKeydown($event, $event.currentTarget as HTMLElement, dismissMobileLayer)" role="dialog" aria-modal="false" aria-label="卡牌详情">
            <header><div><small>卡牌详情</small><h2>{{ explicitFace?.name || '选择一张卡牌' }}</h2></div><button type="button" @click="mobileInspectorOpen = false">{{ inlineInfoPrompt ? '返回选择' : '收起' }}</button></header>
            <div v-if="focusCard && focusDetailCard" class="archive-detail mobile-card-detail-body">
              <CardDetailContent :card="focusDetailCard" :show-catalog-only="false" :battle-cost="mobileBattleCost" />
              <section v-if="mobileStatusTexts.length" class="archive-effect battle-card-status"><b>当前状态</b><ul class="inspector-statuses"><li v-for="text in mobileStatusTexts" :key="text">{{ text }}</li></ul></section>
            </div>
            <p v-else class="mobile-inspector-empty">点击手牌、场上卡牌、圣物、试炼或当前天灾，即可在此查看完整信息。</p>
          </aside>
        </Transition>
      </Teleport>
      <Teleport v-if="mobileLandscapeViewport && mobileTrialAbilityCard" :to="mobileTrialAbilityMinimized && battleDock.inspections ? battleDock.inspections : landscapeTeleportTarget()">
        <div class="mobile-trial-ability-overlay mobile-safe-overlay" :class="{ minimized: mobileTrialAbilityMinimized }" @click.self="closeMobileTrialAbility">
          <section v-if="mobileTrialAbilityMinimized" class="mobile-trial-ability-minimized">
            <button type="button" :aria-label="`展开：${mobileTrialAbilityCard.name}`" :title="mobileTrialAbilityCard.name" @click="mobileTrialAbilityMinimized = false">试炼</button>
          </section>
          <section v-else class="mobile-trial-ability-dialog" role="dialog" aria-modal="true" aria-label="试炼能力">
            <BattleWindowActions kind="mobile-trial-ability" @minimize="mobileTrialAbilityMinimized = true" @close="closeMobileTrialAbility" />
            <CardImage :card-id="mobileTrialAbilityCard.cardId" :legacy-url="mobileTrialAbilityCard.imageUrl" :alt="mobileTrialAbilityCard.name" intent="detail" eager role="button" tabindex="0" aria-label="选择试炼卡牌" @mouseenter="focusCard = mobileTrialAbilityCard" @click="focusCard = mobileTrialAbilityCard" />
            <div class="mobile-trial-ability-content">
              <small>{{ mobileTrialAbilityCard.trialCompleted ? '已完成试炼' : `试炼进度 ${mobileTrialAbilityCard.trialProgress ?? 0}/8` }}</small>
              <h2>{{ mobileTrialAbilityCard.name }}</h2>
              <p v-if="!mobileTrialAbilityEntries.length" class="l12-effect-body">{{ mobileTrialAbilityCard.effectText || '暂无可发动能力' }}</p>
              <div v-else class="mobile-trial-ability-actions" data-ui-contract="equal-option-group">
                <button v-for="entry in mobileTrialAbilityEntries" :key="entry.id" type="button" class="l12-effect-body l12-effect-body--compact"
                  :disabled="mobileTrialAbilityDisabled(entry)" :title="mobileTrialAbilityTitle(entry)"
                  @click="activateMobileTrialAbility(entry)">{{ entry.label }}</button>
              </div>
              <span v-if="!mobileTrialActionsEnabled" class="mobile-trial-ability-hint">{{ hasBlockingPrompt ? '请先完成当前提示' : l12State.pendingAction ? '上一操作正在处理中' : cardPresentationBusy ? '当前演示尚未结束' : '仅在我方主要阶段可以发动' }}</span>
            </div>
          </section>
        </div>
      </Teleport>
      <Teleport :to="landscapeTeleportTarget()">
        <section v-if="mobileMoralePickerEnabled && mobileMoralePickerOpen" ref="moraleSheet" class="mobile-record-overlay mobile-morale-overlay mobile-safe-overlay" :data-viewing="!mobileMoraleInteractive"
          @keydown.tab.stop="handleDialogKeydown($event, moraleSheet, dismissMobileLayer)"
          data-tutorial-anchor="payment-panel" :data-tutorial-prompt-id="mobilePaymentPrompt?.promptId" role="dialog" aria-modal="true" aria-label="选择士气">
          <header><div><h2>{{ simpleMorale?.title || (mobileMoraleInteractive ? '选择士气' : '我方士气') }}</h2><small role="status">{{ mobilePaymentPrompt ? paymentProgress(mobilePaymentPrompt, selectedPaymentIds.length) : `活跃 ${activeMoraleCount(viewMe)} / ${viewMe.morale.length}${mobileTemporaryCount ? "　含临时 " + mobileTemporaryCount : ""}` }}</small></div><div class="mobile-morale-header-actions"><button type="button" @click="mobileMoralePickerOpen = false; mobileMoralePickerMinimized = true">最小化</button><button type="button" @click="mobileMoralePickerOpen = false; mobileMoralePickerMinimized = false">返回对局</button></div></header>
          <div v-if="simpleMorale" class="mobile-morale-prompt">
            <span v-if="simpleMorale.source">{{ simpleMorale.source }}</span>
          </div>
          <div v-else-if="mobilePaymentPrompt" class="mobile-morale-prompt inline-prompt-copy">
            <div class="inline-prompt-operation" :data-actor-state="inlinePromptActorState(mobilePaymentPrompt)"><small class="inline-prompt-actor-badge">{{ inlinePromptActor(mobilePaymentPrompt) }}</small><strong>{{ decisionTitle(mobilePaymentPrompt) }}</strong></div>
            <div class="inline-prompt-legal"><span v-if="promptSituationCopy(mobilePaymentPrompt)">{{ promptSituationCopy(mobilePaymentPrompt) }}</span><span v-if="inlinePromptInstruction(mobilePaymentPrompt)">{{ inlinePromptInstruction(mobilePaymentPrompt) }}</span><span>{{ inlinePromptRange(mobilePaymentPrompt) }}</span></div>
            <div v-if="selectedPaymentIds.length" class="inline-prompt-pending"><span>{{ selectedPaymentIds.map(id => inlinePromptSelectedLabel(mobilePaymentPrompt!, id)).filter(Boolean).join('、') }}</span></div>
            <div v-if="inlinePromptPayment(mobilePaymentPrompt)" class="inline-prompt-payment" :data-payment-status="mobilePaymentPrompt.presentation?.paymentStatus"><span>{{ inlinePromptPayment(mobilePaymentPrompt) }}</span></div>
            <div v-if="promptSubmissionCopy(mobilePaymentPrompt)" class="inline-prompt-result"><span>{{ promptSubmissionCopy(mobilePaymentPrompt) }}</span></div>
          </div>
          <p v-else class="mobile-morale-prompt">支付或返还时，将自动显示可选资源。</p>
          <div class="mobile-morale-picker" aria-label="可选择的士气与符文">
            <section v-if="viewMe.faction === 'otherworld'" class="mobile-rune-row" aria-label="彼界阵营符文">
              <div v-if="mobileRuneChoices.length" v-horizontal-scroll-arrows="'彼界符文'">
                <button v-for="choice in mobileRuneChoices" :key="choice.id" type="button" :class="['mobile-morale-choice', choice.state, `activity-${choice.activity}`, { selected: selectedPaymentIds.includes(choice.id), unavailable: !choice.selectable }]" :data-tutorial-payment-resource="choice.selectable ? choice.id : undefined" :aria-pressed="selectedPaymentIds.includes(choice.id)" :disabled="decisionLocked && mobileMoraleInteractive" :aria-disabled="!choice.selectable || (decisionLocked && mobileMoraleInteractive)" :aria-label="`${choice.label}${choice.disabledReason ? `：${choice.disabledReason}` : ''}`" :title="choice.disabledReason || choice.label" @click="chooseMobileMorale(choice)">
                  <img :src="choice.iconUrl" alt="" />
                </button>
              </div>
            </section>
            <section class="mobile-resource-row" aria-label="普通士气与特殊士气">
              <button v-for="choice in mobileMoraleChoices" :style="{ '--resource-tint': choice.tint }"
                :key="choice.id" type="button" :class="['mobile-morale-choice', choice.state, `activity-${choice.activity}`, { selected: selectedPaymentIds.includes(choice.id), unavailable: !choice.selectable }]" :data-tutorial-payment-resource="choice.selectable ? choice.id : undefined" :aria-pressed="selectedPaymentIds.includes(choice.id)" :disabled="decisionLocked && mobileMoraleInteractive" :aria-disabled="!choice.selectable || (decisionLocked && mobileMoraleInteractive)" :aria-label="`${choice.label}${choice.disabledReason ? `：${choice.disabledReason}` : ''}`" :title="choice.disabledReason || choice.label" @click="chooseMobileMorale(choice)">
                <span class="morale-token" :class="[choice.state, { spent: choice.activity === 'rested' }]">
                  <img v-if="choice.state !== 'morale'" :src="choice.iconUrl" alt="" />
                  <em v-if="choice.activity === 'rested' && choice.state !== 'morale'" class="slash"></em>
                </span>
                <b>{{ choice.label }}</b>
                <small>{{ choice.lock ? '重置受限' : choice.state === 'temporary' ? '休整时消失' : choice.activity === 'rested' ? '休整' : '活跃' }}</small>
              </button>
            </section>
            <p v-if="mobileMoraleReason" class="mobile-morale-reason" role="status">{{ mobileMoraleReason }}</p>
            <p v-if="!mobileMoraleChoices.length">{{ mobileMoraleInteractive ? '当前提示没有可选择的士气。' : '当前没有士气。' }}</p>
          </div>
          <footer v-if="mobilePaymentPrompt" class="mobile-morale-actions" data-ui-contract="equal-action-group">
            <button v-if="mobilePaymentPrompt.validChoices.includes('skip')" :disabled="decisionLocked" type="button" @click="confirmMobileMoralePayment(true)">{{ promptChoiceText(mobilePaymentPrompt, 'skip', '不发动') }}</button>
            <button v-if="mobilePaymentPrompt.validChoices.includes('cancel')" :disabled="decisionLocked" type="button" @click="cancelMobileMoralePayment">{{ promptChoiceText(mobilePaymentPrompt, 'cancel', '取消打出') }}</button>
            <button class="primary" data-tutorial-action="confirm-payment" type="button" :disabled="!canConfirmSelection(mobilePaymentPrompt, selectedPaymentIds)" @click="confirmMobileMoralePayment(false)">{{ mixedBoardPayment ? '确认费用' : mobilePaymentPrompt.kind === 'resource-return' || mobilePaymentPrompt.data?.choiceMode === 'resource-return' ? '确认返还' : mobilePaymentPrompt.kind === 'resource-payment' || mobilePaymentPrompt.data?.choiceMode === 'resource-payment' ? '确认支付' : '确认选择' }}</button>
          </footer>
        </section>
      </Teleport>
      <BattleDockPortal lane="context"><button v-if="mobileMoralePickerEnabled && mobileMoralePickerMinimized" class="mobile-morale-restore" type="button" :title="minimizedMoraleTask" @click="openMobileMoralePicker">{{ minimizedMoraleTask }}</button></BattleDockPortal>
      <Teleport :to="landscapeTeleportTarget()">
        <section v-show="!mobileInspectorOpen" v-if="mobileLandscapeViewport && !readOnly && inlinePromptInfoOpen && inlineInfoPrompt" class="mobile-record-overlay mobile-morale-overlay mobile-safe-overlay inline-prompt-info-overlay"
          @keydown.tab.stop="handleDialogKeydown($event, $event.currentTarget as HTMLElement, closeInlinePromptInfo)" role="dialog" aria-modal="false" aria-label="当前选择说明">
          <header><h2>{{ decisionTitle(inlineInfoPrompt) }}</h2><button ref="inlinePromptInfoClose" type="button"
            :data-tutorial-prompt-id="!mobileInspectorOpen ? handPrompt?.promptId : undefined" data-tutorial-action="return-prompt" @click="closeInlinePromptInfo">返回选择</button></header>
          <div class="inline-prompt-info-body">
            <p class="inline-info-operation" :data-actor-state="inlinePromptActorState(inlineInfoPrompt)"><strong>{{ inlinePromptActor(inlineInfoPrompt) }}</strong></p>
            <p class="inline-info-legal"><span v-if="promptSituationCopy(inlineInfoPrompt)">{{ promptSituationCopy(inlineInfoPrompt) }}</span><span v-if="inlinePromptInstruction(inlineInfoPrompt)">{{ inlinePromptInstruction(inlineInfoPrompt) }}</span><span>{{ inlinePromptRange(inlineInfoPrompt) }}</span></p>
            <p class="inline-info-pending"><span>{{ inlineInfoPrompt.promptId === boardSlotPrompt?.promptId ? battleActionDirectSubmitStatus() : inlinePromptCurrentSummary(inlineInfoPrompt) }}</span></p>
            <p v-if="inlinePromptPayment(inlineInfoPrompt)" class="inline-info-payment" :data-payment-status="inlineInfoPrompt.presentation?.paymentStatus"><span>{{ inlinePromptPayment(inlineInfoPrompt) }}</span></p>
            <div v-if="decisionSlots.length" class="decision-targets" role="group" aria-label="可选位置">
              <div v-for="item in decisionSlots" :key="item.label">
                <button type="button" :disabled="decisionLocked"
                  @click="resolveBoardSlotPrompt(boardSlotTargetPlayerIndex, item.row, item.slot)">{{ item.label }} · 点击即提交</button>
              </div>
            </div>
            <div v-else-if="decisionTargets.length" class="decision-targets" role="group" aria-label="可选目标">
              <div v-for="item in decisionTargets" :key="item.card.instanceId">
                <button type="button" :aria-pressed="item.selected" :disabled="decisionLocked || item.disabled" @click="selectBoardTarget(item.card)">
                  {{ item.fixed ? '已锁定' : item.selected ? '已选' : '选择' }} · {{ item.label }}
                </button>
                <button v-if="canShowCardFace(item.card)" type="button" :aria-label="'查看' + item.label" @click="focusCard = item.card; mobileInspectorOpen = true">查看</button>
              </div>
            </div>
            <p v-if="promptSubmissionCopy(inlineInfoPrompt)" class="inline-info-result"><span>{{ inlinePromptConsequenceLead(inlineInfoPrompt) }}：{{ promptSubmissionCopy(inlineInfoPrompt) }}</span></p>
            <p v-if="inlineInfoPrompt.validChoices.includes('skip')">{{ inlinePromptExitSummary(inlineInfoPrompt, 'skip') }}</p>
            <p v-if="inlineInfoPrompt.validChoices.includes('cancel')">{{ inlinePromptExitSummary(inlineInfoPrompt, 'cancel') }}</p>
          </div>
        </section>
      </Teleport>
      <GraveyardOverlay v-if="graveyardPlayer !== null" v-model:minimized="graveyardFolded" :players="[viewMe, viewEnemy]" :initial-player="graveyardPlayer"
        :actor-player-index="controlledPlayerIndex" :can-activate-osiris="canActivateOsiris" :inspection-only="hasBlockingPrompt"
        :mobile-layout="mobileLandscapeViewport"
        @close="graveyardPlayer = null" @focus="focusCard = $event" @inspect="inspectDialogCard" @ability="activateAbility" />
      <MasterOverlay v-if="masterPlayerIndex !== null" v-model:minimized="masterFolded" :player="game.players[masterPlayerIndex]" :mine="masterPlayerIndex === controlledPlayerIndex"
        :can-activate="!readOnly && masterPlayerIndex === controlledPlayerIndex && isMyMain" :busy="freeActionBusy" :mobile-layout="mobileLandscapeViewport" @close="masterPlayerIndex = null" @activate="activateMaster" @focus="focusMasterCard(masterPlayerIndex)" @inspect="inspectMasterCard(masterPlayerIndex)" />
      <BattleDockPortal lane="context"><div v-if="gmPlacement && !readOnly && !boardControlMinimized" class="board-target-controls gm-placement-controls">
        <strong>GM：请选择〈{{ gmPlacement.cardName }}〉的登场位置</strong><span>直接点击目标玩家的绿色高亮空位</span>
        <small v-if="mobileLandscapeViewport" class="mobile-target-hand-counts" :aria-label="`对方手牌 ${viewEnemy.handCount ?? viewEnemy.hand?.length ?? 0} 张；我方手牌 ${viewMe.handCount ?? viewMe.hand?.length ?? 0} 张`">对{{ viewEnemy.handCount ?? viewEnemy.hand?.length ?? 0 }}·我{{ viewMe.handCount ?? viewMe.hand?.length ?? 0 }}</small>
        <button v-if="mobileLandscapeViewport" class="board-control-minimize" type="button" @click="boardControlMinimized = true">最小化</button>
        <button @click="emit('gmPlacementResolved')">取消</button>
      </div></BattleDockPortal>
      <Teleport to="body" :disabled="!handDock">
      <BattleDockPortal lane="context"><div v-if="handTask && handPrompt && !boardControlMinimized" :key="handPrompt.promptId"
        :data-tutorial-prompt-id="handPrompt.promptId" :data-tutorial-selected-choice="handIds[0]"
        :inert="inlinePromptInfoOpen" class="board-target-controls inline-prompt-controls hand-decision"
        :class="{ 'target-docked': handDock }" :style="handDock">
        <span v-if="mobileLandscapeViewport" class="inline-prompt-brief" role="status">
          <b>{{ handInstruction }}</b>
          <em v-if="handPrompt.kind === 'discard-or-decline'">{{ handConsequence }}</em>
          <b>{{ handIds.length }} / {{ handPrompt.maxChoose }}</b>
        </span>
        <section v-else class="target-summary" aria-live="polite">
          <div class="target-source">
            <b>{{ handInstruction.startsWith(decisionTitle(handPrompt)) ? '选择手牌' : decisionTitle(handPrompt) }}</b>
            <small>{{ handIds.length }} / {{ handPrompt.maxChoose }}</small>
          </div>
          <strong>{{ handInstruction }}</strong>
          <span v-if="handConsequence">{{ handConsequence }}</span>
        </section>
        <button v-if="mobileLandscapeViewport" ref="inlinePromptInfoTrigger" type="button" @click="openInlinePromptInfo">任务说明</button>
        <button v-if="mobileLandscapeViewport" class="board-control-minimize" type="button" @click="boardControlMinimized = true">最小化</button>
        <button v-if="handAlternative" type="button" :disabled="decisionLocked" @click="submitHandChoice(true)">{{ handAlternative }}</button>
        <button type="button" class="primary" data-tutorial-action="confirm-prompt" :disabled="!canConfirmSelection(handPrompt, handIds)" @click="submitHandChoice()">{{ handTask.discard ? '确认弃置' : '确认选择' }}</button>
      </div></BattleDockPortal>
      </Teleport>
      <Teleport to="body" :disabled="!targetDock">
      <BattleDockPortal lane="context"><div v-if="boardTargetPrompt && !readOnly && !boardControlMinimized" :inert="inlinePromptInfoOpen || mobileMoralePickerOpen" class="board-target-controls inline-prompt-controls"
        :class="{ 'target-docked': targetDock, 'damage-decision': !!distribution, 'damage-floating': distribution && !targetDock && !mobileLandscapeViewport }" :style="targetDock">
        <section v-if="distribution" class="distribution-summary" role="status" aria-atomic="true">
          <div class="target-source">
            <b v-if="distributionSource && distributionSource !== '分配伤害'">{{ distributionSource }}</b>
            <small>分配伤害</small>
          </div>
          <strong>剩余 {{ distribution.remaining }}</strong>
          <progress :value="distribution.assigned" :max="distribution.total" aria-label="伤害分配进度"></progress>
          <div class="distribution-total">
            <small>{{ boardTargetIds.length ? '含本次' : '已分配' }}</small>
            <b>{{ distribution.assigned }} / {{ distribution.total }}</b>
          </div>
          <small v-if="inlinePromptPayment(boardTargetPrompt)">{{ inlinePromptPayment(boardTargetPrompt) }}</small>
        </section>
        <section v-else-if="targetDock" class="target-summary" aria-live="polite" :key="boardTargetPrompt.promptId">
          <div class="target-source">
            <b>{{ targetSource?.name || inlinePromptTitle(boardTargetPrompt) }}</b>
            <small>{{ boardTargetIds.length }} / {{ boardTargetPrompt.maxChoose }}</small>
          </div>
          <div class="target-reading" :key="lastTarget?.id">
            <strong v-if="!pickedTargets.length">{{ boardTargetPrompt.maxChoose === 1 ? '选择目标' : '选择目标军团' }}</strong>
            <article v-for="item in pickedTargets" :key="item.id" class="target-picked">
              <small>{{ item.label }}</small>
              <strong>{{ item.name }}</strong>
              <em v-if="item.troops != null">{{ troopsChange(item) }}</em>
            </article>
            <p v-if="targetSource && targetSource.name !== inlinePromptTitle(boardTargetPrompt) && !inlinePromptTitle(boardTargetPrompt).startsWith(targetSource.name + '：')">{{ inlinePromptTitle(boardTargetPrompt) }}</p>
            <p v-if="boardTargetPrompt.minChoose !== boardTargetPrompt.maxChoose">{{ inlinePromptRange(boardTargetPrompt) }}</p>
            <p v-if="inlinePromptPayment(boardTargetPrompt)" class="target-cost">{{ inlinePromptPayment(boardTargetPrompt) }}</p>
            <p v-for="line in targetNotes" :key="line">{{ line }}</p>
          </div>
        </section>
        <span v-if="mobileLandscapeViewport && !distribution" class="inline-prompt-brief" role="status" :title="inlinePromptBrief(boardTargetPrompt)">
          <b>{{ lastTarget ? lastTarget.name : targetSource ? '选择目标 · ' + targetSource.name : decisionTitle(boardTargetPrompt) }}</b>
          <em v-if="lastTarget && lastTarget.estimate != null">{{ troopsChange(lastTarget, true) }}</em>
          <em v-if="inlinePromptPayment(boardTargetPrompt)">{{ inlinePromptPayment(boardTargetPrompt) }}</em>
          <b>{{ inlinePromptBrief(boardTargetPrompt, true) }}</b>
        </span>
        <div v-if="!mobileLandscapeViewport && !targetDock && !distribution" class="inline-prompt-copy">
          <div class="inline-prompt-operation" :data-actor-state="inlinePromptActorState(boardTargetPrompt)"><small class="inline-prompt-actor-badge">{{ inlinePromptActor(boardTargetPrompt) }}</small><strong>{{ inlinePromptTitle(boardTargetPrompt) }}</strong></div>
          <div class="inline-prompt-legal"><span v-if="promptSituationCopy(boardTargetPrompt)">{{ promptSituationCopy(boardTargetPrompt) }}</span><span v-if="inlinePromptInstruction(boardTargetPrompt)">{{ inlinePromptInstruction(boardTargetPrompt) }}</span><span>{{ inlinePromptRange(boardTargetPrompt) }}</span></div>
          <div class="inline-prompt-pending"><span role="status">{{ boardTargetSelectionSummary }}</span></div>
          <div v-if="inlinePromptPayment(boardTargetPrompt)" class="inline-prompt-payment" :data-payment-status="boardTargetPrompt.presentation?.paymentStatus"><span>{{ inlinePromptPayment(boardTargetPrompt) }}</span></div>
          <div v-if="promptSubmissionCopy(boardTargetPrompt)" class="inline-prompt-result"><span>{{ promptSubmissionCopy(boardTargetPrompt) }}</span></div>
        </div>
        <small v-if="mobileLandscapeViewport" class="mobile-target-hand-counts" :aria-label="`对方手牌 ${viewEnemy.handCount ?? viewEnemy.hand?.length ?? 0} 张；我方手牌 ${viewMe.handCount ?? viewMe.hand?.length ?? 0} 张`">对{{ viewEnemy.handCount ?? viewEnemy.hand?.length ?? 0 }}·我{{ viewMe.handCount ?? viewMe.hand?.length ?? 0 }}</small>
        <button v-if="mobileLandscapeViewport" ref="inlinePromptInfoTrigger" type="button" @click="openInlinePromptInfo">任务说明</button>
        <button v-if="mobileLandscapeViewport || distribution" class="board-control-minimize" type="button" @click="boardControlMinimized = true">最小化</button>
        <button v-if="targetDock && !distribution && pickedTargets.length > lockedIds(boardTargetPrompt).length" class="reset-target" type="button"
          :disabled="decisionLocked" @click="resetTargets">重选</button>
        <button v-if="boardTargetPrompt.validChoices.includes('skip')" :disabled="decisionLocked" @click="resolveBoardTarget(true)">{{ promptChoiceText(boardTargetPrompt, 'skip', '不发动') }}</button>
        <button class="primary" :disabled="!canConfirmSelection(boardTargetPrompt, boardTargetIds)" @click="resolveBoardTarget(false)">{{ distribution ? '确认分配 ' + distribution.unit : boardTargetPrompt.data?.choiceMode === 'mixed-board-payment' ? '确认费用' : '确认目标' }}</button>
      </div></BattleDockPortal>
      <button v-if="distribution && boardControlMinimized && !mobileLandscapeViewport" class="distribution-restore" :class="{ floating: !targetDock }"
        type="button" :style="targetDock" @click="boardControlMinimized = false">{{ minimizedBoardTask }}</button>
      </Teleport>
      <BattleDockPortal lane="context"><div v-if="boardSlotPrompt && !readOnly && !boardControlMinimized" :inert="inlinePromptInfoOpen" class="board-target-controls board-slot-controls inline-prompt-controls">
        <span v-if="mobileLandscapeViewport" class="inline-prompt-brief" role="status" :title="inlinePromptBrief(boardSlotPrompt)">
          <b>{{ decisionTitle(boardSlotPrompt) }}</b>
          <em v-if="inlinePromptPayment(boardSlotPrompt)">{{ inlinePromptPayment(boardSlotPrompt) }}</em>
          <b>{{ inlinePromptBrief(boardSlotPrompt, true) }}</b>
        </span>
        <CardImage v-if="boardSlotPreview" :card-id="boardSlotPreview.cardId" :legacy-url="boardSlotPreview.imageUrl" :alt="boardSlotPreview.name" intent="board" eager
          @mouseenter="focusCard = boardSlotPreview" @click="focusCard = boardSlotPreview" />
        <div v-if="!mobileLandscapeViewport" class="inline-prompt-copy">
          <div class="inline-prompt-operation" :data-actor-state="inlinePromptActorState(boardSlotPrompt)"><small class="inline-prompt-actor-badge">{{ inlinePromptActor(boardSlotPrompt) }}</small><strong>{{ inlinePromptTitle(boardSlotPrompt) }}</strong></div>
          <div class="inline-prompt-legal"><span v-if="promptSituationCopy(boardSlotPrompt)">{{ promptSituationCopy(boardSlotPrompt) }}</span><span v-if="inlinePromptInstruction(boardSlotPrompt)">{{ inlinePromptInstruction(boardSlotPrompt) }}</span><span>{{ inlinePromptRange(boardSlotPrompt) }}；可选：{{ boardSlotChoices }}</span></div>
          <div class="inline-prompt-pending direct-submit"><span class="inline-prompt-action">{{ battleActionDirectSubmitStatus() }}</span></div>
          <div v-if="promptSubmissionCopy(boardSlotPrompt)" class="inline-prompt-result"><span>{{ promptSubmissionCopy(boardSlotPrompt) }}</span></div>
        </div>
        <small v-if="mobileLandscapeViewport" class="mobile-target-hand-counts" :aria-label="`对方手牌 ${viewEnemy.handCount ?? viewEnemy.hand?.length ?? 0} 张；我方手牌 ${viewMe.handCount ?? viewMe.hand?.length ?? 0} 张`">对{{ viewEnemy.handCount ?? viewEnemy.hand?.length ?? 0 }}·我{{ viewMe.handCount ?? viewMe.hand?.length ?? 0 }}</small>
        <button v-if="mobileLandscapeViewport" ref="inlinePromptInfoTrigger" type="button" @click="openInlinePromptInfo">任务说明</button>
        <button v-if="mobileLandscapeViewport" class="board-control-minimize" type="button" @click="boardControlMinimized = true">最小化</button>
        <button v-if="boardSlotPrompt.validChoices.includes('skip')" :disabled="decisionLocked"
          @click="continuePrompt(boardSlotPrompt, { cardInstanceIds: ['skip'] })">{{ promptChoiceText(boardSlotPrompt, 'skip', '取消') }}</button>
      </div></BattleDockPortal>
      <Teleport to="body" :disabled="!paymentDock">
      <BattleDockPortal lane="context"><div v-if="resourceSelectionPrompt && !readOnly && !boardControlMinimized && !moraleDecision" class="board-target-controls resource-payment-controls inline-prompt-controls" :key="resourceSelectionPrompt.promptId"
        :inert="mobileMoralePickerOpen || inlinePromptInfoOpen"
        :class="{ 'payment-docked': paymentDock }" :style="paymentDock"
        data-tutorial-anchor="payment-panel" :data-tutorial-prompt-id="resourceSelectionPrompt.promptId">
        <span v-if="mobileLandscapeViewport" class="inline-prompt-brief" role="status" :title="inlinePromptBrief(resourceSelectionPrompt)">
          <b>{{ simpleMorale?.title || decisionTitle(resourceSelectionPrompt) }}</b>
          <em v-if="!simpleMorale && inlinePromptPayment(resourceSelectionPrompt)">{{ inlinePromptPayment(resourceSelectionPrompt) }}</em>
          <b>{{ inlinePromptBrief(resourceSelectionPrompt, true) }}</b>
        </span>
        <div v-if="paymentDock && simpleMorale" class="inline-prompt-copy morale-decision">
          <span v-if="simpleMorale.source">{{ simpleMorale.source }}</span>
          <strong>{{ simpleMorale.title }}</strong>
        </div>
        <div v-else-if="paymentDock" class="inline-prompt-copy">
          <div class="inline-prompt-operation"><strong>{{ inlinePromptTitle(resourceSelectionPrompt) }}</strong></div>
          <span v-if="paymentDockSituation(resourceSelectionPrompt)">{{ paymentDockSituation(resourceSelectionPrompt) }}</span>
          <span v-if="paymentInstruction">{{ paymentInstruction }}</span>
          <div v-if="inlinePromptPayment(resourceSelectionPrompt)" class="inline-prompt-payment"
            :data-payment-status="resourceSelectionPrompt.presentation?.paymentStatus">{{ inlinePromptPayment(resourceSelectionPrompt) }}</div>
          <div v-if="promptSubmissionCopy(resourceSelectionPrompt)" class="inline-prompt-result">{{ promptSubmissionCopy(resourceSelectionPrompt) }}</div>
        </div>
        <span v-if="paymentDock" class="payment-progress" role="status" :title="inlinePromptSelectionSummary(resourceSelectionPrompt, paymentResourceIds)">
          {{ simpleMorale ? '已选 ' + paymentResourceIds.length + ' / ' + resourceSelectionPrompt.maxChoose : paymentProgress(resourceSelectionPrompt, paymentResourceIds.length) }}
          <template v-if="resourceSelectionPrompt.minChoose !== resourceSelectionPrompt.maxChoose"> · {{ inlinePromptRange(resourceSelectionPrompt) }}</template>
        </span>
        <div v-if="!mobileLandscapeViewport && !paymentDock" class="inline-prompt-copy">
          <div class="inline-prompt-operation" :data-actor-state="inlinePromptActorState(resourceSelectionPrompt)"><small class="inline-prompt-actor-badge">{{ inlinePromptActor(resourceSelectionPrompt) }}</small><strong>{{ inlinePromptTitle(resourceSelectionPrompt) }}</strong></div>
          <div class="inline-prompt-legal"><span v-if="promptSituationCopy(resourceSelectionPrompt)">{{ promptSituationCopy(resourceSelectionPrompt) }}</span><span v-if="inlinePromptInstruction(resourceSelectionPrompt)">{{ inlinePromptInstruction(resourceSelectionPrompt) }}</span><span>{{ inlinePromptRange(resourceSelectionPrompt) }}</span></div>
          <div class="inline-prompt-pending"><span role="status">{{ inlinePromptSelectionSummary(resourceSelectionPrompt, paymentResourceIds) }}</span></div>
          <div v-if="inlinePromptPayment(resourceSelectionPrompt)" class="inline-prompt-payment" :data-payment-status="resourceSelectionPrompt.presentation?.paymentStatus"><span>{{ inlinePromptPayment(resourceSelectionPrompt) }}</span></div>
          <div v-if="promptSubmissionCopy(resourceSelectionPrompt)" class="inline-prompt-result"><span>{{ promptSubmissionCopy(resourceSelectionPrompt) }}</span></div>
        </div>
        <button v-if="mobileLandscapeViewport" ref="inlinePromptInfoTrigger" type="button" @click="openInlinePromptInfo">任务说明</button>
        <button v-if="mobileLandscapeViewport" class="board-control-minimize" type="button" @click="boardControlMinimized = true">最小化</button>
        <button v-if="paymentDock" type="button" class="payment-fold" aria-label="最小化弹框" title="最小化" @click="boardControlMinimized = true">—</button>
        <button v-if="resourceSelectionPrompt.validChoices.includes('skip')" :disabled="decisionLocked" @click="confirmResourcePayment(true)">{{ promptChoiceText(resourceSelectionPrompt, 'skip', '不发动') }}</button>
        <button v-if="resourceSelectionPrompt.validChoices.includes('cancel')" :disabled="decisionLocked" @click="cancelResourcePayment">{{ promptChoiceText(resourceSelectionPrompt, 'cancel', resourceSelectionPrompt.data?.cancel ?? '取消打出') }}</button>
        <button class="primary" data-tutorial-action="confirm-payment" :disabled="!canConfirmSelection(resourceSelectionPrompt, paymentResourceIds)"
          @click="confirmResourcePayment(false)">{{ resourceSelectionPrompt.kind === 'resource-return' || resourceSelectionPrompt.data?.choiceMode === 'resource-return'
            ? '确认返还'
            : resourceSelectionPrompt.kind === 'resource-payment' || resourceSelectionPrompt.data?.choiceMode === 'resource-payment'
              ? '确认支付' : '确认选择' }}</button>
      </div></BattleDockPortal>
      <button v-if="paymentDock && boardControlMinimized && resourceSelectionPrompt" type="button"
        class="payment-dock-restore" :style="paymentDock" :title="minimizedBoardTask"
        @click="boardControlMinimized = false">展开 · {{ battleActionSelectionStatus(paymentResourceIds.length, resourceSelectionPrompt.maxChoose) }}</button>
      </Teleport>
      <BattleDockPortal lane="context"><button v-if="mobileLandscapeViewport && boardControlMinimized && (gmPlacement || boardTargetPrompt || boardSlotPrompt || resourceSelectionPrompt || handPrompt)" class="board-control-restore" type="button"
        :data-tutorial-prompt-id="inlineInfoPrompt?.promptId" :data-tutorial-action="resourceSelectionPrompt ? 'restore-payment' : 'restore-prompt'"
        :aria-label="gmPlacement ? '恢复 GM 登场位置选择' : minimizedBoardTask" :title="gmPlacement ? '恢复 GM 登场位置选择' : minimizedBoardTask" @click="boardControlMinimized = false">{{ gmPlacement ? '恢复 GM 选择' : minimizedBoardTask }}</button></BattleDockPortal>
      <PromptBoundary :game="promptGame">
      <PromptOverlay v-if="replayPromptOverlayMounted" :game="promptGame" :read-only="readOnly" :suppressed-prompt-id="activeBoardPromptId" :suppressed-prompt-ids="activeBoardPromptIds" :source-busy="!!decisionSourceCard && presentationVisualOwnerKeys.has(decisionSourceCard.instanceId)" :suppress-defense-wait="Boolean(combat)" :mulligan-selected-ids="mulliganIds" :busy="decisionLocked" :inspector-visible="modalInspectorVisible" :mobile-layout="mobileLandscapeViewport" :passive-wait-target="passiveWaitTarget"
        ref="promptOverlayRef" @inspect-response="focusCard = $event; mobileInspectorOpen = true" :dock-host="recordPanel" :dock-scale="scale"
        @focus-card="focusCard = $event" @auto-focus-card="promptAutoFocusCard = $event" @mulligan-toggle="toggle(mulliganIds, $event)" @mulligan-confirm="freeCommand('mulligan')" @mulligan-keep-all="keepAllMulligan" @minimized-change="promptMinimized = $event" @response-targets-change="responseTargetIds = $event" />
      </PromptBoundary>
    </div>
  </div>
  <SingleCardPicker v-if="customDisasterSlot !== null" title="更换自定天灾（第四槽湮灭固定）" :allowed-types="['destruction']" @select="replaceCustomDisaster" @close="customDisasterSlot = null"/>
</template>

<style scoped>
.variant-stage-bar{position:fixed!important;inset:52px 0 auto;height:60px;z-index:46!important}
.variant-stage-bar.with-gm-toggle{right:68px}
.variant-stage-bar.with-gm-panel{--variant-gm-inset:344px}
.board-viewport[data-variant]{top:112px!important}

.board-stage{aspect-ratio:16/9}
.board-viewport.gm-panel-docked{right:344px}
.stage-layout{display:grid;grid-template-columns:340px 8px 92px 8px minmax(0,1fr) 320px;align-items:stretch;gap:0}
.stage-layout>.board-rail{width:auto;min-width:0}
.board-viewport:not(.mobile-landscape-board) .left-rail{grid-column:1}.board-viewport:not(.mobile-landscape-board) .phase-column{grid-column:3}.board-viewport:not(.mobile-landscape-board) .board-center{grid-column:5}.board-viewport:not(.mobile-landscape-board) .right-rail{grid-column:6}
.left-rail{display:flex}.left-detail-layout{display:flex;min-height:0;flex:1}.left-card-column{display:flex;width:100%;min-width:0;min-height:0;flex-direction:column;gap:10px}.left-rail>.grand-panel,.left-card-column>.grand-panel,.left-card-column>.card-inspector-anchor{box-sizing:border-box;width:100%}.right-rail{display:grid;grid-template-rows:auto minmax(0,1fr) auto;align-items:stretch}
.current-disaster-panel{display:grid;flex:none;grid-template-columns:minmax(0,1fr);align-items:center;padding:10px!important}.current-disaster-card{width:100%;padding:0;overflow:hidden;border:1px solid rgba(240,239,229,.72);background:#080a0b}.current-disaster-card:disabled{cursor:default}.current-disaster-card img,.current-disaster-card :deep(.l12-card-image){display:block;width:100%;height:auto;aspect-ratio:8/5;object-fit:contain}.phase-column{display:flex;min-width:0;min-height:0;margin-block:166px;flex-direction:column;gap:8px;padding:8px 5px!important;overflow:hidden}.phase-disaster-value{display:flex;min-height:64px;align-items:center;justify-content:center;gap:6px;padding:5px 3px;border:1px solid transparent;background:none;color:#fff}.phase-disaster-value img{width:30px;height:32px;object-fit:contain;filter:invert(1)}.phase-disaster-value b{font-size:max(30px,var(--l12-board-copy,13px));line-height:1}.phase-column :deep(.l12-phase-track.vertical){flex:1;min-height:0}
.phase-column.grand-panel,.player-panel.grand-panel,.action-panel.grand-panel {
  border-color:transparent;box-shadow:none;
}
.phase-column.grand-panel { background:linear-gradient(180deg,transparent,#0a10135c 24%,#0a10135c 76%,transparent) }
.phase-disaster-value b { font-variant-numeric:tabular-nums;white-space:nowrap }
.phase-disaster-value img { flex-shrink:1;min-width:0 }
.board-center{--l12-hand-lane-height:160px;--l12-clock-track-width:196px;display:grid;min-height:0;grid-template-columns:minmax(0,1fr);grid-template-rows:var(--l12-hand-lane-height) minmax(0,1fr) var(--l12-hand-lane-height);align-items:stretch;gap:0}
.board-center>.l12-hand,.board-center>.felt-board{grid-column:1}.board-center>.board-status-lane{grid-column:1;width:var(--l12-clock-track-width);justify-self:end}
.board-center>.l12-hand{position:relative;z-index:40;box-sizing:border-box;width:calc(100% - 400px);height:var(--l12-hand-lane-height)!important;min-height:var(--l12-hand-lane-height);padding-right:0;align-self:stretch;justify-self:center;transform:translateX(64px)}
.board-center.timed-board>.l12-hand{width:calc(100% - 424px);transform:none}
.board-center>.opponent-hand{grid-row:1}.felt-board{grid-row:2}.board-center>.l12-hand:last-child{grid-row:3}
.board-viewport{top:52px}.player-summary :is(.player-summary-primary,.player-summary-meta,.connection-state){font-size:var(--l12-board-copy,13px)!important}
.right-rail{width:auto}.right-rail .record-log{display:flex;flex:1;flex-direction:column;min-height:150px}.right-rail .action-panel{max-height:300px;overflow:auto}
.right-rail .action-panel :deep(.action-actor-badge){font-size:var(--l12-board-copy,13px)}
.right-rail .action-panel :deep(.l12-actions>p){display:none}.board-rail .card-inspector{overflow:auto}.session-disaster-strip span{white-space:normal!important;overflow-wrap:anywhere}
.card-inspector.archive-detail{display:block;box-sizing:border-box;border-left:1px solid rgba(240,239,229,.2)}.card-inspector :deep(.card-detail-copy){min-width:0}.card-inspector :deep(.archive-tags){flex-wrap:wrap}.card-inspector :deep(.archive-effect p){white-space:pre-wrap;overflow-wrap:anywhere}.battle-card-status{margin-top:2px}.battle-card-status>ul{margin-top:7px}
.felt-board{
  --l12-board-seam-safe-height:44px;
  --l12-battlefield-half-height:350px;
  box-sizing:border-box;
  width:100%;
  min-height:calc(var(--l12-battlefield-half-height) * 2 + var(--l12-board-seam-safe-height) + 10px);
  display:grid;
  grid-template-rows:minmax(var(--l12-battlefield-half-height),1fr) var(--l12-board-seam-safe-height) minmax(var(--l12-battlefield-half-height),1fr);
  justify-self:center;
  align-items:stretch;
}
.passive-wait-slot{position:relative;box-sizing:border-box;flex:none;min-width:0;width:100%;margin-top:auto;container:passive-wait / inline-size;pointer-events:none}
.passive-wait-slot:not(:has(> .passive-waiting)){display:none!important}
.presentation-zone-anchor{position:absolute;z-index:-1;left:50%;top:50%;width:72px;height:101px;transform:translate(-50%,-50%);visibility:hidden;pointer-events:none}
.board-status-lane{position:relative;z-index:38;display:flex;box-sizing:border-box;height:auto;min-height:0;justify-content:flex-end;overflow:hidden;pointer-events:none}.board-player-clock{position:relative;right:auto;top:auto;bottom:auto;width:100%;max-width:var(--l12-clock-track-width);transform:none}.opponent-status-lane{grid-row:1;align-self:stretch;align-items:flex-end}.my-status-lane{grid-row:3;align-self:stretch;align-items:flex-start}.opponent-status-lane,.my-status-lane{order:0}
.player-panel{display:grid;box-sizing:border-box;height:auto!important;min-height:0;flex:none;gap:8px;overflow:hidden!important}.player-panel :deep(.battle-player-identity){padding:2px}.player-panel :deep(.battle-player-identity__facts>div){grid-template-columns:64px minmax(0,1fr)}.player-panel :deep(.battle-player-identity__name>strong){font-size:max(14px,calc(var(--l12-board-copy,13px) - 1px))}.player-panel :deep(.battle-player-identity dd){font-size:calc(var(--l12-board-copy,13px) - 1px)}.player-panel :deep(.battle-player-identity .ranked-identity-badge){max-width:100%}.player-panel :deep(.battle-player-identity .ranked-identity-badge>span){min-width:0;overflow-wrap:anywhere;white-space:normal}
.player-panel>hr{margin:9px 0!important;border:0;border-top:1px solid #84999c42}
.right-rail .record-log{position:relative;min-height:120px;overflow:hidden}
.record-log .defense-docked,.record-log .defense-dock-restore{
  position:absolute;inset:auto 0 0;z-index:20;width:100%;box-sizing:border-box;transform:none;
  border:1px solid #579899;background:#0b1214;color:#ecf7f7;pointer-events:auto
}
.record-log .defense-docked.combat-resolution-panel {
  position:relative;flex:none;padding:12px;max-height:100%;overflow:auto;
  background:linear-gradient(120deg,#15282e,#0a171b);border-top:2px solid #72d4d4;box-shadow:none
}
.record-log .defense-docked .defense-dock-fold {
  top:6px;right:6px;width:auto;height:32px;font-size:var(--l12-board-copy,13px);
  border:none;background:none;color:#aed3d4;padding:0 .35em
}
.record-log .defense-docked :deep(.l12-actions > .action-actor-badge) {
  display:block;padding-right:3.7em;max-width:100%;font-size:var(--l12-board-copy,13px);box-sizing:border-box;text-wrap:balance;overflow-wrap:anywhere;line-height:1.4;color:#81dcd8
}
.record-log .defense-docked :deep(.l12-actions .primary) {background:#78d6d5!important;border-color:#85ded9!important;color:#07181c!important}
.record-log .defense-docked :deep(.l12-actions .primary:disabled) {opacity:.46}
.record-log .defense-docked :deep(.l12-actions .danger) {background:#102024!important;border:1px solid #637577!important;color:#f4ede2!important}
.defense-docked .defense-dock-fold{position:absolute;top:5px;right:6px;z-index:1;width:36px;height:32px;padding:0}
.defense-docked :deep(.l12-actions){display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:7px}
.defense-docked :deep(.l12-actions>.action-actor-badge){grid-column:1/-1;min-height:20px;justify-self:start}
.defense-docked :deep(.defense-decision-explanation){grid-column:1/-1}
.defense-docked :deep(.l12-actions button),.record-log .defense-dock-restore{min-height:42px;padding:5px 6px}

.board-viewport:not(.mobile-landscape-board) .right-rail:has(> .battle-stack-bar){
  grid-template-rows:auto auto minmax(0,1fr) auto;
}
.right-rail .record-log>.event-list{min-height:0;overflow-y:auto}
.felt-board :deep(.battlefield-half){position:relative;box-sizing:border-box;width:100%;min-height:0;align-self:stretch;justify-self:center}
.felt-board :deep(.battlefield-half.opponent-half){grid-row:1}
.board-seam{z-index:12;grid-row:2;box-sizing:border-box;height:var(--l12-board-seam-safe-height);min-height:var(--l12-board-seam-safe-height);isolation:isolate;pointer-events:none}
.board-midline-anchor{position:absolute;left:0;right:0;top:50%;height:1px;background:linear-gradient(90deg,transparent,rgba(238,238,228,.35),transparent)}
.felt-board :deep(.battlefield-half.my-half){grid-row:3}
/* 2026-12-03 人类确认：六格保持相互贴合，但整组要在「主宰右缘 ↔ 牌库左缘」之间居中，
   原先的 justify-content:end 会把三列磁道推到最右端（实测左空 54px、右空 0px）。 */
.felt-board :deep(.formation){width:100%;height:350px;grid-template-columns:repeat(3,173px);grid-template-rows:repeat(2,173px);justify-content:center;gap:4px 8px}
.felt-board :deep(.formation-slot .card-tile),.felt-board :deep(.formation-slot .card-tile.tapped){width:114.4px;height:160.6px;flex-basis:114.4px}

.session-disaster-panel{flex:none;padding:9px 10px}.session-disaster-panel h3{margin:0 0 7px}.session-disaster-strip{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:5px}.session-disaster-strip button{min-width:0;padding:2px;border:1px solid #59625f;background:#070a0b;color:#d9ddd8;cursor:pointer}.session-disaster-strip button.hidden{border-color:#343b39;cursor:default}.session-disaster-strip button.inactive img,.session-disaster-strip button.inactive .l12-card-image{filter:grayscale(.85) brightness(.45)}.session-disaster-strip img,.session-disaster-strip .l12-card-image{display:block;width:100%;height:auto;aspect-ratio:8/5}.session-disaster-strip span{display:block;overflow:hidden;padding:2px 2px 1px;font-size:var(--l12-board-copy,13px);font-weight:900;text-overflow:ellipsis;white-space:nowrap}.session-disaster-strip button:not(.hidden):hover{border-color:#73d4c5;box-shadow:0 0 8px rgba(115,212,197,.3)}
.board-mode-hint:has(.attack-estimate){width:max-content;max-width:98%;padding-block:3px;pointer-events:none}
.board-mode-hint:has(.attack-estimate) button{pointer-events:auto}
.attack-estimate{display:grid;text-align:center;line-height:1.25;gap:2px}
.attack-estimate b{color:#97e4cc;font-variant-numeric:tabular-nums}
.attack-estimate .behind{color:#ffa8a0}
.attack-estimate>small{font-size:.86em;color:#dedbd2;font-weight:500}
.board-mode-hint.promotion-price{pointer-events:none;line-height:1.45;max-width:90%;width:max-content;overflow-wrap:anywhere;text-align:center}
.board-mode-hint{position:absolute;z-index:28;left:50%;top:50%;display:flex;align-items:center;gap:10px;padding:8px 9px 8px 16px;border:1px solid #e0b85a;background:rgba(8,10,11,.95);color:#fff3c2;box-shadow:0 7px 22px #000;transform:translate(-50%,-50%);font-size:var(--l12-board-copy,13px);font-weight:900;pointer-events:auto}.board-mode-hint button{min-width:58px;min-height:44px;padding:6px 12px;border:1px solid #747d7b;background:#171b1c;color:#f1eee4;font-size:var(--l12-board-copy,13px);font-weight:900}.board-mode-hint button:hover{border-color:#e0b85a;background:#292419}
.public-reveal-animation{position:fixed;z-index:2147483000;left:50%;top:50%;display:grid;min-width:190px;max-width:min(760px,80vw);justify-items:center;gap:10px;transform:translate(-50%,-50%);pointer-events:none}.public-reveal-animation--text-only{min-width:0}.public-reveal-cards{display:flex;max-width:100%;align-items:center;justify-content:center;gap:8px;overflow:visible}.public-reveal-cards .l12-card-image{width:118px;height:165px;filter:drop-shadow(0 10px 15px #000) drop-shadow(0 0 16px rgba(213,188,112,.38))}.public-reveal-cards .l12-card-image.horizontal{width:190px;height:auto;aspect-ratio:8/5}.public-reveal-animation strong{padding:7px 12px;border:1px solid #d5bc70;background:rgba(7,9,10,.9);box-shadow:0 7px 22px #000;color:#fff2c7;font-size:var(--l12-board-copy,13px);font-weight:900;letter-spacing:.04em;text-align:center;white-space:pre-wrap;overflow-wrap:anywhere}.public-reveal-enter-active,.public-reveal-leave-active{transition:opacity .24s ease,filter .24s ease}.public-reveal-enter-from,.public-reveal-leave-to{opacity:0;filter:blur(5px)}
.combat-presentation{position:absolute;z-index:20;left:50%;top:50%;width:760px;height:1px;transform:translate(-50%,-50%);pointer-events:none}.combat-versus{position:absolute;left:50%;top:0;display:flex;width:max-content;max-width:760px;align-items:center;gap:12px;padding:10px 18px;border:1px solid #8e7650;background:rgba(7,9,10,.95);box-shadow:0 8px 26px #000;transform:translate(-50%,-50%);font-weight:900}.combat-versus span{max-width:190px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.combat-versus span.mine{color:#74d0d3}.combat-versus span.opponent{color:#e6757c}.combat-versus>b{display:flex;align-items:baseline;gap:4px;padding:4px 7px;background:#342a25;color:#fff}.combat-versus b small{color:#c8bba3;font-size:var(--l12-board-copy,13px)}.combat-versus em{color:#e5bd60;font-size:max(18px,var(--l12-board-copy,13px));font-style:normal}.combat-resolution-panel{position:absolute;left:50%;top:34px;width:390px;padding:10px 12px;border:1px solid #8e7650;background:rgba(8,11,12,.96);box-shadow:0 12px 30px #000;transform:translateX(-50%);pointer-events:auto}.combat-resolution-panel :deep(.l12-actions){gap:6px}.combat-resolution-panel :deep(.l12-actions p){margin:0;font-size:var(--l12-board-copy,13px)}.combat-resolution-panel :deep(.l12-actions button){padding:7px 9px}
.record-log .event-list p{display:grid;grid-template-columns:auto minmax(0,1fr);align-items:start;gap:5px;margin:0 0 7px}.record-log .event-list p.event-turn-start{display:block;padding:4px 0;text-align:center}.record-log .event-message{min-width:0;white-space:normal;overflow-wrap:anywhere;word-break:break-word}.turn-divider{color:#e0b641;font-size:var(--l12-board-copy,13px);white-space:nowrap}.event-tag{flex:none;padding:2px 4px;border:1px solid #5c4a86;color:#cbaaff;font-size:var(--l12-board-copy,13px);line-height:1.25}.event-play .event-tag,.event-put .event-tag{border-color:#126f82;color:#5fd5e2}.event-attack .event-tag,.event-combat .event-tag{border-color:#8d2942;color:#ff6687}.event-response .event-tag,.event-defense .event-tag,.event-support .event-tag{border-color:#9a501b;color:#f0a45e}.event-disaster .event-tag,.event-disaster-active .event-tag,.event-disaster-value .event-tag{border-color:#9e722b;color:#efc15b}.event-damage .event-tag,.event-leave .event-tag{border-color:#813c40;color:#dd7c81}.event-move .event-tag{border-color:#26757c;color:#65cbd0}
.board-target-controls{position:fixed;z-index:2147483500;left:50%;top:76px;display:flex;align-items:center;gap:10px;max-width:760px;padding:10px 13px;border:1px solid #70d7df;background:#091011;box-shadow:0 14px 36px #000;transform:translateX(-50%)}.board-target-controls strong{max-width:430px;color:#fff;font-size:var(--l12-board-copy,13px)}.board-target-controls span{color:#8f9894;font-size:var(--l12-board-copy,13px)}.board-target-controls button{box-sizing:border-box;width:112px;min-width:112px;max-width:112px;height:44px;min-height:44px;max-height:44px;padding:6px 8px;border:1px solid #999;background:#1b2020;color:#fff;font-weight:900;line-height:1.2;text-align:center;white-space:normal;overflow:hidden;text-wrap:balance}.board-target-controls button.primary{border-color:#72e09a;background:#174d2d}.board-target-controls button:disabled{opacity:.38}
.board-target-controls.target-docked {
  display:flex;flex-wrap:wrap;align-items:stretch;gap:6px;top:auto;transform:none;
  padding:clamp(9px,1vw,16px);background:linear-gradient(135deg,#142d31,#090f11);
  border:1px solid #578487;border-top:2px solid #73d7da;box-shadow:0 10px 22px #0007;
  color:#f7efda;font-size:clamp(13px,.95vw,17px);overflow-y:auto;scrollbar-width:thin;
  animation:target-enter .18s ease-out;
}
[data-field-decision] :deep(.l12-hand .hand-card-wrap.selected) {--fan-angle:0deg!important}
[data-field-decision] :deep(.l12-hand .hand-card-wrap.selected .card-tile) {
  outline:2px solid #ffda82;outline-offset:1px;
}
.distribution-summary {
  grid-column:1/-1;display:grid;gap:9px;min-width:0;flex:1 0 100%;font-variant-numeric:tabular-nums
}
.distribution-summary .target-source {align-items:center;min-width:0;overflow-wrap:anywhere}
.distribution-summary .target-source small:only-child {color:#91e2df;font-weight:700;font-size:1em}
.distribution-summary strong {font-size:1.45em;line-height:1.3;color:#fff6e4}
.distribution-summary progress {
  appearance:none;width:100%;min-width:0;height:5px;border:none;border-radius:1px;
  background:#36494b;color:#79dad9;accent-color:#79dad9
}
.distribution-summary progress::-webkit-progress-bar {background:#36494b}
.distribution-summary progress::-webkit-progress-value {background:#79dad9}
.distribution-summary progress::-moz-progress-bar {background:#79dad9}
.distribution-total {display:flex;flex-wrap:wrap;gap:2px;align-items:center;justify-content:space-between}
.distribution-total b {color:#7cdddb;white-space:nowrap}
.distribution-restore {
  position:fixed;z-index:3101;min-height:42px;padding:6px;font-size:13px;
  background:#102427;border:1px solid #71cbca;color:#b3eeed
}
.distribution-restore.floating {left:50%;top:76px;transform:translateX(-50%)}
.target-docked.damage-decision .primary {
  background:linear-gradient(#86e1df,#64c7cc)!important;border-color:#78d5d7!important;color:#081618!important
}
.target-docked.damage-decision .board-control-minimize {
  order:-1;flex:0 0 auto;margin:-5px 0 -5px auto;min-height:34px;padding:2px 5px;
  background:none;color:#bcd6d5;border:none
}
.board-target-controls.damage-floating {
  flex-wrap:wrap;width:min(320px,90vw);box-sizing:border-box
}
.target-summary {display:flex;flex-direction:column;width:100%;min-height:0;gap:9px;flex:1 1 100%;overflow-wrap:anywhere}
.target-source {display:flex;gap:6px;justify-content:space-between;align-items:baseline;color:#80e0e4}
.target-source small {flex:none;color:#ddd9c9;font-size:.9em;font-variant-numeric:tabular-nums}
/* Let only the explanation scroll. Reserve the natural height of every
   action row, including the optional decline and reset buttons. */
.board-target-controls.target-docked:has(.target-reading) {
  display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); grid-template-rows:minmax(0,1fr);
  & .target-summary, & button.primary:nth-child(even) { grid-column:1/-1 }
  & .target-reading { min-height:0 }
}
.target-reading {display:grid;gap:6px;text-wrap:pretty;max-height:38vh;overflow-y:auto;scrollbar-width:thin;line-height:1.4}
.target-reading strong {display:block;font-size:1.28em;color:#fffaec;line-height:1.22}
.target-picked {display:grid;gap:4px;animation:target-enter .15s ease-out}
.target-picked small {color:#b3c9c8;font-size:.9em}
.target-picked em,.target-reading p.target-cost {font-style:normal;color:#ffdb89;font-weight:700}
.target-reading p {font-size:.94em;margin:0;color:#e0e6df}
.hand-decision .target-summary strong {font-size:1.28em;line-height:1.4}
.hand-decision .target-summary span {color:#f1cb86}
.target-docked button {flex:1 0 5em;min-width:0;width:auto;max-width:none;max-height:none;height:auto;min-height:38px;padding:6px 3px;font-size:.95em;border-color:#657f81;background:#0c1619}
.target-docked button.primary {flex-grow:2;background:linear-gradient(#86e1df,#64c7cc);border-color:#78d5d7;color:#081618}
.target-docked button.reset-target {flex-basis:3em}
.target-docked:has(.reset-target + button:not(.primary)) button.primary {flex-basis:100%}
.target-docked button:hover:enabled {filter:brightness(1.18);border-color:#a2f7f7}
@keyframes target-enter {from {opacity:0;translate:0 5px}}
:global(html[data-l12-animation="off"] :is(.target-docked,.target-picked)) {animation:none}
.inline-prompt-controls[inert]{visibility:hidden;pointer-events:none}
.inline-prompt-controls{box-sizing:border-box;width:min(860px,calc(100vw - 20px));max-width:calc(100vw - 20px)}
.inline-prompt-copy{display:flex;min-width:0;min-height:0;flex:1;flex-direction:column;gap:2px;max-height:116px;overflow:auto;overflow-wrap:anywhere;line-height:1.35}
.inline-prompt-copy strong{max-width:none;color:#fff}
.inline-prompt-copy span{color:#c7d3ce}
.inline-prompt-copy .inline-prompt-action{color:#72e09a;font-weight:900}
.inline-prompt-copy>div{display:flex;min-width:0;flex-wrap:wrap;gap:2px 8px;align-items:baseline}.inline-prompt-operation{padding-bottom:3px;border-bottom:1px solid rgba(238,238,228,.18)}.inline-prompt-actor-badge{padding:2px 5px;border:1px solid #5a6964;background:#101718;color:#c9d3ce;font-size:var(--l12-board-micro,9px);font-weight:900;white-space:nowrap}.inline-prompt-operation[data-actor-state="self"]>.inline-prompt-actor-badge{border-color:#4d9e72;color:#79e4a3}.inline-prompt-operation[data-actor-state="opponent"]>.inline-prompt-actor-badge{border-color:#8f454b;color:#ef9297}.inline-prompt-legal{flex-direction:column}.inline-prompt-pending{padding:2px 6px;border-left:3px solid #e2bd60;background:rgba(226,189,96,.08)}.inline-prompt-pending.direct-submit{border-left-color:#72e09a;background:rgba(82,213,138,.08)}.inline-prompt-payment[data-payment-status="paid"]>span{color:#f4d994}.inline-prompt-payment[data-payment-status="pending"]>span{color:#efb771}
.mobile-morale-prompt.inline-prompt-copy{flex:0 1 auto;max-height:112px;margin:7px 0 6px}
.inline-prompt-brief{min-width:0;color:#e7ece6!important;font-weight:900;overflow-wrap:anywhere}
.inline-prompt-info-overlay{z-index:2147483602}
.inline-prompt-info-body{min-height:0;overflow:auto;padding:8px 2px;color:#edf1ec;font-size:12px;line-height:1.45;overflow-wrap:anywhere}
.inline-prompt-info-body p{margin:0 0 7px}
.inline-prompt-info-body p{display:flex;flex-direction:column;gap:3px;padding:7px 8px;border-left:3px solid #3e5552;background:#0b1213}.inline-prompt-info-body .inline-info-operation{display:inline-flex;width:max-content;max-width:100%;padding:4px 8px;border:1px solid #67dca0;background:#0d1c15;color:#79e4a3}.inline-prompt-info-body .inline-info-operation[data-actor-state="opponent"]{border-color:#e06d75;color:#ef9297}.inline-prompt-info-body .inline-info-pending{border-left-color:#e2bd60}.inline-prompt-info-body .inline-info-payment[data-payment-status="paid"]{border-left-color:#f4d994;color:#f4d994}
.board-slot-controls .l12-card-image{width:52px;height:72px;background:#050708;cursor:pointer}.board-slot-controls span{color:#72e09a;font-weight:900}
.inspector-statuses{display:grid;gap:4px;margin:8px 0 0;padding:0;list-style:none}.inspector-statuses li{padding:4px 6px;border-left:2px solid #70d7df;background:rgba(112,215,223,.08);color:#d9ddd7;font-size:var(--l12-board-copy,13px);font-weight:800;line-height:1.45}
.inspector-card-tags{display:flex;box-sizing:border-box;width:max-content;max-width:100%;align-self:center;justify-content:center;flex-wrap:wrap;gap:5px;margin:0 auto 7px}.inspector-card-tags span{flex:0 0 auto;padding:2px 6px;border:1px solid #4f5e5b;background:#111819;color:#8fdad7;font-size:var(--l12-board-copy,13px);font-weight:900;white-space:nowrap}
.left-disaster-row{display:grid;width:100%;grid-template-columns:132px minmax(0,1fr);gap:8px;flex:none}.left-disaster-row>.grand-panel{box-sizing:border-box;width:100%;min-width:0;min-height:178px}.session-disaster-panel{display:grid;align-content:center;justify-items:center;padding:8px!important}.session-disaster-panel h3{width:100%;margin:0 0 8px}.session-disaster-strip{display:grid;width:max-content;grid-template-columns:repeat(2,51.2px);gap:8px}.session-disaster-strip button{width:51.2px;min-width:51.2px;height:51.2px;padding:0;overflow:hidden;border:2px solid #c8b978;border-radius:50%;background:#070a0b}.session-disaster-strip button.hidden,.session-disaster-strip button.unrevealed{border-color:#49504e;filter:grayscale(1) brightness(.58)}.session-disaster-strip button.revealed{border-color:#69716f;filter:grayscale(.85) brightness(.58)}.session-disaster-strip button.resolved{border-color:#76508f;box-shadow:0 0 8px rgba(133,75,174,.28);filter:grayscale(.35) brightness(.64) saturate(.82)}.session-disaster-strip button.active{border-color:#bc6cff;box-shadow:0 0 13px rgba(187,87,255,.72),inset 0 0 0 1px rgba(231,202,255,.42);filter:none}.session-disaster-strip img,.session-disaster-strip .l12-card-image{width:100%;height:100%;border-radius:50%;transform:scale(1.09)}.session-disaster-strip button:not(.hidden):hover{border-color:#d49aff;box-shadow:0 0 11px rgba(190,102,255,.52)}.left-disaster-row>.current-disaster-panel{display:grid;place-items:center;padding:10px!important}
.session-disaster-panel h3{text-align:center}
.card-inspector-anchor{display:flex;flex:1;min-height:0}.inspector-stack{display:flex;box-sizing:border-box;width:100%;min-width:0;min-height:0;flex:1;flex-direction:column;gap:0}.inspector-stack>.card-inspector{width:100%;min-height:0;flex:1}.inspector-stack>:deep(.battle-spectator-summary){width:100%;flex:none;margin-top:-1px;border-top:0}.selected-card-utility-slot{box-sizing:border-box;width:100%;height:60px;flex:none}.card-inspector :deep(.archive-detail-image){width:207px;max-width:100%}.card-inspector :deep(.archive-detail-image.horizontal){width:250px}.card-inspector-floating{position:fixed!important;box-sizing:border-box;overflow:auto!important;transform-origin:left top;pointer-events:none}
.card-inspector-auto-face-suppressed :deep(.archive-detail-image){display:none!important}
.inspector-style-scope{display:contents!important}
.public-reveal-animation,.public-reveal-cards{border:0!important;outline:0!important;background:transparent!important;box-shadow:none!important}.public-reveal-cards{perspective:900px}.public-reveal-cards .l12-card-image{border:0!important;outline:0!important;background:transparent!important;box-shadow:none!important;transform-style:preserve-3d;animation:l12-public-card-lift calc(720ms * var(--l12-animation-scale,1)) cubic-bezier(.18,.82,.2,1) both}.public-reveal-cards :deep(.l12-card-image__img),.public-reveal-cards :deep(.l12-card-image__resolving){background:transparent!important}@keyframes l12-public-card-lift{0%{transform:translate3d(0,18px,0) rotateX(7deg) scale(.94)}55%{transform:translate3d(0,-7px,18px) rotateX(-2deg) scale(1.035)}100%{transform:translate3d(0,0,0) rotateX(0) scale(1)}}:global(html[data-l12-animation="off"] .public-reveal-cards .l12-card-image){animation:none!important;transform:none!important}
.public-reveal-cards .public-reveal-card-pending{visibility:hidden!important;animation:none!important}.public-reveal-cards .public-reveal-card-ready{visibility:visible}
.session-disaster-strip button.replaceable{cursor:pointer}.session-disaster-strip button.replaceable:hover{border-color:#e6bd4a;box-shadow:0 0 12px #d49c3d80}
.dice-reveal-animation{position:fixed;z-index:2147483001;left:50%;top:45%;display:grid;justify-items:center;gap:10px;transform:translate(-50%,-50%);pointer-events:none}.dice-reveal-values{display:flex;gap:18px}
.dice-reveal-animation strong.dice-pair-caption{width:max-content;max-width:min(720px,90vw)}
.dice-reveal-die{display:grid;justify-items:center;gap:14px}
.dice-reveal-die small{color:#fff2c7;background:#131617;padding:3px 10px;border-radius:6px;font-size:var(--l12-board-copy,13px);font-weight:900}
.dice-reveal-values b{display:grid;width:76px;height:76px;place-items:center;border:3px solid #e3c36d;border-radius:15px;background:#f1eee2;box-shadow:0 12px 30px #000,0 0 22px rgba(227,195,109,.35);color:#111;font-size:max(44px,var(--l12-board-copy,13px));line-height:1;animation:l12-dice-roll .18s infinite alternate}.dice-reveal-animation.settled .dice-reveal-values b{animation:l12-dice-land .32s ease-out}.dice-reveal-animation strong{max-width:min(720px,82vw);padding:7px 12px;border:1px solid #d5bc70;background:rgba(7,9,10,.92);box-shadow:0 7px 22px #000;color:#fff2c7;font-size:var(--l12-board-copy,13px);font-weight:900;text-align:center}.dice-reveal-enter-active,.dice-reveal-leave-active{transition:opacity .2s ease,filter .2s ease}.dice-reveal-enter-from,.dice-reveal-leave-to{opacity:0;filter:blur(5px)}@keyframes l12-dice-roll{from{transform:rotate(-10deg) scale(.94)}to{transform:rotate(10deg) scale(1.06)}}@keyframes l12-dice-land{0%{transform:scale(1.35) rotate(20deg)}100%{transform:scale(1) rotate(0)}}
/* Single declaration point for these battle layers.  Earlier base rules used to
   repeat the same selectors with different magnitudes, so the declared value was
   not the effective one. */
.public-reveal-animation{z-index:903}.dice-reveal-animation{z-index:904}.board-target-controls{z-index:3000}
.board-target-controls.payment-docked,.payment-dock-restore {
  position:fixed;z-index:3101;box-sizing:border-box;top:auto;transform:none;
  display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);align-items:stretch;gap:5px;padding:6px;
  background:#091011;border:1px solid #70d7df;color:#fff;font-size:13px;
}
.board-target-controls.payment-docked {
  grid-template-rows:minmax(0,auto) auto;padding:10px;gap:8px;
  background:linear-gradient(135deg,#132b30,#090e10);border:1px solid #53868a;border-top:2px solid #70d7df;
}
.payment-docked .morale-decision {animation:morale-in .15s ease-out}
@keyframes morale-in {from {opacity:0;translate:0 4px}}
:global(html[data-l12-animation="off"] .payment-docked .morale-decision) {animation:none}
.payment-docked .morale-decision {display:grid;gap:6px;color:#80dfe4}
.payment-docked .morale-decision strong {font-size:1.28em;color:#fff7e7}
.payment-docked .payment-progress {color:#f4d686;font-variant-numeric:tabular-nums}
.payment-docked .inline-prompt-copy {grid-column:1/-1;min-height:0;max-height:145px;overflow:auto}
.payment-docked .payment-progress {grid-column:1/-1;grid-row:2;align-self:center;padding-right:38px;overflow-wrap:anywhere}
.payment-docked button.primary:last-child:nth-of-type(2) {grid-column:1/-1}
.board-target-controls.payment-docked button {
  min-width:0;max-width:none;width:auto;height:auto;min-height:34px;
  max-height:none;padding:4px;overflow-wrap:anywhere;
}
.board-target-controls.payment-docked .payment-fold {grid-column:2;grid-row:2;min-width:34px;justify-self:end}
.payment-dock-restore {display:flex;min-height:36px;align-items:center;justify-content:center}
@media (pointer:coarse) {
  .board-target-controls.payment-docked button,.payment-dock-restore {min-height:44px}
  .board-target-controls.payment-docked .payment-fold {min-width:44px}
  .payment-docked .payment-progress {padding-right:48px}
}
.card-inspector-floating{z-index:3100!important}
/* Only the detail scrollport accepts input, leaving
   transparent space and other overlays clear for the underlying controls. */
.card-inspector-floating > .card-inspector {
  pointer-events:auto;
  overscroll-behavior:contain;
  touch-action:pan-y;
}
@media (max-width:900px) and (max-height:400px) and (orientation:landscape){.public-reveal-animation{top:calc((100dvh - 64px)/2);width:min(560px,calc(100vw - 180px));min-width:0;max-width:none;grid-template-columns:80px minmax(0,1fr);align-items:center;justify-items:stretch;gap:8px}.public-reveal-cards .l12-card-image{width:80px;height:112px}.public-reveal-cards .l12-card-image.horizontal{width:80px;height:auto}.public-reveal-animation strong{max-height:calc(100dvh - 88px);overflow-y:auto}}
@media (max-width:900px) and (max-height:400px) and (orientation:landscape){.public-reveal-animation--text-only{width:min(420px,calc(100vw - 180px));grid-template-columns:minmax(0,1fr)}}
@media (max-width:430px) and (orientation:portrait){:global(html[data-l12-rotated=true] .public-reveal-animation){top:calc((100dvw - 64px)/2);width:min(560px,calc(100dvh - 180px));min-width:0;max-width:none;grid-template-columns:80px minmax(0,1fr);align-items:center;justify-items:stretch;gap:8px}:global(html[data-l12-rotated=true] .public-reveal-cards .l12-card-image){width:80px;height:112px}:global(html[data-l12-rotated=true] .public-reveal-cards .l12-card-image.horizontal){width:80px;height:auto}:global(html[data-l12-rotated=true] .public-reveal-animation strong){max-height:calc(100dvw - 88px);overflow-y:auto}}
@media (max-width:430px) and (orientation:portrait){:global(html[data-l12-rotated=true] .public-reveal-animation--text-only){width:min(420px,calc(100dvh - 180px));grid-template-columns:minmax(0,1fr)}}
/* The mobile overlay lives in the rotated viewport. Keep the entire caption between both control rails. */
:global(html[data-l12-mobile=true] .public-reveal-animation){
  --reveal-start:var(--l12-mobile-left-rail-w,78px);
  --reveal-end:var(--l12-mobile-dock-width,112px);
  left:calc((var(--l12-viewport-width,100vw) + var(--reveal-start) - var(--reveal-end)) / 2);
  max-width:calc(var(--l12-viewport-width,100vw) - var(--reveal-start) - var(--reveal-end) - 16px);
}
.public-reveal-cards{min-width:0}
.public-reveal-cards .l12-card-image{min-width:0;height:auto;aspect-ratio:5/7}
:global(html[data-l12-mobile=true] .public-reveal-animation:has(.public-reveal-cards > :nth-child(2))){
  grid-template-columns:minmax(0,1fr);
  justify-items:center;
  gap:6px;
}
:global(html[data-l12-mobile=true] .public-reveal-cards:has(> :nth-child(2))){
  width:100%;
  gap:5px;
}
:global(html[data-l12-mobile=true] .public-reveal-cards:has(> :nth-child(2)) .l12-card-image){
  flex:0 1 64px;
  height:auto;
  aspect-ratio:5/7;
}
:global(html[data-l12-mobile=true] .public-reveal-cards:has(> :nth-child(2)) .l12-card-image.horizontal){
  flex-basis:94px;
  aspect-ratio:8/5;
}
.battle-title{display:flex;flex-wrap:wrap;gap:5px;margin-top:6px}.battle-title b,.battle-title i{padding:3px 6px;border:1px solid #82663a;border-radius:3px;background:#261b0c;color:#f2d27a;font-size:var(--l12-board-copy,13px);font-style:normal;font-weight:900}.battle-title i{border-color:#75509a;background:#1b1028;color:#dfbdff}
/* A dropped socket must read as "nothing will happen", not as a live board. The
   veil is a sibling overlay on purpose: a filter or opacity on .stage-layout
   would create a containing block for the fixed-position presentation ghosts and
   move their pixels. Interaction is withdrawn from the layout only, so the
   authority lease bookkeeping and the pending-action retry contract are untouched. */
.board-unavailable .stage-layout{pointer-events:none}
.board-unavailable-veil{position:fixed;inset:0;z-index:calc(var(--l12-battle-victory-layer,5050) - 1);pointer-events:auto;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:6px;cursor:not-allowed;background:rgba(8,7,13,.58);backdrop-filter:grayscale(1) saturate(.35);-webkit-backdrop-filter:grayscale(1) saturate(.35)}
.board-unavailable-veil p{margin:0;color:#f0e6d2;font-size:var(--l12-board-copy,15px);font-weight:900}
.board-unavailable-veil small{color:rgba(240,230,210,.72);font-size:var(--l12-board-meta,12px)}


/* One screen pixel expressed in stage coordinates. Keep card art and grid sizing independent. */
.board-viewport:not(.mobile-landscape-board) .board-stage {
  --read-unit:var(--l12-board-unit,1px);
  --log-size:calc(12 * var(--read-unit));
}
.board-viewport:not(.mobile-landscape-board) .felt-board :deep(.formation-slot .card-tile) {
  --l12-card-stat-font:calc(9 * var(--read-unit));
  --l12-card-stat-line:max(16cqw,calc(11 * var(--read-unit)));
  --l12-card-status-top:48px;
  --l12-card-attached-bottom:max(27px,calc(16 * var(--read-unit)));
}
.board-viewport:not(.mobile-landscape-board) .felt-board :deep(.formation-slot .card-power) {
  font-size:min(21cqw,calc(10 * var(--read-unit))) !important;
  white-space:nowrap;
}
.board-viewport:not(.mobile-landscape-board) .card-inspector :deep(h2) {
  font-size:calc(14 * var(--read-unit));line-height:1.25;white-space:normal;overflow-wrap:anywhere;
}
.board-viewport:not(.mobile-landscape-board) .card-inspector :deep(.card-detail-copy dt) { font-size:calc(10 * var(--read-unit)) }
.board-viewport:not(.mobile-landscape-board) .card-inspector :deep(.archive-effect p) {
  --l12-effect-copy:calc(12 * var(--read-unit));
  font-size:calc(var(--l12-effect-copy) * var(--l12-font-scale,1)) !important;
}
@media (max-height:800px) {
  .board-viewport:not(.mobile-landscape-board) .board-stage { --log-size:calc(11 * var(--read-unit)) }
}
.board-viewport:not(.mobile-landscape-board) .right-rail .record-log {
  --l12-board-copy:var(--log-size);
}
.board-viewport:not(.mobile-landscape-board) .player-panel :deep(.battle-player-identity dt) {
  font-size:calc(9 * var(--read-unit));line-height:1.25;
}
.board-viewport:not(.mobile-landscape-board) .right-rail .action-panel :deep([data-tutorial-action="end-turn"]) {
  font-size:calc(13 * var(--read-unit));
  height:max(48px,calc(34.1 * var(--read-unit)));max-height:none;
}
.board-viewport:not(.mobile-landscape-board) .felt-board :deep(.resource-faction-action) {
  min-height:max(38px,calc(24.1 * var(--read-unit)));
}

/* Keep the inspection surface and its scroll owner, remove static nested outlines. */
.card-inspector.archive-detail,.right-rail .record-log { border-color:transparent;box-shadow:none }
.card-inspector.archive-detail:has(.empty-inspector) {
  background:linear-gradient(180deg,#101d2385,transparent 45%);
}
.card-inspector.archive-detail .empty-inspector { color:#a4b7bc;line-height:1.65 }
.right-rail .record-log { background:linear-gradient(180deg,#0d171cdc,#080e12bd) }
.right-rail .record-log > h3 { border:0; color:#c7d8db; letter-spacing:.08em }
.board-unavailable-veil .recovery-message {
  --recovery-accent:#f1d195;
  width:100%;padding:clamp(18px,5vmin,48px) 0;text-align:center;
  background:linear-gradient(90deg,transparent,#0b1519fa 24% 76%,transparent)
}
.board-unavailable-veil .recovery-message.syncing{--recovery-accent:#8ee4dc}
.board-unavailable-veil .recovery-message p{
  display:flex;align-items:center;justify-content:center;gap:.55em;line-height:1.4;
  font-size:clamp(23px,4.3vmin,42px);color:#f7f6ef
}
.board-unavailable-veil .recovery-message small{
  display:block;margin-top:.6em;font-size:clamp(13px,2vmin,20px);color:#d0dcdd
}
.recovery-spinner {
  display:grid;place-items:center;position:relative;width:1.16em;height:1.16em;
  border:2px solid #73d6cd44;border-inline-color:var(--recovery-accent);border-radius:50%
}
.recovery-spinner::before{
  content:'';position:absolute;inset:15%;border:1px solid #7bccbf69;border-top-color:#f2d295;border-radius:50%
}
.recovery-spinner::after{
  content:'';width:.26em;height:.26em;transform:rotate(45deg);background:#8ee4dc;box-shadow:0 0 10px #84dace
}
@keyframes battle-recovery-spin{to{transform:rotate(360deg)}}
@media (prefers-reduced-motion:no-preference){
  html:not([data-l12-animation="off"]) .recovery-spinner{animation:battle-recovery-spin calc(2s * var(--l12-animation-scale,1)) linear infinite}
  html:not([data-l12-animation="off"]) .recovery-spinner::before{animation:battle-recovery-spin calc(1.4s * var(--l12-animation-scale,1)) linear reverse infinite}
}
.card-inspector :deep(.archive-tags span) { border:0;background:none;padding-inline:0;margin-right:6px;color:#9dc6c7 }
.card-inspector :deep(.card-detail-copy dl) { border-inline:0 }
.card-inspector :deep(.card-detail-copy :is(dt,dd)) { border-inline:0;text-align:left;background:none }
.card-inspector :deep(.card-detail-copy dt) { color:#9ab3bb }
</style>
<style scoped src="./GameBoard.mobile.css"></style>
<style src="./GameBoard.portrait.css"></style>
<style src="./GameBoard.short.css"></style>
<style src="./GameBoard.hand.css"></style>
<style src="./GameBoard.detail.css"></style>

<style src="./battleTable.css"></style>
<style src="./tableArt.css"></style>
<style src="./tableCompact.css"></style>
<style src="./battleSurfaces.css"></style>
