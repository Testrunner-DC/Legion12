<script setup lang="ts">
import BattleResumeActions from './BattleResumeActions.vue'
import { warmGameAssets } from '@/l12/gameEntryAssets'
import { handleDialogKeydown } from '../dialogFocus'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, unref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { cancelMatchmaking, connect, createRoom, joinMatchmaking, joinRoom, l12State, leaveRoom, moveVariantSeat, selectCustomDeck, setReady, spectateRoom, updateRoomOptions, type RoomOptions } from '@/l12/net'
import { deckCountSummary, ensureOfficialPrebuiltDecks, L12_DECK_SELECTION_SCOPES, loadDeckCatalog, loadPrivateDeckBody,
  loadSavedDecksState, initializeDeckCache, loadSavedDecks, hasSavedDeckSelection, deckErrorBelongsToCurrentAccount, loadSelectedDeckName, saveSelectedDeckName,
  validateDeck, type DeckCard, type L12DeckSelectionScope, type PrivateDeckSummary, type SavedL12Deck } from '@/l12/decks'
import DeckCover from '@/l12/DeckCover.vue'
import SavedDeckSelector from '@/l12/SavedDeckSelector.vue'
import RulesCardSummary from './RulesCardSummary.vue'
import './pickerSurfaces.css'
import './pickerSurfaces.mobile.css'
import { getEffectiveOperationsPolicy, normalizeRankedConfig, platformState, rankedApi, type EffectiveOperationsPolicy, type RankedBroadcast, type RankedOverview } from '@/l12/platform'
import RankedBroadcastTicker from './RankedBroadcastTicker.vue'
import { preferred, ui } from '../i18n/language'
import { broadcastText, rankedText } from '../i18n/ranked'
import { rankedBroadcastPlayback } from './rankedBroadcastPlayback'
import PublicWatchPanel from './PublicWatchPanel.vue'
import TutorialPage from './TutorialPage.vue'
import { maintenanceCountdown } from './maintenanceCountdown'
import { isFriendlyDisasterMode, loadFriendlyDisasterMode, saveFriendlyDisasterMode } from '@/l12/friendlyRoomPreferences'
import { useDirectorAccess } from '@/l12/directorAccess'
import { variantsOpen } from '@/l12/variantAccess'
import type { MatchVariant } from '@/l12/types'
import VariantRoster from '@/l12/VariantRoster.vue'
import VariantModePicker from '@/l12/VariantModePicker.vue'
import { bannerImageUrl } from '../bannerImages'
import rankedArt from '@/assets/l12/ranked'
import matchModeWidePng from '@/assets/l12/battle/Match_1_w.png'
import matchModeMobilePng from '@/assets/l12/battle/Match_1_m.png'
import roomModeWidePng from '@/assets/l12/battle/Match_2_w.png'
import roomModeMobilePng from '@/assets/l12/battle/Match_2_m.png'
import watchModeWidePng from '@/assets/l12/battle/Match_4_w.png'
import watchModeMobilePng from '@/assets/l12/battle/Match_4_m.png'
import tutorialModeWidePng from '@/assets/l12/battle/Match_3_w.png'
import tutorialModeMobilePng from '@/assets/l12/battle/Match_3_m.png'

function modeArtwork(slot: number, wide: string, mobile: string) {
  const fallback = ref(false)
  return {
    wide: computed(() => !fallback.value && bannerImageUrl(`Match_${slot}_w`) || wide),
    mobile: computed(() => !fallback.value && bannerImageUrl(`Match_${slot}_m`) || mobile),
    restore: () => { fallback.value = true },
  }
}

const { wide: matchModeWide, mobile: matchModeMobile, restore: restoreMatchArt } =
  modeArtwork(1, matchModeWidePng, matchModeMobilePng)
const { wide: roomModeWide, mobile: roomModeMobile, restore: restoreRoomArt } =
  modeArtwork(2, roomModeWidePng, roomModeMobilePng)
const { wide: watchModeWide, mobile: watchModeMobile, restore: restoreWatchArt } =
  modeArtwork(4, watchModeWidePng, watchModeMobilePng)
const { wide: tutorialModeWide, mobile: tutorialModeMobile, restore: restoreTutorialArt } =
  modeArtwork(3, tutorialModeWidePng, tutorialModeMobilePng)

const props = withDefaults(defineProps<{ matchmakingOnly?: boolean; overlayTarget?: HTMLElement; initialTab?: 'match' | 'friendly' | 'tutorial' }>(), { matchmakingOnly: false, initialTab: 'match' })
const router = useRouter()
const tab = ref<'match' | 'friendly' | 'watch' | 'tutorial'>('match')
watch(() => props.initialTab, next => { tab.value = next }, { immediate: true })
function exitTutorial() {
  tab.value = 'match'
  if (router.currentRoute.value.name !== 'battle') void router.replace('/battle')
}
const roomCode = ref('')
const friendView = ref<'create' | 'join'>('create')
const roomOptions = ref<RoomOptions>({ matchModeId: 'friendly', spectating: 'public', handVisibility: 'request', disasterMode: 'all', useCardRestrictions: false })
const operationsPolicy = ref<EffectiveOperationsPolicy | null>(null)
const policyError = ref('')
const policyNow = ref(Date.now())
const maintenanceView = computed(() => operationsPolicy.value
  ? maintenanceCountdown(operationsPolicy.value.maintenance, policyNow.value)
  : null)
const maintenanceActive = computed(() => operationsPolicy.value?.maintenance.entryBlocked === true)

type ModeDeckSelection = {
  id: string
  revision: number
  name: string
  body: SavedL12Deck
  summary?: PrivateDeckSummary
}
type DeckSelectionCandidate = PrivateDeckSummary | SavedL12Deck

function emptySelections(): Record<L12DeckSelectionScope, ModeDeckSelection | null> {
  return { ranked: null, casual: null, friendly: null, 'sandbox-player': null, 'sandbox-opponent': null }
}
function emptySelectionMessages(): Record<L12DeckSelectionScope, string> {
  return { ranked: '', casual: '', friendly: '', 'sandbox-player': '', 'sandbox-opponent': '' }
}
function visibleDecks(): Record<string, SavedL12Deck> {
  const snapshot = loadSavedDecksState()
  if (snapshot.status === 'unavailable') { l12State.notice = snapshot.error.message; return {} }
  return snapshot.decks
}
// 首帧不读本机牌库：它通常还在打开，读了只会报「尚未就绪」；onMounted 读完之后再填。
const cachedDecks = ref<Record<string, SavedL12Deck>>({})
const catalog = ref<DeckCard[]>([])
const catalogFailed = ref(false)
let catalogLoading = false

// A public catalog belongs to this page, not to the account that opened it.
async function refreshPickerCatalog() {
  if (catalogLoading || catalog.value.length) return
  catalogLoading = true
  catalogFailed.value = false
  try {
    const cards = await loadDeckCatalog()
    if (!componentAlive) return
    catalog.value = cards
    catalogFailed.value = cards.length === 0
  } catch {
    if (componentAlive) catalogFailed.value = true
  } finally {
    catalogLoading = false
  }
}
const byId = computed(() => new Map(catalog.value.map(card => [card.id, card])))
const seasonTimeFormatter = computed(() => new Intl.DateTimeFormat(preferred.value === 'zh' ? 'zh-CN' : preferred.value, {
  timeZone: 'Asia/Shanghai', year: 'numeric', month: '2-digit', day: '2-digit',
  hour: '2-digit', minute: '2-digit', hour12: false,
}))
function formatSeasonBoundary(value?: string) {
  if (!value) return ''
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '' : seasonTimeFormatter.value.format(date)
}
function formatSeasonPeriod() {
  const startsAt = formatSeasonBoundary(operationsPolicy.value?.season.startsAt)
  const endsAt = formatSeasonBoundary(operationsPolicy.value?.season.endsAt)
  if (preferred.value !== 'zh') {
    const ja = preferred.value === 'ja'
    if (startsAt && endsAt) return startsAt + ' – ' + endsAt + ' (UTC+8)'
    if (startsAt) return (ja ? startsAt + 'から、終了日時未定' : 'From ' + startsAt + ', no end date') + ' (UTC+8)'
    if (endsAt) return (ja ? endsAt + 'まで' : 'Until ' + endsAt) + ' (UTC+8)'
    return ui('未设置固定起止时间')
  }
  if (startsAt && endsAt) return `${startsAt} 至 ${endsAt}（UTC+8）`
  if (startsAt) return `${startsAt} 起，未设置结束时间（UTC+8）`
  if (endsAt) return `截至 ${endsAt}（UTC+8）`
  return '未设置固定起止时间'
}
const ranked = ref<RankedOverview | null>(null)

const currentFaction = computed(() => {
  const view = ranked.value
  if (!view?.profile.faction) return
  const key = view.profile.faction
  return view.config.factions.find(f => f.id === key || f.name === key)
})
const rankEmblem = computed(() => {
  const faction = currentFaction.value
  const profile = ranked.value?.profile
  if (!faction || !profile?.placed) return
  // The server sends a zero-based tier even during placement. Only display earned ranks.
  const index = profile.tierIndex
  if (Number.isInteger(index) && index >= 0 && index < 5) {
    return rankedArt[`./${faction.id}-${index + 1}.svg`]
  }
})

function normalizeRankedOverview(view: RankedOverview): RankedOverview {
  return { ...view, config: normalizeRankedConfig(view.config) }
}
function formatRankedDuration(seconds: number) {
  if (preferred.value !== 'zh') {
    const minutes = Math.floor(seconds / 60)
    const rest = seconds % 60
    const ja = preferred.value === 'ja'
    return [minutes && minutes + (ja ? '分' : ' min'), (rest || !minutes) && rest + (ja ? '秒' : ' s')].filter(Boolean).join(ja ? '' : ' ')
  }
  if (seconds % 60 === 0) return `${seconds / 60} 分钟`
  if (seconds > 60) return `${Math.floor(seconds / 60)} 分 ${seconds % 60} 秒`
  return `${seconds} 秒`
}
const selectedMatchMode = ref<'ranked' | 'casual'>(l12State.matchmaking?.queued && l12State.matchmaking.mode === 'casual' ? 'casual' : 'ranked')
const roomCodeCopied = ref(false)
const rankedRulesOpen = ref(false)

const changingFaction = ref(false)
const pendingFaction = ref<'order' | 'chaos' | 'fate' | null>(null)
function rankedDialogKey(event: KeyboardEvent) {
  // Card details are teleported out of this dialog and handle their own keys.
  if (event.defaultPrevented || event.isComposing) return
  handleDialogKeydown(event, event.currentTarget as HTMLElement, () => {
    if (pendingFaction.value) {
      if (!factionSaving.value) pendingFaction.value = null
    } else rankedRulesOpen.value = false
  })
}
const rulesDialog = ref<HTMLElement | null>(null)
const factionDialog = ref<HTMLElement | null>(null)
// Focus returns to whatever opened the dialog once it closes.
let dialogOpener: HTMLElement | null = null
watch([rankedRulesOpen, () => Boolean(pendingFaction.value)], (open, wasOpen) => {
  if (typeof document === 'undefined') return
  const anyOpen = Array.isArray(open) ? open.some(Boolean) : Boolean(open)
  const anyWas = Array.isArray(wasOpen) ? wasOpen.some(Boolean) : Boolean(wasOpen)
  if (anyOpen) {
    if (!anyWas) dialogOpener = typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null
    void nextTick(() => (factionDialog.value ?? rulesDialog.value)?.querySelector('button')?.focus({ preventScroll: true }))
    return
  }
  if (!anyOpen && anyWas && dialogOpener) {
    const opener = dialogOpener
    dialogOpener = null
    requestAnimationFrame(() => { if (opener.isConnected && opener.getClientRects().length) opener.focus() })
  }
})

const factionSaving = ref(false)
const pendingFactionName = computed(() => ranked.value?.config.factions.find(item => item.id === pendingFaction.value)?.name || '')
const selectedDeckNames = ref<Record<L12DeckSelectionScope, string>>({
  ranked: '', casual: '', friendly: '', 'sandbox-player': '', 'sandbox-opponent': '',
})
const selectedDecks = ref<Record<L12DeckSelectionScope, ModeDeckSelection | null>>(emptySelections())
const selectionMessages = ref<Record<L12DeckSelectionScope, string>>(emptySelectionMessages())
const deckSelectorOpen = ref(false)
const deckSelectorScope = ref<L12DeckSelectionScope>('friendly')
const deckSelectorConfirming = ref(false)
const deckSelectorError = ref('')
const modeActionPending = ref(false)
watch(() => l12State.matchmaking?.mode, mode => {
  if (mode === 'ranked' || mode === 'casual') selectedMatchMode.value = mode
})
const guestDeckList = computed(() => platformState.account?.id && platformState.token ? [] : Object.values(cachedDecks.value))
const activeDeckScope = computed<L12DeckSelectionScope>(() => {
  if ((!props.matchmakingOnly && l12State.room) || tab.value === 'friendly') return 'friendly'
  return selectedMatchMode.value
})
const currentSelection = computed(() => selectedDecks.value[activeDeckScope.value])
const currentDeck = computed(() => currentSelection.value?.body)
// The join request sets queueDeckName synchronously after validating the chosen
// revision. Never reconstruct a queued deck from an editor or a later login.
const pendingCover = ref<Pick<SavedL12Deck, 'name' | 'masterId' | 'cardIds' | 'representativeCardIds'> | null>(null)
watch(() => l12State.matchRequest, request => {
  if (request !== 'joining') return
  const deck = currentDeck.value
  pendingCover.value = !props.matchmakingOnly && tab.value === 'match' && deck && deck.name === l12State.queueDeckName
    && platformState.account?.id && platformState.account.id === l12State.accountId
    ? { name: deck.name, masterId: deck.masterId, representativeCardIds: deck.representativeCardIds?.slice(), cardIds: deck.cardIds.slice() }
    : null
}, { flush: 'sync' })
watch([() => platformState.account?.id, () => platformState.token, () => l12State.sessionId, () => l12State.accountId,
  () => !!l12State.queueDeckName], (next, previous) => {
  if (!next[4] || next.slice(0, 4).some((v, i) => v !== previous[i])) pendingCover.value = null
}, { flush: 'sync' })
const deckSelectionAriaLabel = computed(() => `更换牌库：${currentDeck.value?.name || '未选择牌库'}`)
const selectorCurrentName = computed(() => selectedDeckNames.value[deckSelectorScope.value])
const me = computed(() => l12State.room?.players.find(player => player.playerIndex === l12State.room?.yourPlayerIndex))
const isRoomHost = computed(() => l12State.room?.yourPlayerIndex === 0)
const editableRoomOptions = ref<RoomOptions>({ ...roomOptions.value })
const directorAccess = useDirectorAccess()
const wideScreen = computed(() => Boolean(unref(directorAccess.wide)))
const variantsEnabled = computed(() => Boolean(unref(variantsOpen)))
const activeVariantRoom = computed(() => variantsEnabled.value && !props.matchmakingOnly ? l12State.room?.variant : undefined)
const variantOccupied = computed(() => {
  const room = l12State.room
  const variant = activeVariantRoom.value
  if (!room) return 0
  if (!variant) return room.players.length
  const seated = variant.seats.filter(seat => Number.isInteger(seat) && seat >= 0).length
  return Math.max(seated, room.players.length)
})
const variantOverCapacity = computed(() => Boolean(activeVariantRoom.value && variantOccupied.value > activeVariantRoom.value.capacity))
const variantPlayers = computed(() => l12State.room?.players ?? [])
const createVariantMode = computed<MatchVariant | 'standard'>(() => roomOptions.value.variantId ?? 'standard')
const editVariantMode = computed<MatchVariant | 'standard'>(() => editableRoomOptions.value.variantId ?? l12State.room?.variant?.variantId ?? 'standard')
const createVariantSelected = computed(() => createVariantMode.value !== 'standard')
const editVariantSelected = computed(() => editVariantMode.value !== 'standard')
const teamDeckConflict = computed(() => {
  const conflicts = activeVariantRoom.value?.conflicts
  if (!conflicts?.length) return ''
  const first = conflicts[0]
  const more = conflicts.length > 1 ? '，共 ' + conflicts.length + ' 种同名卡超限，详见上方牌库冲突' : '，需减少 ' + (first.copies - 3) + ' 张'
  return '队伍牌库冲突 · ' + first.name + ' 合计 ' + first.copies + '/3' + more
})
function teamDeckConflictLabel() {
  const conflicts = activeVariantRoom.value?.conflicts
  if (!conflicts?.length || preferred.value === 'zh') return teamDeckConflict.value
  const first = conflicts[0]
  const ja = preferred.value === 'ja'
  const detail = conflicts.length > 1
    ? (ja ? '上限超過は計' + conflicts.length + '種類。上の詳細を確認してください' : conflicts.length + ' cards over the limit. See conflicts above')
    : (ja ? (first.copies - 3) + '枚減らしてください' : 'Remove ' + (first.copies - 3))
  return ui('队伍牌库冲突') + ' · ' + ui(first.name) + ' ' + first.copies + '/3 · ' + detail
}

const variantReadyBlocked = computed(() => Boolean(activeVariantRoom.value && (!wideScreen.value || variantOverCapacity.value || teamDeckConflict.value || l12State.room?.started)))
const variantRosterDisabled = computed(() => Boolean(activeVariantRoom.value && (!wideScreen.value || l12State.room?.started)))

function onCreateVariantModeChange(value: MatchVariant | 'standard') {
  roomOptions.value.variantId = value
  if (value === 'standard') restoreFriendlyDisasterMode()
  else if (['none', 'random'].includes(roomOptions.value.disasterMode)) roomOptions.value.disasterMode = 'all'
}
function onEditVariantModeChange(value: MatchVariant | 'standard') {
  editableRoomOptions.value.variantId = value
  const saved = l12State.room?.options?.disasterMode
  if (value === 'standard' && isFriendlyDisasterMode(saved)) editableRoomOptions.value.disasterMode = saved
  else if (['none', 'random'].includes(editableRoomOptions.value.disasterMode)) editableRoomOptions.value.disasterMode = 'all'
}
function onVariantSeatMove(seat: number, revision: number) {
  if (!activeVariantRoom.value) return
  moveVariantSeat(seat, revision)
}
function onVariantDeckPick(playerIndex: number) {
  if (!activeVariantRoom.value || playerIndex !== l12State.room?.yourPlayerIndex) return
  openDeckSelector()
}

function friendlyUsesRestrictions() {
  return l12State.room?.options?.useCardRestrictions ?? roomOptions.value.useCardRestrictions
}
function scopeNeedsPolicy(scope: L12DeckSelectionScope) {
  return scope === 'ranked' || (scope === 'friendly' && friendlyUsesRestrictions())
}
function restrictionsForScope(scope: L12DeckSelectionScope) {
  if (scope === 'ranked' && operationsPolicy.value?.rankedCardRestrictions)
    return operationsPolicy.value.rankedCardRestrictions
  if (scope === 'ranked' || (scope === 'friendly' && friendlyUsesRestrictions()))
    return operationsPolicy.value?.cardRestrictions ?? []
  return []
}
function friendlyRulesKey() {
  const restrictions = friendlyUsesRestrictions()
    ? `restricted:${operationsPolicy.value?.version ?? 'unversioned'}`
    : 'open'
  const variant = activeVariantRoom.value
  return variant ? [restrictions, variant.variantId, roomHasCity('friendly')].join(':') : restrictions
}
function roomHasCity(scope: L12DeckSelectionScope) {
  const v = activeVariantRoom.value
  if (scope !== 'friendly' || !v) return false
  return v.variantId === 'fury' || (v.variantId === 'deity' && v.seats[0] === l12State.room?.yourPlayerIndex)
}
function deckError(deck: SavedL12Deck | undefined, scope = activeDeckScope.value) {
  if (selectionMessages.value[scope]) return selectionMessages.value[scope]
  if (!deck) return '尚未选择牌库'
  if (!catalog.value.length || (scopeNeedsPolicy(scope) && !operationsPolicy.value)) return '正在加载当前模式规则'
  return validateDeck(deck, catalog.value, restrictionsForScope(scope), roomHasCity(scope))
}
const currentDeckError = computed(() => deckError(currentDeck.value))
const selectorRestrictions = computed(() => restrictionsForScope(deckSelectorScope.value))
const selectorLoading = computed(() => !catalog.value.length
  || (scopeNeedsPolicy(deckSelectorScope.value) && !operationsPolicy.value))

const selectorLoadFailed = computed(() => catalogFailed.value || (scopeNeedsPolicy(deckSelectorScope.value)
  && !operationsPolicy.value && Boolean(policyError.value)))

function retrySelectorData() {
  if (!catalog.value.length) void refreshPickerCatalog()
  if (scopeNeedsPolicy(deckSelectorScope.value) && !operationsPolicy.value) void refreshOperationsPolicy()
}

function hasStoredSelection(scope: L12DeckSelectionScope) {
  return hasSavedDeckSelection(scope)
}
function hydrateDeckSelections() {
  L12_DECK_SELECTION_SCOPES.forEach(scope => {
    const name = loadSelectedDeckName(scope, cachedDecks.value)
    const deck = name ? cachedDecks.value[name] : undefined
    selectedDeckNames.value[scope] = name
    selectedDecks.value[scope] = deck?.id && deck.revision
      ? { id: deck.id, revision: deck.revision, name: deck.name, body: deck }
      : null
    selectionMessages.value[scope] = !deck && hasStoredSelection(scope)
      ? '原选择缺少可验证的服务器修订，请重新选择牌库'
      : ''
  })
}
function openDeckSelector() {
  if (!props.matchmakingOnly && l12State.room && me.value?.ready) return
  deckSelectorScope.value = activeDeckScope.value
  deckSelectorError.value = ''
  deckSelectorOpen.value = true
  retrySelectorData()
}

let componentAlive = true
let identityEpoch = 0
let selectorActionEpoch = 0
let modeActionEpoch = 0

const recentBroadcasts = ref<RankedBroadcast[]>([])
const recentBroadcastLoading = ref(false)
const recentBroadcastError = ref('')
const recentBroadcastsVisible = computed(() => !props.matchmakingOnly && tab.value === 'match'
  && selectedMatchMode.value === 'ranked' && !l12State.room && !l12State.matchFound && !l12State.game)
let recentBroadcastEpoch = 0
let recentBroadcastFlight: Promise<void> | null = null
let recentBroadcastRefreshQueued = false
const broadcastTimeFormatter = computed(() => new Intl.DateTimeFormat(preferred.value === 'zh' ? 'zh-CN' : preferred.value, {
  timeZone:'Asia/Shanghai', month:'2-digit', day:'2-digit', hour:'2-digit', minute:'2-digit', hour12:false,
}))
function broadcastTime(value: string) {
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? ui('时间未知') : broadcastTimeFormatter.value.format(date)
}
function broadcastKind(type: string) {
  if (type === 'win-streak') return '连胜'
  if (type === 'streak-ended') return '终结'
  if (type === 'highest-tier') return '晋升'
  if (type === 'faction-first' || type === 'faction-top-five') return '称号'
  return type.startsWith('master-champion-') ? '主宰' : '广播'
}
function refreshRecentBroadcasts() {
  if (!componentAlive || !recentBroadcastsVisible.value) return
  if (recentBroadcastFlight) {
    recentBroadcastRefreshQueued = true
    recentBroadcastLoading.value = true
    return recentBroadcastFlight
  }
  const epoch = recentBroadcastEpoch
  const current = () => componentAlive && recentBroadcastsVisible.value && epoch === recentBroadcastEpoch
  recentBroadcastLoading.value = true
  recentBroadcastError.value = ''
  const flight = Promise.resolve().then(() => current() ? rankedApi.broadcasts(5) : null).then(rows => {
    if (rows && current()) recentBroadcasts.value = rows.slice(0, 5)
  }).catch(() => {
    if (current()) recentBroadcastError.value = '广播暂时无法加载'
  }).finally(() => {
    if (recentBroadcastFlight === flight) recentBroadcastFlight = null
    if (!componentAlive) return
    if (current()) recentBroadcastLoading.value = false
    if (recentBroadcastRefreshQueued && recentBroadcastsVisible.value) {
      recentBroadcastRefreshQueued = false
      void refreshRecentBroadcasts()
    }
  })
  recentBroadcastFlight = flight
  return flight
}
watch(() => [recentBroadcastsVisible.value, rankedBroadcastPlayback.claim?.broadcast.id ?? ''] as const,
  ([visible, claimId], previous) => {
    if (!visible) {
      recentBroadcastEpoch++
      recentBroadcastRefreshQueued = false
      recentBroadcastLoading.value = false
      recentBroadcasts.value = []
      recentBroadcastError.value = ''
    } else if (!previous?.[0] || claimId && claimId !== previous[1]) {
      void refreshRecentBroadcasts()
    }
  }, { immediate:true, flush:'sync' })

function identityCurrent(epoch: number, accountId: string | undefined, token: string) {
  return componentAlive && identityEpoch === epoch && platformState.account?.id === accountId && platformState.token === token
}
function selectionCurrent(scope: L12DeckSelectionScope, id: string, revision: number) {
  const selection = selectedDecks.value[scope]
  return selection?.id === id && selection.revision === revision
}
function requestStatus(error: unknown) {
  return error && typeof error === 'object' && 'status' in error && typeof error.status === 'number' ? error.status : 0
}
function bodyFailureMessage(error: unknown, scope: L12DeckSelectionScope, markSelection = true) {
  const status = requestStatus(error)
  if (status === 404) {
    const message = '这副牌库当前不可用，请重新选择；其他模式的选择没有改变'
    if (markSelection) selectionMessages.value[scope] = message
    return message
  }
  if (status === 409) {
    const message = '牌库已有新修订，请刷新目录并明确选择；未自动重试旧正文'
    if (markSelection) selectionMessages.value[scope] = message
    return message
  }
  return error instanceof Error ? error.message : '牌库正文暂不可读取'
}
function cachedSelection(deck: SavedL12Deck, summary?: PrivateDeckSummary): ModeDeckSelection {
  if (!deck.id || !deck.revision) throw new Error('牌库缺少稳定身份或修订，请重新选择')
  return { id: deck.id, revision: deck.revision, name: deck.name, body: deck, summary }
}

async function confirmDeckSelection(candidate: DeckSelectionCandidate) {
  if (deckSelectorConfirming.value || (!props.matchmakingOnly && l12State.room && me.value?.ready)) return
  const scope = deckSelectorScope.value
  const action = ++selectorActionEpoch
  const epoch = identityEpoch
  const accountId = platformState.account?.id
  const token = platformState.token
  const id = candidate.id
  const revision = candidate.revision
  const current = () => identityCurrent(epoch, accountId, token) && selectorActionEpoch === action
    && deckSelectorOpen.value && deckSelectorScope.value === scope && !(!props.matchmakingOnly && l12State.room && me.value?.ready)
  deckSelectorConfirming.value = true
  deckSelectorError.value = ''
  try {
    if (!id || !revision) throw new Error('牌库缺少稳定身份或修订，请重新选择')
    const deck = 'counts' in candidate
      ? await loadPrivateDeckBody({ id, revision }, current)
      : candidate
    if (!current()) return
    if (deck.id !== id || deck.revision !== revision) throw new Error('服务器返回了不同的牌库身份或修订，请重新选择')
    const invalid = !catalog.value.length || (scopeNeedsPolicy(scope) && !operationsPolicy.value)
      ? '正在加载当前模式规则'
      : validateDeck(deck, catalog.value, restrictionsForScope(scope), roomHasCity(scope))
    if (invalid) { deckSelectorError.value = invalid; return }
    await saveSelectedDeckName(scope, deck.name)
    if (!current()) return
    const selection = cachedSelection(deck, 'counts' in candidate ? candidate : undefined)
    const nextCache = { ...cachedDecks.value }
    Object.keys(nextCache).filter(name => nextCache[name]?.id === deck.id).forEach(name => delete nextCache[name])
    nextCache[deck.name] = deck
    cachedDecks.value = nextCache
    selectedDecks.value[scope] = selection
    selectedDeckNames.value[scope] = deck.name
    selectionMessages.value[scope] = ''
    deckSelectorOpen.value = false
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error)) deckSelectorError.value = bodyFailureMessage(error, scope, false)
  } finally {
    if (identityCurrent(epoch, accountId, token) && selectorActionEpoch === action) deckSelectorConfirming.value = false
  }
}
function cancelDeckSelection() {
  selectorActionEpoch++
  deckSelectorConfirming.value = false
  deckSelectorError.value = ''
  deckSelectorOpen.value = false
}
function visibleDeckLabel(index: number) {
  const player = l12State.room?.players[index]
  if (!player) return ui('尚未选择牌库')
  return player.playerIndex === l12State.room?.yourPlayerIndex
    ? (player.deckName || ui('尚未选择牌库'))
    : ui('已选择牌库')
}
const optionLabels = {
  spectating: { public: '公开观战（大厅展示用户名和主宰）', friends: '仅好友观战', disabled: '禁止观战' },
  handVisibility: { request: '查看手牌需申请', public: '观战者可看手牌' },
  disasterMode: { all: '全部天灾', random: '随机天灾', season: '赛季天灾', custom: '自定天灾（沙盒）', none: '不使用天灾' },
} as const

let maintenanceClockTimer = 0
let refreshingOperationsPolicy: number | null = null
let roomDefaultsHydrated = false
let friendlyDisasterModeChosen = false
let roomDeckSubmitKey = ''
let roomDeckSyncKey = ''
let roomDeckSyncPromise: Promise<boolean> | null = null

function restoreFriendlyDisasterMode() {
  const saved = loadFriendlyDisasterMode(platformState.account?.id)
  const defaultMode = operationsPolicy.value?.defaultRoomConfig.disasterMode
  friendlyDisasterModeChosen = saved !== undefined
  roomOptions.value.disasterMode = saved ?? (isFriendlyDisasterMode(defaultMode) ? defaultMode : 'all')
}
restoreFriendlyDisasterMode()
watch(() => platformState.account?.id, restoreFriendlyDisasterMode, { flush: 'sync' })

function rememberFriendlyDisasterMode(event: Event) {
  const mode = (event.target as HTMLSelectElement | null)?.value
  if (!isFriendlyDisasterMode(mode)) return
  friendlyDisasterModeChosen = true
  roomOptions.value.disasterMode = mode
  saveFriendlyDisasterMode(platformState.account?.id, mode)
}

let rankedRead = 0
let rankedDeferred = false

async function refreshRankedOverview() {
  const request = ++rankedRead
  const epoch = identityEpoch, account = platformState.account?.id, token = platformState.token
  const season = operationsPolicy.value?.season.id
  const current = () => request === rankedRead && identityCurrent(epoch, account, token)
    && operationsPolicy.value?.season.id === season
  // Account and token updates can arrive together. Start only the latest read.
  await Promise.resolve()
  if (!current()) return
  rankedDeferred = typeof document !== 'undefined' && document.hidden
  if (rankedDeferred) return
  try {
    const overview = await rankedApi.overview()
    if (!current() || overview.profile.accountId !== (account ?? '')
      || (season && overview.profile.seasonId !== season)) return
    ranked.value = normalizeRankedOverview(overview)
  } catch (error) {
    if (current()) l12State.notice = error instanceof Error ? error.message : '排位资料加载失败'
  }
}

function invalidateRankedOverview() {
  ranked.value = null
  changingFaction.value = false
  pendingFaction.value = null
  void refreshRankedOverview()
}

function resumeRankedOverview() {
  if (!document.hidden && rankedDeferred) {
    rankedDeferred = false
    void refreshRankedOverview()
  }
}

function consumeOperationsPolicy(policy: EffectiveOperationsPolicy) {
  if (operationsPolicy.value && policy.version < operationsPolicy.value.version) return
  operationsPolicy.value = policy
  policyError.value = ''
  if (roomDefaultsHydrated) return
  const preservedVariantId = variantsEnabled.value ? roomOptions.value.variantId : undefined
  roomOptions.value = {
    matchModeId: 'friendly',
    spectating: policy.defaultRoomConfig.spectating,
    handVisibility: policy.defaultRoomConfig.handVisibility,
    disasterMode: friendlyDisasterModeChosen ? roomOptions.value.disasterMode
      : isFriendlyDisasterMode(policy.defaultRoomConfig.disasterMode) ? policy.defaultRoomConfig.disasterMode : 'all',
    useCardRestrictions: false,
    ...(preservedVariantId ? { variantId: preservedVariantId } : {}),
  }
  if (preservedVariantId && preservedVariantId !== 'standard' && ['none', 'random'].includes(roomOptions.value.disasterMode)) roomOptions.value.disasterMode = 'all'
  roomDefaultsHydrated = true
}

async function refreshOperationsPolicy() {
  const epoch = identityEpoch, account = platformState.account?.id, token = platformState.token
  if (refreshingOperationsPolicy === epoch) return
  refreshingOperationsPolicy = epoch
  if (!operationsPolicy.value) policyError.value = ''
  const previous = l12State.operationsPolicy
  try {
    const policy = await getEffectiveOperationsPolicy()
    const latest = l12State.operationsPolicy
    if (!identityCurrent(epoch, account, token)
      || (latest && (policy.version < latest.version || (latest !== previous && policy.version === latest.version)))) return
    consumeOperationsPolicy(policy)
    l12State.operationsPolicy = policy
  } catch (error) {
    if (identityCurrent(epoch, account, token) && l12State.operationsPolicy === previous)
      policyError.value = error instanceof Error ? error.message : '运营规则加载失败'
  } finally {
    if (refreshingOperationsPolicy === epoch) refreshingOperationsPolicy = null
  }
}

watch(() => l12State.operationsPolicy, policy => {
  if (policy) consumeOperationsPolicy(policy)
}, { immediate: true, flush: 'sync' })

watch(() => operationsPolicy.value?.season.id, () => {
  // Mount already reads the profile once after policy and deck hydration.
  if (rankedRead > 0) invalidateRankedOverview()
}, { flush: 'sync' })

watch(() => [l12State.room?.options, l12State.room?.variant] as const, ([options, variant]) => {
  if (!options) return
  const next: RoomOptions = {
    matchModeId: 'friendly',
    spectating: options.spectating,
    handVisibility: options.handVisibility,
    disasterMode: options.disasterMode === 'custom' ? 'all' : options.disasterMode,
    useCardRestrictions: options.useCardRestrictions === true,
  }
  if (variantsEnabled.value) {
    next.variantId = variant?.variantId ?? options.variantId ?? 'standard'
    if (next.variantId !== 'standard' && ['none', 'random'].includes(next.disasterMode)) next.disasterMode = 'all'
  }
  editableRoomOptions.value = next
}, { immediate: true, deep: true })

async function refreshGuestDecks(epoch: number, accountId: string | undefined, token: string) {
  if (accountId || token) return
  try {
    const decks = await ensureOfficialPrebuiltDecks()
    if (!identityCurrent(epoch, accountId, token)) return
    cachedDecks.value = decks
    hydrateDeckSelections()
  } catch (error) {
    if (identityCurrent(epoch, accountId, token) && deckErrorBelongsToCurrentAccount(error))
      l12State.notice = error instanceof Error ? error.message : '牌库暂不可读取'
  }
}

hydrateDeckSelections()
watch(() => [platformState.account?.id, platformState.token] as const, ([accountId, token]) => {
  identityEpoch++
  if (!operationsPolicy.value) void refreshOperationsPolicy()
  invalidateRankedOverview()
  selectorActionEpoch++
  modeActionEpoch++
  modeActionPending.value = false
  roomDeckSubmitKey = ''
  roomDeckSyncKey = ''
  roomDeckSyncPromise = null
  deckSelectorOpen.value = false
  deckSelectorConfirming.value = false
  deckSelectorError.value = ''
  cachedDecks.value = visibleDecks()
  try { hydrateDeckSelections() }
  catch (error) { l12State.notice = error instanceof Error ? error.message : '牌库选择暂不可读取' }
  if (!accountId && !token) void refreshGuestDecks(identityEpoch, accountId, token)
  else {
    const epoch = identityEpoch
    void initializeDeckCache().then(() => { if (identityCurrent(epoch, accountId, token)) { cachedDecks.value = loadSavedDecks(); hydrateDeckSelections() } })
      .catch(error => { if (identityCurrent(epoch, accountId, token)) l12State.notice = error.message })
  }
}, { flush: 'sync' })
function refreshPersistentDecks() { cachedDecks.value = visibleDecks(); hydrateDeckSelections() }
onBeforeUnmount(() => window.removeEventListener('l12-deck-cache-changed', refreshPersistentDecks))

onMounted(async () => {
  window.addEventListener('l12-deck-cache-changed', refreshPersistentDecks)
  maintenanceClockTimer = window.setInterval(() => { policyNow.value = Date.now() }, 1_000)
  window.addEventListener('l12-resource-operationsPolicy', onOperationsResource)
  if (typeof document !== 'undefined') document.addEventListener('visibilitychange', resumeRankedOverview)
  const epoch = identityEpoch
  const account = platformState.account?.id, token = platformState.token
  // Policy and local deck hydration are independent. Keep rank data off
  // the critical path for an authenticated offline session's connection.
  const policyReady = refreshOperationsPolicy()
  void refreshPickerCatalog()
  try {
    const decks = await (account && token ? initializeDeckCache().then(() => loadSavedDecks()) : ensureOfficialPrebuiltDecks())
    if (identityCurrent(epoch, account, token)) {
      cachedDecks.value = decks
      hydrateDeckSelections()
    }
  } catch (error) {
    if (identityCurrent(epoch, account, token) && deckErrorBelongsToCurrentAccount(error))
      l12State.notice = error instanceof Error ? error.message : '牌库暂不可读取'
  }
  if (!identityCurrent(epoch, account, token)) return
  await policyReady
  if (!identityCurrent(epoch, account, token)) return
  const connection = account && token && l12State.status === 'offline'
    ? connect().catch(() => { /* 页面保留离线提示，创建/加入时仍可重试。 */ }) : undefined
  await refreshRankedOverview()
  await connection
})

onBeforeUnmount(() => {
  componentAlive = false
  recentBroadcastEpoch++
  recentBroadcastRefreshQueued = false
  identityEpoch++
  selectorActionEpoch++
  modeActionEpoch++
  roomDeckSyncPromise = null
  window.clearInterval(maintenanceClockTimer)
  window.removeEventListener('l12-resource-operationsPolicy', onOperationsResource)
  if (typeof document !== 'undefined') document.removeEventListener('visibilitychange', resumeRankedOverview)
})

function onOperationsResource(event: Event) {
  if ((event as CustomEvent).detail?.fallback === true && l12State.status !== 'online')
    void refreshOperationsPolicy()
}

async function loadSelectedBody(scope: L12DeckSelectionScope, current: () => boolean) {
  const selection = selectedDecks.value[scope]
  if (!selection?.id || !selection.revision) throw new Error('当前选择缺少可验证的牌库修订，请重新选择')
  if (!platformState.account?.id || !platformState.token) return selection.body
  const body = await loadPrivateDeckBody({ id: selection.id, revision: selection.revision }, current)
  if (!current()) return null
  if (body.id !== selection.id || body.revision !== selection.revision)
    throw new Error('服务器返回了不同的牌库身份或修订，请重新选择')
  const nextCache = { ...cachedDecks.value }
  Object.keys(nextCache).filter(name => nextCache[name]?.id === body.id).forEach(name => delete nextCache[name])
  nextCache[body.name] = body
  cachedDecks.value = nextCache
  selectedDecks.value[scope] = { ...selection, name: body.name, body }
  selectedDeckNames.value[scope] = body.name
  return body
}

async function runRoomDeckSync(key: string, roomCode: string, id: string, revision: number, rulesKey: string,
    epoch: number, accountId: string | undefined, token: string) {
  const current = () => !props.matchmakingOnly && !l12State.spectating
    && identityCurrent(epoch, accountId, token) && l12State.room?.roomCode === roomCode
    && selectionCurrent('friendly', id, revision) && friendlyRulesKey() === rulesKey && !me.value?.ready && !l12State.room?.started
  try {
    const deck = await loadSelectedBody('friendly', current)
    if (!deck || !current()) return false
    const invalid = deckError(deck, 'friendly')
    if (invalid) { l12State.notice = invalid; return false }
    selectCustomDeck(deck)
    if (!current()) return false
    roomDeckSubmitKey = key
    return true
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error)) l12State.notice = bodyFailureMessage(error, 'friendly')
    return false
  }
}

async function syncCurrentRoomDeck() {
  if (props.matchmakingOnly || l12State.spectating) return false
  const roomCode = l12State.room?.roomCode
  const selection = selectedDecks.value.friendly
  if (!roomCode || !selection || me.value?.ready || l12State.room?.started) return false
  const epoch = identityEpoch
  const accountId = platformState.account?.id
  const token = platformState.token
  const rulesKey = friendlyRulesKey()
  const key = `${epoch}:${roomCode}:${selection.id}:${selection.revision}:${rulesKey}`
  if (roomDeckSubmitKey === key) return true
  if (roomDeckSyncPromise && roomDeckSyncKey === key) return roomDeckSyncPromise
  roomDeckSyncKey = key
  const task = runRoomDeckSync(key, roomCode, selection.id, selection.revision, rulesKey, epoch, accountId, token)
  roomDeckSyncPromise = task
  try { return await task }
  finally {
    if (roomDeckSyncPromise === task) {
      roomDeckSyncPromise = null
      roomDeckSyncKey = ''
    }
  }
}

// 创建、加入或恢复好友房时，只展开并提交已确认的稳定ID+修订；选择器取消不会触发这里。
watch(() => [l12State.room?.roomCode, selectedDecks.value.friendly?.id, selectedDecks.value.friendly?.revision,
  me.value?.ready, catalog.value.length, operationsPolicy.value?.version, l12State.room?.options?.useCardRestrictions, friendlyRulesKey()] as const,
() => { if (!props.matchmakingOnly && !l12State.spectating && l12State.room?.roomCode && !me.value?.ready) void syncCurrentRoomDeck() }, { immediate: true })

async function chooseFaction(faction: 'order' | 'chaos' | 'fate') {
  if (factionSaving.value) return
  if (ranked.value?.profile.faction) { pendingFaction.value = faction; return }
  await submitFaction(faction)
}
async function submitFaction(faction: 'order' | 'chaos' | 'fate') {
  if (factionSaving.value) return
  const epoch = identityEpoch, account = platformState.account?.id, token = platformState.token
  const season = operationsPolicy.value?.season.id
  const current = () => identityCurrent(epoch, account, token) && operationsPolicy.value?.season.id === season
  factionSaving.value = true
  try {
    await rankedApi.selectFaction(faction)
    if (!current()) return
    await refreshRankedOverview()
    if (!current()) return
    changingFaction.value = false
    pendingFaction.value = null
  }
  catch (error) {
    if (current()) l12State.notice = error instanceof Error ? error.message : '派系选择失败'
  }
  finally { factionSaving.value = false }
}
async function onMatch() {
  if (modeActionPending.value || l12State.matchmaking?.queued || l12State.matchRequest || l12State.matchFound) return
  const action = ++modeActionEpoch
  const epoch = identityEpoch
  const accountId = platformState.account?.id
  const token = platformState.token
  const mode = selectedMatchMode.value
  const scope: L12DeckSelectionScope = mode
  const selection = selectedDecks.value[scope]
  const observedRoomCode = props.matchmakingOnly && l12State.spectating ? l12State.room?.roomCode : undefined
  const roomContextCurrent = () => observedRoomCode
    ? l12State.spectating && l12State.observerView !== 'referee' && !l12State.room?.tournamentId
      && l12State.room?.roomCode === observedRoomCode && !l12State.leavingRoom && !l12State.matchFound
    : !l12State.room && !props.matchmakingOnly
  const current = () => identityCurrent(epoch, accountId, token) && modeActionEpoch === action
    && selectedMatchMode.value === mode && tab.value === 'match' && roomContextCurrent()
    && Boolean(selection && selectionCurrent(scope, selection.id, selection.revision))
  modeActionPending.value = true
  try {
    if (!operationsAllowed() || !(await ensureConnected())) return
    if (!current() || !selection) {
      if (identityCurrent(epoch, accountId, token)) l12State.notice = '当前模式没有可验证的牌库，请重新选择'
      return
    }
    const deck = await loadSelectedBody(scope, current)
    if (!deck || !current()) return
    const invalid = deckError(deck, scope)
    if (invalid) { l12State.notice = invalid; return }
    if (mode === 'ranked' && !ranked.value?.profile.faction) { l12State.notice = '请先选择本赛季派系'; return }
    if (l12State.matchmaking?.queued || l12State.matchRequest || l12State.matchFound) return
    joinMatchmaking(mode, deck)
    warmGameAssets()
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error)) l12State.notice = bodyFailureMessage(error, scope)
  } finally {
    if (identityCurrent(epoch, accountId, token) && modeActionEpoch === action) modeActionPending.value = false
  }
}

async function toggleReady() {
  if (me.value?.ready) { setReady(false); return }
  if (modeActionPending.value) return
  if (activeVariantRoom.value) {
    if (!wideScreen.value) {
      l12State.notice = '变体对战需要宽屏，请横屏或换用更大的屏幕。'
      return
    }
    if (variantOverCapacity.value) {
      l12State.notice = '当前人数超过该变体模式上限，无法准备。'
      return
    }
    if (variantReadyBlocked.value) return
  }
  modeActionPending.value = true
  try {
    if (await syncCurrentRoomDeck() && !variantReadyBlocked.value) {
      setReady(true)
      warmGameAssets()
    }
  } finally { modeActionPending.value = false }
}

async function ensureConnected() {
  if (!platformState.account || !platformState.token) { l12State.notice = '请先登录账号'; return false }
  if (l12State.status !== 'online') await connect()
  return true
}
function operationsAllowed() {
  if (!maintenanceActive.value) return true
  l12State.notice = '维护即将开始/维护中，对局功能已关闭。'
  return false
}
function saveRoomRules() {
  if (!isRoomHost.value) return
  const options: RoomOptions = { ...editableRoomOptions.value }
  if (variantsEnabled.value) {
    const variantId = options.variantId ?? 'standard'
    if (variantId !== 'standard' && !wideScreen.value) {
      l12State.notice = '变体对战需要宽屏，请横屏或换用更大的屏幕。'
      return
    }
    options.variantId = variantId
    if (variantId !== 'standard' && ['none', 'random'].includes(options.disasterMode)) options.disasterMode = 'all'
    const seatRevision = l12State.room?.variant?.revision ?? l12State.room?.options?.seatRevision
    if (typeof seatRevision === 'number') options.seatRevision = seatRevision
  } else {
    delete options.variantId
    delete options.seatRevision
  }
  updateRoomOptions(options)
}
async function onCreate() {
  try {
    if (variantsEnabled.value && createVariantSelected.value && !wideScreen.value) {
      l12State.notice = '变体对战需要宽屏，请横屏或换用更大的屏幕。'
      return
    }
    if (!operationsAllowed() || !(await ensureConnected())) return
    const options: RoomOptions = { ...roomOptions.value }
    if (variantsEnabled.value) {
      options.variantId = createVariantMode.value
      if (options.variantId !== 'standard' && ['none', 'random'].includes(options.disasterMode)) options.disasterMode = 'all'
      delete options.seatRevision
    } else {
      delete options.variantId
      delete options.seatRevision
    }
    createRoom(options)
  } catch {}
}
async function onJoin() { try { if (operationsAllowed() && await ensureConnected()) joinRoom(roomCode.value.trim()) } catch {} }
async function onSpectate() { try { if (operationsAllowed() && await ensureConnected()) spectateRoom(roomCode.value.trim()) } catch {} }
async function copyRoomCode() {
  const code = l12State.room?.roomCode
  if (!code) return
  try {
    await navigator.clipboard.writeText(code)
  } catch {
    const input = document.createElement('textarea')
    input.value = code
    input.style.position = 'fixed'
    input.style.opacity = '0'
    document.body.appendChild(input)
    input.select()
    document.execCommand('copy')
    input.remove()
  }
  roomCodeCopied.value = true
  window.setTimeout(() => { roomCodeCopied.value = false }, 1600)
}
</script>

<template>
  <div class="battle-hub" :class="{ 'matchmaking-only': props.matchmakingOnly, 'silver-lounge': !props.matchmakingOnly }">
    <RankedBroadcastTicker v-if="!props.matchmakingOnly"
      :defer-polling="Boolean(modeActionPending || l12State.matchFound || l12State.room?.started || l12State.game)" />
    <header v-if="!props.matchmakingOnly" class="page-head"><div><small>BATTLE LOBBY</small><h1>对战大厅</h1><p>{{ l12State.game ? '对局仍在进行' : '选择模式并确认当前牌库，准备后进入对局。' }}</p></div><div class="server-state" :class="l12State.status"><i/><span>{{ l12State.status === 'online' ? '服务器在线' : '尚未连接' }}</span></div></header>
    <section v-if="tab !== 'tutorial' && maintenanceView" class="maintenance-banner" :class="maintenanceView.phase"><b>{{ maintenanceView.title }}</b><strong>{{ maintenanceView.countdown }}</strong><span>{{ maintenanceView.message }}</span></section>
      <section v-else-if="tab !== 'tutorial' && policyError" class="policy-warning"><b>运营规则暂不可用</b><span>{{ policyError }}。页面暂用安全默认值，服务端仍会在操作时进行权威校验。</span></section>

    <BattleResumeActions v-if="!props.matchmakingOnly && tab === 'match'" />
    <section v-if="l12State.matchFound && !l12State.game" class="match-found-stage panel" data-ui-contract="match-found-state-recovery">
      <small>MATCH FOUND</small><h2>匹配成功</h2>
      <p>正在建立对局并同步双方状态，请稍候……</p>
      <code>{{ l12State.matchFound.roomCode }}</code>
    </section>
    <template v-else-if="l12State.game && !props.matchmakingOnly">
      <BattleResumeActions v-if="tab !== 'match'" />
    </template>
    <section v-else-if="l12State.room && !props.matchmakingOnly" class="room-stage panel">
      <header><div><small>BATTLE PREPARATION</small><h2>房间 <code>{{ l12State.room.roomCode }}</code></h2></div><div class="room-code"><button type="button" @click="copyRoomCode">{{ roomCodeCopied ? '已复制' : '复制房间码' }}</button></div></header>
      <VariantRoster v-if="activeVariantRoom"
        :variant-id="activeVariantRoom.variantId"
        :seats="activeVariantRoom.seats"
        :sides="activeVariantRoom.sides"
        :revision="activeVariantRoom.revision"
        :players="variantPlayers"
        :me="l12State.room.yourPlayerIndex ?? -1"
        :conflicts="activeVariantRoom.conflicts"
        :disabled="variantRosterDisabled"
        @move="onVariantSeatMove"
        @pick="onVariantDeckPick" />
      <p v-if="activeVariantRoom && !wideScreen" class="watch-disclosure" role="status">变体对战需要宽屏，请横屏或换用更大的屏幕。</p>
      <div v-if="!activeVariantRoom" class="versus">
        <article v-for="index in [0,1]" :key="index" :class="{ empty: !l12State.room.players[index] }"><span>PLAYER {{ index + 1 }}</span><b>{{ l12State.room.players[index]?.name || '等待玩家' }}</b><p>{{ visibleDeckLabel(index) }}</p><i class="player-online" :class="{ online: l12State.room.players[index]?.connected }">{{ l12State.room.players[index] ? (l12State.room.players[index]?.connected ? '在线' : '已断开') : '等待加入' }}</i><em>{{ l12State.room.players[index]?.ready ? '已准备' : '未准备' }}</em></article><strong>VS</strong>
      </div>
      <div v-if="l12State.room.options" class="room-rule-summary"><b>房主规则</b><span>好友房</span><span>{{ l12State.room.options.useCardRestrictions ? '启用运营禁限卡' : '不启用运营禁限卡' }}</span><span>{{ optionLabels.spectating[l12State.room.options.spectating] }}</span><span>{{ optionLabels.handVisibility[l12State.room.options.handVisibility] }}</span><span>{{ optionLabels.disasterMode[l12State.room.options.disasterMode] }}</span><span v-if="l12State.room.operationsPolicyVersion">运营规则 v{{ l12State.room.operationsPolicyVersion }}</span></div>
      <details v-if="isRoomHost" class="room-rule-editor"><summary>调整房间规则</summary>
        <header><span>保存后双方准备状态会重置</span></header>
        <VariantModePicker v-if="variantsEnabled" :model-value="editVariantMode" :wide="wideScreen" :occupied="variantOccupied" @update:model-value="onEditVariantModeChange" />
        <div class="room-settings"><div><b>禁限卡规则</b><select v-model="editableRoomOptions.useCardRestrictions"><option :value="false">不启用运营禁限卡</option><option :value="true">启用运营禁限卡</option></select></div><div><b>观战权限</b><select v-model="editableRoomOptions.spectating"><option value="public">公开观战（大厅展示用户名和主宰）</option><option value="friends">仅限好友观战</option><option value="disabled">禁止观战</option></select></div><div><b>观战者查看手牌</b><select v-model="editableRoomOptions.handVisibility"><option value="request">需要当局玩家同意</option><option value="public">默认公开</option></select></div><div><b>天灾模式</b><select v-model="editableRoomOptions.disasterMode" @change="rememberFriendlyDisasterMode"><option value="all">全部天灾</option><option v-if="!editVariantSelected" value="random">随机天灾</option><option value="season">赛季天灾</option><option value="none" :disabled="variantsEnabled && editVariantSelected">不使用天灾</option></select></div></div>
        <button type="button" @click="saveRoomRules">保存房间规则</button>
      </details>
      <section v-if="!props.matchmakingOnly && operationsPolicy?.announcements?.length" class="long-term-announcements" data-ui-contract="long-term-announcements-above-deck"><article v-for="item in operationsPolicy.announcements" :key="item.id"><b>长期公告</b><span>{{ item.content }}</span></article></section>
      <section class="deck-selection-block deck-selection-block--room" :class="{ invalid: !!currentDeckError }">
        <header><div><small>ROOM DECK</small><b>好友房牌库</b></div><span :class="{ invalid: !!currentDeckError || !!teamDeckConflict }">{{ currentDeckError || (teamDeckConflict ? '队伍牌库冲突' : '符合好友房规则') }}</span></header>
        <button class="deck-selection-trigger" type="button" :aria-label="deckSelectionAriaLabel" :disabled="me?.ready" @click="openDeckSelector">
          <DeckCover v-if="currentDeck" variant="compact" :master-id="currentDeck.masterId" :master-name="byId.get(currentDeck.masterId)?.nameZh" :name="currentDeck.name" :catalog="catalog" :cover-card-ids="currentDeck.representativeCardIds" :source-card-ids="currentDeck.cardIds" context="点击封面更换牌库" :meta="`${deckCountSummary(currentDeck.cardIds, byId).label} 张主牌`"/>
          <DeckCover v-else variant="compact" name="未选择牌库" context="点击封面选择牌库" meta="当前没有已保存牌库"/>
          <span v-if="me?.ready" class="deck-selection-hint">已准备，取消准备后可更换</span>
        </button>
      </section>
      <p v-if="teamDeckConflict" id="team-deck-conflict" class="team-deck-conflict" role="status">{{ teamDeckConflictLabel() }}。{{ me?.ready ? '请取消准备后更换牌库。' : '请与队友调整牌库后再准备。' }}</p>
      <footer><button class="leave-room" type="button" @click="leaveRoom()">{{ l12State.room.yourPlayerIndex === 0 ? '关闭房间并返回大厅' : '离开房间并返回大厅' }}</button><router-link to="/decks">管理我的牌库</router-link><button class="primary"
        :aria-describedby="teamDeckConflict ? 'team-deck-conflict' : undefined"
        :disabled="!me?.ready && (modeActionPending || l12State.room.players.length < 2 || !!currentDeckError || variantReadyBlocked)" @click="toggleReady">{{ me?.ready ? '取消准备' : modeActionPending ? '正在校验牌库…' : '准备对战' }}</button></footer>
    </section>

    <template v-else>
      <section v-if="!props.matchmakingOnly && operationsPolicy?.announcements?.length" class="long-term-announcements" data-ui-contract="long-term-announcements-above-deck"><article v-for="item in operationsPolicy.announcements" :key="item.id"><b>长期公告</b><span>{{ item.content }}</span></article></section>
      <div v-if="!props.matchmakingOnly" class="mode-tabs">
        <button data-lobby-art-slot="match" aria-label="匹配" :class="{ active: tab === 'match' }" @click="tab = 'match'"><picture class="mode-tab-art" aria-hidden="true"><source media="(max-width: 700px)" :srcset="matchModeMobile"><img loading="lazy" decoding="async" :src="matchModeWide" alt="" @error="restoreMatchArt"></picture><small>MATCH</small><b>匹配</b></button>
        <button data-lobby-art-slot="friendly" aria-label="好友房" :class="{ active: tab === 'friendly' }" @click="tab = 'friendly'"><picture class="mode-tab-art" aria-hidden="true"><source media="(max-width: 700px)" :srcset="roomModeMobile"><img loading="lazy" decoding="async" :src="roomModeWide" alt="" @error="restoreRoomArt"></picture><small>ROOM</small><b>好友房</b></button>
        <button data-lobby-art-slot="watch" aria-label="观战" :class="{ active: tab === 'watch' }" @click="tab = 'watch'"><picture class="mode-tab-art" aria-hidden="true"><source media="(max-width: 700px)" :srcset="watchModeMobile"><img loading="lazy" decoding="async" :src="watchModeWide" alt="" @error="restoreWatchArt"></picture><small>WATCH</small><b>观战</b></button>
        <button data-lobby-art-slot="tutorial" aria-label="教学" :class="{ active: tab === 'tutorial' }" @click="tab = 'tutorial'"><picture class="mode-tab-art" aria-hidden="true"><source media="(max-width: 700px)" :srcset="tutorialModeMobile"><img loading="lazy" decoding="async" :src="tutorialModeWide" alt="" @error="restoreTutorialArt"></picture><small>TUTORIAL</small><b>教学</b></button>
      </div>

      <section v-if="tab === 'match'" class="mode-panel panel public-match">
        <header class="public-match-head">
          <div class="match-identity">
            <img v-if="selectedMatchMode === 'ranked' && rankEmblem && !changingFaction"
              class="rank-emblem" :src="rankEmblem" alt="" width="78" height="72" />
            <div class="match-summary">
              <h2>公开匹配</h2>
              <template v-if="selectedMatchMode === 'ranked'">
                <span v-if="operationsPolicy" class="season-name">{{ operationsPolicy.season.name }}</span>
                <div v-if="ranked?.profile.faction && !changingFaction" class="ranked-profile">
                  <b :style="{ '--accent': currentFaction?.color }">{{ rankedText(currentFaction?.name || ranked.profile.faction) }} · {{ rankedText(ranked.profile.placed ? ranked.profile.tier : `定级 ${ranked.profile.placementPlayed}/${ranked.config.placementMatches}`) }}</b>
                  <span>{{ ui('个人七曜值') }} {{ ranked.profile.sevenValue.toLocaleString() }}</span>
                  <span v-if="ranked.profile.titles?.length">{{ ranked.profile.titles.map(rankedText).join(' · ') }}</span>
                  <span v-else-if="ranked.profile.title">{{ rankedText(ranked.profile.title) }}</span>
                </div>
              </template>
            </div>
          </div>
          <div v-if="selectedMatchMode === 'ranked'" class="ranked-actions">
            <button class="ranked-rules-button" type="button" @click="rankedRulesOpen = true">排位规则</button>
            <button v-if="!props.matchmakingOnly && ranked?.profile.faction && !changingFaction"
              type="button" @click="changingFaction = true">改选派系</button>
          </div>
        </header>

        <p v-if="props.matchmakingOnly && selectedMatchMode === 'ranked' && ranked && !ranked.profile.faction">请返回大厅选择本赛季派系，或使用休闲匹配。</p>
        <div v-else-if="!props.matchmakingOnly && selectedMatchMode === 'ranked' && ranked && (!ranked.profile.faction || changingFaction)" class="faction-select">
          <b>{{ changingFaction ? '改选本赛季派系' : '选择本赛季派系' }}</b>
          <strong v-if="changingFaction" class="faction-reset-warning">注意：确认更换后七曜值将清零，定级与本赛季战绩重新开始。</strong>
          <span v-else>请选择本赛季参与排位的派系。</span>
          <button v-if="changingFaction" :disabled="factionSaving" @click="changingFaction = false">返回，不更改</button>
          <div>
            <button v-for="faction in ranked.config.factions" :key="faction.id" :style="{ '--accent': faction.color }"
              :aria-current="currentFaction?.id === faction.id ? 'true' : undefined"
              :disabled="factionSaving || faction.name === ranked.profile.faction || faction.id === ranked.profile.faction"
              @click="chooseFaction(faction.id)">
              <i aria-hidden="true" class="faction-mark" :style="{ maskImage: `url(${rankedArt['./' + faction.id + '.svg']})` }"></i>
              {{ faction.name }}
            </button>
          </div>
        </div>
        <p v-if="!props.matchmakingOnly" class="watch-disclosure">开局后，观战大厅将展示双方用户名和主宰。</p>
        <div class="match-action-stack"><div class="match-options"><button :disabled="!!l12State.matchRequest || !!l12State.matchmaking?.queued" :aria-pressed="selectedMatchMode === 'ranked'" :class="{ active: selectedMatchMode === 'ranked' }" @click="selectedMatchMode = 'ranked'">排位匹配</button><button :disabled="!!l12State.matchRequest || !!l12State.matchmaking?.queued" :aria-pressed="selectedMatchMode === 'casual'" :class="{ active: selectedMatchMode === 'casual' }" @click="selectedMatchMode = 'casual'">休闲匹配</button></div>
          <button v-if="l12State.matchmaking?.queued" class="cancel-match" :disabled="!!l12State.matchRequest" @click="cancelMatchmaking()">{{ l12State.matchmaking.mode === 'ranked' ? '取消排位匹配' : '取消休闲匹配' }}</button><button v-else class="primary match-start" :disabled="!!l12State.matchRequest || modeActionPending || !currentDeck || !!currentDeckError || maintenanceActive" @click="onMatch">{{ modeActionPending ? '正在校验牌库…' : selectedMatchMode === 'ranked' ? '开始排位匹配' : '开始休闲匹配' }}</button>
        </div>
        <section v-if="!props.matchmakingOnly && selectedMatchMode === 'ranked' && ranked"
          class="faction-totals faction-totals--overview" data-ui-contract="season-totals-before-deck" aria-labelledby="season-factions">
          <h3 id="season-factions">赛季派系七曜值</h3>
          <article v-for="faction in ranked.config.factions" :key="faction.id" :style="{ '--accent': faction.color }">
            <i aria-hidden="true" class="faction-mark" :style="{ maskImage: `url(${rankedArt['./' + faction.id + '.svg']})` }"></i>
            <b>{{ faction.name }}</b><span>{{ (ranked.factionTotals[faction.name] || 0).toLocaleString() }}</span>
          </article>
        </section>
        <section v-if="l12State.matchmaking?.queued || l12State.matchRequest" class="deck-selection-block queue-selection">
          <header><b>{{ (platformState.account?.id === l12State.accountId && l12State.queueDeckName) || ui('本次匹配牌库') }}</b></header>
          <DeckCover v-if="!props.matchmakingOnly && pendingCover && platformState.account?.id === l12State.accountId && l12State.queueDeckName === pendingCover.name"
            variant="compact" :master-id="pendingCover.masterId" :name="pendingCover.name" :catalog="catalog"
            :cover-card-ids="pendingCover.representativeCardIds" :source-card-ids="pendingCover.cardIds" context="本次匹配已锁定" />
          <p>可继续浏览或观战。更换牌库或模式前，请先取消匹配。</p>
        </section>
        <section v-else class="deck-selection-block deck-selection-block--match" :class="{ invalid: !!currentDeckError }">
          <header><div><small>ACTIVE DECK</small><b>{{ selectedMatchMode === 'ranked' ? '排位牌库' : '休闲牌库' }}</b></div><span :class="{ invalid: !!currentDeckError }">{{ currentDeckError || '符合当前模式规则' }}</span></header>
          <button class="deck-selection-trigger" type="button" :aria-label="deckSelectionAriaLabel" @click="openDeckSelector">
            <DeckCover v-if="currentDeck" variant="compact" :master-id="currentDeck.masterId" :master-name="byId.get(currentDeck.masterId)?.nameZh" :name="currentDeck.name" :catalog="catalog" :cover-card-ids="currentDeck.representativeCardIds" :source-card-ids="currentDeck.cardIds" context="点击封面更换牌库" :meta="`${deckCountSummary(currentDeck.cardIds, byId).label} 张主牌`"/>
            <DeckCover v-else variant="compact" name="未选择牌库" context="点击封面选择牌库" meta="当前没有已保存牌库"/>
          </button>
        </section>
        <section v-if="recentBroadcastsVisible" class="ranked-broadcast-history" data-ui-contract="ranked-recent-five-broadcasts" aria-label="最近五条排位广播">
          <header><h3>排位广播</h3><span>最近 5 条</span></header>
          <ol v-if="recentBroadcasts.length">
            <li v-for="broadcast in recentBroadcasts" :key="broadcast.id">
              <time :datetime="broadcast.createdAt" :title="broadcastTime(broadcast.createdAt)">{{ broadcastTime(broadcast.createdAt) }}</time>
              <span class="broadcast-kind">{{ ui(broadcastKind(broadcast.eventType)) }}</span>
              <p>{{ broadcastText(broadcast) }}</p>
            </li>
          </ol>
          <p v-if="recentBroadcastError" class="broadcast-state broadcast-state--error" role="status"><span>{{ recentBroadcastError }}</span><button type="button" :disabled="recentBroadcastLoading" @click="refreshRecentBroadcasts">重试</button></p>
          <p v-else-if="!recentBroadcasts.length" class="broadcast-state" role="status">{{ recentBroadcastLoading ? '正在加载广播…' : '暂无排位广播' }}</p>
        </section>
      </section>

      <section v-else-if="tab === 'friendly'" class="mode-panel panel friendly-panel"><small>FRIENDLY ROOM</small><h2>好友对战</h2><div class="account-identity" :class="{ missing: !platformState.account }"><span>{{ platformState.account ? '当前账号' : '尚未登录' }}</span><b>{{ platformState.account?.username || ui('登录后才能创建、加入或观战房间') }}</b><router-link to="/me">{{ platformState.account ? '账号设置 →' : '前往登录 →' }}</router-link></div>
        <div class="friend-tabs" role="group" aria-label="好友房操作">
          <button type="button" :aria-pressed="friendView === 'create'" @click="friendView = 'create'">创建房间</button>
          <button type="button" :aria-pressed="friendView === 'join'" @click="friendView = 'join'">加入房间</button>
        </div>
        <div class="friendly-entry-grid"><section v-if="friendView === 'create'" class="friendly-entry-card"><button class="primary" :disabled="maintenanceActive" @click="onCreate">创建新房间</button></section>
          <section v-if="friendView === 'join'" class="friendly-entry-card"><p>输入房间码后加入对战或直接观战。</p><input v-model="roomCode" maxlength="6" aria-label="房间码" placeholder="输入 6 位房间码" @keyup.enter="onJoin"/><div class="join-actions"><button :disabled="maintenanceActive" @click="onJoin">加入对战</button><button class="spectate-button" :disabled="maintenanceActive" @click="onSpectate">直接观战</button></div></section></div>
        <section v-if="friendView === 'create'" class="room-settings-block"><header><b>创建房间规则</b><span>仅在创建新房间时使用</span></header>
          <VariantModePicker v-if="variantsEnabled" :model-value="createVariantMode" :wide="wideScreen" @update:model-value="onCreateVariantModeChange" />
          <div class="room-settings"><div><b>禁限卡规则</b><select v-model="roomOptions.useCardRestrictions"><option :value="false">不启用运营禁限卡</option><option :value="true">启用运营禁限卡</option></select></div><div><b>观战权限</b><select v-model="roomOptions.spectating"><option value="public">公开观战（大厅展示用户名和主宰）</option><option value="friends">仅限好友观战</option><option value="disabled">禁止观战</option></select></div><div><b>观战者查看手牌</b><select v-model="roomOptions.handVisibility"><option value="request">需要当局玩家同意</option><option value="public">默认公开</option></select></div><div><b>天灾模式</b><select v-model="roomOptions.disasterMode" @change="rememberFriendlyDisasterMode"><option value="all">{{ createVariantSelected ? "全部天灾（按玩法分选 5 张）" : "全部天灾（禁用与选取）" }}</option><option v-if="!createVariantSelected" value="random">随机天灾（3张随机天灾＋最终湮灭）</option><option value="season">赛季天灾（使用当前赛季天灾池）</option><option value="none" :disabled="variantsEnabled && createVariantSelected">不使用天灾（天灾值恒为0）</option></select></div></div>
        </section>
        <section class="deck-selection-block deck-selection-block--friendly" :class="{ invalid: !!currentDeckError }"><header><div><small>ACTIVE DECK</small><b>好友房牌库</b></div><span :class="{ invalid: !!currentDeckError }">{{ currentDeckError || '符合好友房规则' }}</span></header><button class="deck-selection-trigger" type="button" :aria-label="deckSelectionAriaLabel" @click="openDeckSelector"><DeckCover v-if="currentDeck" variant="compact" :master-id="currentDeck.masterId" :master-name="byId.get(currentDeck.masterId)?.nameZh" :name="currentDeck.name" :catalog="catalog" :cover-card-ids="currentDeck.representativeCardIds" :source-card-ids="currentDeck.cardIds" context="点击封面更换牌库" :meta="`${deckCountSummary(currentDeck.cardIds, byId).label} 张主牌`"/><DeckCover v-else variant="compact" name="未选择牌库" context="点击封面选择牌库" meta="当前没有已保存牌库"/></button></section>
      </section>

      <PublicWatchPanel v-else-if="tab === 'watch'" :catalog-by-id="byId" :maintenance="maintenanceActive" :ensure-connected="ensureConnected" />
      <TutorialPage v-else embedded @exit-tutorial="exitTutorial" />
    </template>
    <SavedDeckSelector :open="deckSelectorOpen" :lounge="!props.matchmakingOnly" :lobby-deck="currentDeck ?? undefined" :mode="deckSelectorScope" :guest-decks="guestDeckList"
      :teleport-target="props.overlayTarget"
      :catalog="catalog" :current-deck-id="selectedDecks[deckSelectorScope]?.id"
      :current-deck-revision="selectedDecks[deckSelectorScope]?.revision" :current-deck-name="selectorCurrentName"
      :restrictions="selectorRestrictions" :with-city="roomHasCity(deckSelectorScope)" :uses-season-restrictions="scopeNeedsPolicy(deckSelectorScope)"
      :loading="selectorLoading" :load-failed="selectorLoadFailed" @retry="retrySelectorData"
      :disabled="!!(!props.matchmakingOnly && l12State.room && me?.ready)" :confirming="deckSelectorConfirming"
      :action-error="deckSelectorError" @cancel="cancelDeckSelection" @confirm="confirmDeckSelection"/>
    <Teleport :to="props.overlayTarget || 'body'">
      <div v-if="pendingFaction" class="ranked-rules-backdrop" @click.self="!factionSaving && (pendingFaction = null)">
        <section class="ranked-rules-modal ui-state-scope" role="dialog" aria-modal="true" aria-labelledby="faction-confirm-title" ref="factionDialog" tabindex="-1" @keydown="rankedDialogKey">
          <header><h2 id="faction-confirm-title">确认改为{{ pendingFactionName }}？</h2></header>
          <div class="ranked-rules-scroll"><p class="faction-reset-warning">七曜值将清零，定级进度和本赛季战绩将重新开始。此操作不会因返回页面而撤销。</p><p>取消将保留当前派系及全部现有进度。</p></div>
          <footer><button autofocus :disabled="factionSaving" @click="pendingFaction = null">取消，保留当前派系</button><button :disabled="factionSaving" @click="submitFaction(pendingFaction!)">{{ factionSaving ? '正在更改…' : '确认清零并更改' }}</button></footer>
        </section>
      </div>
      <div v-if="rankedRulesOpen" class="ranked-rules-backdrop" @click.self="rankedRulesOpen = false">
        <section class="ranked-rules-modal ui-state-scope" role="dialog" aria-modal="true" aria-label="排位规则" ref="rulesDialog" tabindex="-1" @keydown="rankedDialogKey">
          <header><div><small>RANKED RULES</small><h2>排位规则</h2><p>{{ operationsPolicy?.season.name || ui('当前赛季') }}</p></div><button type="button" aria-label="关闭" @click="rankedRulesOpen = false">×</button></header>
          <div class="ranked-rules-scroll">
            <article><h3>七曜值</h3><p>完成 {{ ranked?.config.placementMatches || 5 }} 场定级赛后进入段位。胜负结算只显示自己的七曜值与段位变化；连胜、对手强度、段位保护与分差修正均由服务器权威计算。</p></article>
            <article><h3>赛季持续周期</h3><p>{{ formatSeasonPeriod() }}</p></article>
            <article v-if="ranked"><h3>排位用时</h3><p>每位玩家总操作时间 {{ formatRankedDuration(ranked.config.timeControl.totalTimeSeconds) }}，单次操作 {{ formatRankedDuration(ranked.config.timeControl.operationTimeSeconds) }}，断线重连宽限 {{ formatRankedDuration(ranked.config.timeControl.reconnectGraceSeconds) }}。天灾禁选／选择每一步 {{ formatRankedDuration(ranked.config.timeControl.disasterDecisionSeconds) }}，超时由服务器从合法候选中自动选择；手牌调度 {{ formatRankedDuration(ranked.config.timeControl.mulliganDecisionSeconds) }}，超时保留原手牌。</p></article>
            <article><h3>段位与派系称号</h3><div v-for="faction in ranked?.config.factions || []" :key="faction.id" class="rules-faction"><b>{{ faction.name }}</b><span>{{ faction.tiers.map(tier => `${rankedText(tier.name)}（${tier.minimum.toLocaleString()}）`).join(' → ') }}</span><small>仅最高段位可获得：第1名「{{ rankedText(faction.firstTitle) }}」；第2至5名「{{ rankedText(faction.topFiveTitle) }}」。</small></div></article>
            <article><h3>最强主宰规则</h3><p>每位主宰在赛季结算时按排位成绩确定最强玩家并授予对应专属称号；当前赛季成绩不会提前进入历史荣誉。</p></article>
            <article v-if="operationsPolicy"><p>排位使用当前赛季天灾池与禁限规则；好友房仅在启用对应规则时使用开房时的规则快照。</p><RulesCardSummary within-dialog :cards="catalog" :disaster-card-ids="operationsPolicy.disasterCardIds" :card-restrictions="operationsPolicy.cardRestrictions" disaster-mode="season" disaster-title="本赛季天灾" restriction-title="本赛季禁限卡"/></article>
          </div>
          <footer><button type="button" @click="rankedRulesOpen = false">我知道了</button></footer>
        </section>
      </div>
    </Teleport>
    <p v-if="l12State.notice && tab !== 'tutorial'" class="battle-notice">{{ l12State.notice }}</p>
  </div>
</template>

<style scoped>
.battle-hub.matchmaking-only{padding:14px}.matchmaking-only .current-deck{margin:0 0 12px}.matchmaking-only .mode-panel{margin:0;padding:16px}
@media(min-width: 650px) and (max-height: 480px) {
  .battle-hub:has(>.tutorial-page):not(:has(>.ranked-ticker)) { padding-top: 6px }
  .battle-hub:has(>.tutorial-page) .page-head { margin-bottom: 4px }
  .battle-hub:has(>.tutorial-page) .page-head small { display: none }
  .battle-hub:has(>.tutorial-page) .page-head h1 { margin: 0; font-size: 20px }
  .battle-hub:has(>.tutorial-page) .mode-tabs { margin-block: 4px 7px }
  .battle-hub:has(>.tutorial-page) .mode-tabs button { min-height: 48px; padding-block: 4px!important }
}
@media(max-width: 700px) and (max-height: 620px) {
  .battle-hub:has(>.tutorial-page) .page-head small { display:none }
  .battle-hub:has(>.tutorial-page) .page-head { margin-bottom: 6px }
  .battle-hub:has(>.tutorial-page) .mode-tabs { margin-block: 6px 8px }
  .battle-hub:has(>.tutorial-page) .mode-tabs button { min-height: 48px }
}
.battle-hub>.tutorial-page.embedded{box-sizing:border-box;padding:0;background:linear-gradient(115deg,#14242cee,#0b151ceb 70%)}
.room-stage .team-deck-conflict{margin:12px 0 0;padding:10px 14px;border-left:3px solid #d56d63;background:#301918;color:#ffcbc0;line-height:1.55;overflow-wrap:anywhere}
.faction-reset-warning{display:block;padding:14px;border:1px solid #d56d63;background:#30191b;color:#ffb6a9;font-weight:800;line-height:1.7}.ranked-rules-modal>footer{flex-wrap:wrap;gap:12px}

.public-match-head{display:flex;align-items:flex-start;justify-content:space-between;gap:16px}.public-match-head h2{margin:4px 0}.ranked-rules-button{min-height:44px;padding:6px 2px;border:0;border-bottom:1px solid #e1c759;background:transparent;color:#f0d46d;font-weight:900}
.mode-tabs{gap:9px;border:0!important;background:transparent!important}.mode-tabs button{min-width:0;white-space:nowrap;position:relative;isolation:isolate;display:flex;min-height:112px;align-items:flex-start;justify-content:flex-end;flex-direction:column;overflow:hidden;padding:16px!important;border:1px solid #34424b!important;background:#0a1117!important;color:#f4f1e8!important;text-align:left;transition:border-color .25s ease,box-shadow .25s ease,transform .25s ease}.mode-tab-art{position:absolute;z-index:-2;inset:0;filter:grayscale(1) brightness(.42) contrast(.9);transition:filter .25s ease,transform .35s ease}.mode-tab-art img{display:block;width:100%;height:100%;object-fit:cover;object-position:center}.mode-tabs button::after{content:'';position:absolute;z-index:-1;inset:0;background:linear-gradient(0deg,rgba(3,7,10,.94),rgba(3,7,10,.08) 78%)}.mode-tabs button small,.mode-tabs button b{position:relative;z-index:1}.mode-tabs button small{color:#d2d7d7;font:800 9px/1.2 'Microsoft YaHei','微软雅黑',sans-serif;letter-spacing:.13em}.mode-tabs button b{display:block;line-height:1.3;margin-top:5px;color:#fff;font-size:17px}.mode-tabs button.active{border-color:#d9bd65!important;box-shadow:inset 0 -3px 0 #d9bd65,0 12px 28px -18px rgba(217,189,101,.72)}.mode-tabs button.active .mode-tab-art{filter:none}.mode-tabs button:hover,.mode-tabs button:focus-visible{border-color:#e4ca77!important;transform:translateY(-1px)}.mode-tabs button:not(.active):hover .mode-tab-art,.mode-tabs button:not(.active):focus-visible .mode-tab-art{filter:grayscale(1) brightness(.58) contrast(.95);transform:scale(1.04)}.mode-tabs button.active:hover .mode-tab-art,.mode-tabs button.active:focus-visible .mode-tab-art{filter:brightness(1.06) saturate(1.04);transform:scale(1.04)}.mode-tabs button:focus-visible{outline:2px solid #55cbd2;outline-offset:2px}
.ranked-rules-backdrop{position:fixed;z-index:4000;inset:0;display:grid;place-items:center;padding:20px;background:rgba(0,0,0,.68)}.ranked-rules-modal{box-sizing:border-box;display:grid;grid-template-rows:auto minmax(0,1fr) auto;width:min(760px,calc(100vw - 40px));max-height:min(820px,calc(100vh - 40px));overflow:hidden;border:1px solid #9b8438;background:#0d151d;color:#eef1ed;box-shadow:0 24px 80px #000}.ranked-rules-modal>header{display:flex;align-items:flex-start;justify-content:space-between;padding:20px 22px;border-bottom:1px solid #34414a}.ranked-rules-modal header small{color:#58c6cd;font:900 14px monospace;letter-spacing:.16em}.ranked-rules-modal header h2{margin:5px 0 2px}.ranked-rules-modal header p{margin:0;color:#d5ba59}.ranked-rules-modal header button{border:0;background:transparent;color:#b9c1c4;font-size:28px}.ranked-rules-scroll{display:grid;min-height:0;align-content:start;gap:12px;overflow-x:hidden;overflow-y:scroll;padding:18px 22px}.ranked-rules-scroll article{padding:14px;border:1px solid #2c3943;background:#101b25}.ranked-rules-scroll h3{margin:0 0 8px;color:#e7ce72}.ranked-rules-scroll p{margin:0;color:#b5c0c4;line-height:1.75}.rules-faction{display:grid;gap:6px;margin-top:10px;padding:10px;border-left:3px solid #7b63dd;background:#0b1219}.rules-faction span,.rules-faction small{color:#9caaaf;line-height:1.6}.ranked-rules-modal>footer{display:flex;justify-content:flex-end;padding:14px 22px;border-top:1px solid #34414a}.ranked-rules-modal>footer button{padding:10px 24px;border:1px solid #ddc15a;background:#332a12;color:#f0d879;font-weight:900}
.season-card-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(132px,100%),1fr));gap:10px;margin-top:12px}.season-card-grid button{box-sizing:border-box;display:grid;min-width:0;gap:6px;padding:8px;overflow:hidden;border:1px solid #3b4a55;background:#0a1118;color:#eef1ed;text-align:left;cursor:pointer}.season-card-grid .l12-card-image{display:block;width:100%;aspect-ratio:5/7;min-width:0;background:#05090c}.season-card-grid b,.season-card-grid small,.season-card-grid span{min-width:0;overflow-wrap:anywhere}.season-card-grid b{font-size:13px}.season-card-grid small{color:#91a0a6}.season-card-grid span{color:#d9c56f;font-size:12px;line-height:1.45}.season-card-grid button:focus-visible{outline:2px solid #58c6cd;outline-offset:2px}
.battle-hub{width:min(980px,calc(100% - 40px));min-height:100%;margin:0 auto;padding:34px 0 60px;font-family:'Microsoft YaHei','微软雅黑',sans-serif}.page-head{display:flex;align-items:flex-start;justify-content:space-between;margin-bottom:22px}.page-head small,.panel>small,.panel header small{color:#50c4cc;font:900 14px monospace;letter-spacing:.2em}.page-head h1{margin:5px 0;font-size:30px}.page-head p,.mode-panel>p{margin:0;color:#7c8990;font-size:14px;line-height:1.7}.server-state{display:flex;align-items:center;gap:8px;color:#7b858a;font-size:14px;font-weight:900}.server-state i{width:8px;height:8px;border-radius:50%;background:#687177}.server-state.online i{background:#54c695;box-shadow:0 0 8px #54c695}.panel{border:1px solid rgba(235,230,216,.17);background:#101821;box-shadow:0 18px 50px rgba(0,0,0,.18)}.current-deck{display:grid;grid-template-columns:58px 1fr auto;align-items:center;gap:16px;padding:18px}.deck-thumb{display:grid;width:52px;height:70px;place-items:center;border:1px solid #d2b76f;background:linear-gradient(145deg,#6e1825,#13252a);font-size:20px;font-weight:900}.current-deck small,.current-deck b,.current-deck span{display:block}.current-deck small{color:#728089;font-size:14px}.current-deck b{margin:4px 0;font-size:17px}.current-deck span{color:#7f8b91;font-size:14px}.current-deck-actions{text-align:right}.current-deck-actions span.invalid,.room-current-deck span.invalid{color:#ef9ca4}.current-deck-actions button,.room-current-deck button{margin-top:7px;padding:8px 11px;border:1px solid #d5b862;background:#151b1d;color:#ead083;font-size:14px;font-weight:900}.mode-tabs{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));margin:18px 0;border:1px solid rgba(235,230,216,.17);background:#0b1117}.mode-tabs button{padding:14px;border:0;background:transparent;color:#738089;font-weight:900}.mode-tabs button.active{background:linear-gradient(135deg,#8b1c2a,#ad2d38);color:#fff}.mode-panel{padding:28px}.mode-panel h2{margin:6px 0 8px;font-size:23px}.mode-panel>p{max-width:650px}.mode-panel label{display:block;margin:20px 0 12px;color:#aab2b4;font-size:14px;font-weight:900}.mode-panel input,.mode-panel select{width:100%;padding:12px;border:1px solid #45535c;background:#080e14;color:#fff;outline:none}.mode-panel input:focus,.mode-panel select:focus{border-color:#50c4cc}.primary{font-weight:900}.primary:not(.match-start){border-color:#e2c473!important;background:#e2c473!important;color:#0a0d0f!important}.mode-panel>button.primary{min-width:220px;margin-top:22px;padding:13px;border:1px solid}.match-options{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin-top:20px}.match-options button{padding:15px;border:1px solid #3e4a52;background:#0b1117;color:#7b868b}.join-row{display:grid;grid-template-columns:1fr auto 1fr auto;align-items:center;gap:9px}.join-row button{height:42px;padding:0 18px;border:1px solid #52606a;background:#121c24;color:#fff}.join-row span{color:#68757c;font-size:14px}.room-settings{display:grid;grid-template-columns:1fr 1fr;gap:12px;margin-top:18px}.room-settings>div{padding:14px;border:1px solid #354149;background:#0b1218}.room-settings b{display:block;margin-bottom:8px;font-size:14px}.room-stage{padding:26px}.room-stage>header{display:flex;align-items:center;justify-content:space-between}.room-stage h2{margin:4px 0}.room-stage code{padding:9px 12px;border:1px solid #d9bc6d;color:#f0d889;font-size:17px;letter-spacing:.16em}.versus{position:relative;display:grid;grid-template-columns:1fr 1fr;gap:60px;margin:24px 0}.versus article{display:flex;min-height:150px;flex-direction:column;align-items:center;justify-content:center;border:1px solid #37434a;background:#0a1117}.versus article.empty{opacity:.55}.versus span{color:#66747c;font:900 14px monospace;letter-spacing:.15em}.versus article>b{margin:10px 0 4px;font-size:20px}.versus p{margin:0;color:#78858b;font-size:14px}.versus em{margin-top:12px;color:#d9bb68;font-size:14px;font-style:normal;font-weight:900}.versus>strong{position:absolute;left:50%;top:50%;transform:translate(-50%,-50%);color:#a52b38}.room-current-deck{display:grid;grid-template-columns:minmax(0,1fr) auto;align-items:center;gap:14px;padding:12px;border:1px solid #39464e;background:#0a1117}.room-current-deck :deep(.deck-profile){border:0;background:transparent}.room-current-deck>div{text-align:right}.room-current-deck span{display:block;color:#7f8b91;font-size:14px}.room-current-deck>p{color:#87939a;font-size:14px}.room-stage footer{display:flex;align-items:center;justify-content:space-between;margin-top:20px}.room-stage footer a{color:#55c4ca;font-size:14px;text-decoration:none}.room-stage footer button{min-width:220px;padding:12px;border:1px solid}.battle-notice{padding:11px;border-left:3px solid #a52b38;background:#211016;color:#e6a8ad;font-size:14px}
.match-action-stack{display:grid;gap:12px;margin-top:18px;padding:14px;border:1px solid #34424b;background:#0b1218}.match-action-stack .match-options{margin:0}.match-action-stack>.primary,.match-action-stack>.cancel-match{width:100%;min-height:48px;margin:0;padding:12px;border:1px solid}.friendly-entry-grid{display:grid;grid-template-columns:minmax(210px,.78fr) minmax(0,1.22fr);gap:12px;margin-top:18px}.friendly-entry-card{display:grid;align-content:start;gap:9px;padding:16px;border:1px solid #35434d;background:#0a1117}.friendly-entry-card small{color:#50c4cc;font:900 11px/1.2 'Microsoft YaHei','微软雅黑',sans-serif;letter-spacing:.14em}.friendly-entry-card h3,.friendly-entry-card p{margin:0}.friendly-entry-card h3{font-size:17px}.friendly-entry-card p{min-height:42px;color:#89969c;font-size:13px;line-height:1.6}.friendly-entry-card>button{min-height:46px;border:1px solid #52606a;background:#121c24;color:#fff;font-weight:900}.friendly-entry-card input{box-sizing:border-box}.friendly-entry-card .join-actions{margin-top:auto}.friendly-entry-card .join-actions button{min-height:44px;flex:1;border:1px solid #52606a;background:#121c24;color:#fff;font-weight:900}.room-settings-block{margin-top:14px;padding:14px;border:1px solid #34424b;background:#0b1218}.room-settings-block>header{display:flex;align-items:center;justify-content:space-between;gap:12px}.room-settings-block>header span{color:#78868d;font-size:13px}.room-settings-block .room-settings{margin-top:12px}.deck-selection-block{box-sizing:border-box;display:grid;grid-template-columns:minmax(140px,.55fr) minmax(320px,1fr);align-items:center;gap:22px;width:100%;margin:24px 0 0;padding:20px 0 0;border:0;border-top:1px solid #394851;background:transparent}.deck-selection-block>header{display:grid;align-content:center;gap:0;margin:0}.deck-selection-block>header div{display:grid;gap:3px}.deck-selection-block>header small{color:#50c4cc;font:900 10px/1.2 'Microsoft YaHei','微软雅黑',sans-serif;letter-spacing:.15em}.deck-selection-block>header b{font-size:16px}.deck-selection-block>header span{margin-top:8px;color:#aab5b9;font-size:13px;line-height:1.55;text-align:left}.deck-selection-block>header span.invalid{color:#ef9ca4}.deck-selection-trigger{display:block;width:100%;max-width:520px;justify-self:end;padding:0;border:0;background:transparent;color:#f4f1e8;text-align:left;cursor:pointer}.deck-selection-trigger:focus-visible{outline:2px solid #55cbd2;outline-offset:4px}.deck-selection-trigger:disabled{cursor:not-allowed;opacity:.66}.deck-selection-trigger :deep(.deck-cover){width:100%}.deck-selection-hint{display:block;padding:7px 2px 0;border:0;background:transparent;color:#9fadb2;font-size:12px;text-align:right}.deck-selection-trigger:not(:disabled):hover .deck-selection-hint,.deck-selection-trigger:focus-visible .deck-selection-hint{color:#fff}.deck-selection-block--room{margin-top:18px}
@media(max-width:700px){.battle-hub{width:auto;padding:20px 12px 50px}.page-head{gap:12px}.page-head h1{font-size:25px}.current-deck{grid-template-columns:1fr}.current-deck-actions{text-align:left}.mode-panel{padding:20px}.join-row{grid-template-columns:1fr}.join-row span{text-align:center}.room-settings,.match-options,.versus,.room-current-deck{grid-template-columns:1fr}.room-current-deck>div{text-align:left}.versus{gap:10px}.versus>strong{display:none}.room-stage footer{align-items:stretch;flex-direction:column;gap:12px}.room-stage footer button{width:100%}}
@media(max-width:700px){.friendly-entry-grid{grid-template-columns:1fr}.friendly-entry-card p{min-height:0}.deck-selection-block{grid-template-columns:1fr;gap:10px;margin-top:18px;padding-top:16px}.deck-selection-trigger{max-width:none;justify-self:stretch}.deck-selection-hint{text-align:left}.room-settings-block>header{align-items:flex-start;flex-direction:column;gap:4px}.mode-tabs{gap:6px}.mode-tabs button{min-height:88px;padding:10px!important}.mode-tabs button small{display:none}.mode-tabs button b{font-size:14px}}
.join-actions{display:flex;gap:6px}.join-actions .spectate-button{border-color:#4faeb5;color:#80dce2}
.room-code{display:flex;align-items:stretch;gap:7px}.room-code code{display:grid;place-items:center}.room-code button{padding:0 12px;border:1px solid #6d765f;background:#17201c;color:#f4e9bc;font-size:14px;font-weight:900;white-space:nowrap}.room-code button:hover{border-color:#e0c16d;background:#2a2718;color:#fff}
@media(max-width:700px){.join-actions{display:grid;grid-template-columns:1fr 1fr}}
.leave-room{border-color:#7b4147!important;background:#211116!important;color:#e7aeb3!important;font-weight:900}
.account-identity{display:grid;grid-template-columns:auto 1fr auto;align-items:center;gap:12px;margin:18px 0;padding:12px 14px;border:1px solid #3e4b53;background:#0a1117}.account-identity span{color:#75838a;font-size:14px;font-weight:900}.account-identity b{font-size:14px}.account-identity a{color:#55c4ca;font-size:14px;font-weight:900;text-decoration:none}.account-identity.missing{border-color:#7b4147}.account-identity.missing b{color:#dda6ab}
.player-online{margin-top:8px;color:#b76570;font-size:14px;font-style:normal;font-weight:900}.player-online.online{color:#58c99a}.room-rule-summary{display:flex;align-items:center;gap:8px;margin:-8px 0 18px;padding:11px 14px;border:1px solid #354149;background:#0a1117}.room-rule-summary b{margin-right:6px;color:#e4c675;font-size:14px}.room-rule-summary span{padding:4px 7px;background:#17212a;color:#aab4b8;font-size:14px;font-weight:900}
@media(max-width:700px){.room-rule-summary{align-items:stretch;flex-direction:column}.room-rule-summary span{text-align:center}}
.room-decks button{display:grid;grid-template-columns:38px 1fr;align-items:center;gap:8px;padding:8px}.room-decks button>img{width:38px;height:38px;object-fit:cover;border:1px solid #596269;border-radius:2px}.room-decks button>span,.room-decks button b,.room-decks button small{display:block}.room-decks button small{margin-top:4px;color:#77848a;font-size:14px}
.maintenance-banner,.policy-warning{display:flex;align-items:center;gap:12px;margin-bottom:16px;padding:13px 16px;border:1px solid #9a7135;background:#2a1e0e;color:#f0d695;font-size:14px}.maintenance-banner{flex-wrap:wrap}.maintenance-banner strong{color:#fff0b3;font:900 14px monospace;white-space:nowrap}.maintenance-banner span{min-width:0;flex:1 1 260px}.maintenance-banner span,.policy-warning span{color:#c8b98f}.maintenance-banner.active{border-color:#a54a52;background:#2b1217}.policy-warning{border-color:#6b4c52;background:#221217;color:#e1b2b8}.join-row button:disabled,.room-settings select:disabled{cursor:not-allowed;opacity:.45}
.current-deck{grid-template-columns:minmax(0,1fr) auto}.current-deck :deep(.deck-profile){border:0;background:transparent;padding:0}.room-decks button{display:block;padding:0}.room-decks button :deep(.deck-profile){width:100%;border:0;background:transparent}.room-decks button.active :deep(.deck-profile){background:#202017}
.long-term-announcements{display:grid;gap:7px;margin:0 0 12px}.long-term-announcements article{display:grid;grid-template-columns:auto minmax(0,1fr);align-items:start;gap:10px;padding:11px 13px;border:1px solid #705f34;border-left:4px solid #d6b85e;background:#18160f;color:#d8ddd9}.long-term-announcements b{color:#f0d477;font-size:14px;white-space:nowrap}.long-term-announcements span{white-space:pre-wrap;font-size:14px;line-height:1.65}
.room-rule-editor{margin:0 0 18px;padding:14px;border:1px solid #695b36;background:#11140f}.room-rule-editor>header{display:flex;align-items:center;justify-content:space-between}.room-rule-editor>header span{color:#877d62;font-size:14px}.room-rule-editor>.room-settings{margin-top:12px}.room-rule-editor>button{display:block;margin:12px 0 0 auto;padding:9px 18px;border:1px solid #d7bb69;background:#d7bb69;color:#111;font-weight:900}
@media(max-width:700px){.current-deck{grid-template-columns:1fr}}
.match-options button.active{border-color:#d8ba65;background:#2a2414;color:#f4db90}.faction-totals{display:grid;grid-template-columns:repeat(3,1fr);gap:8px;margin:18px 0}.faction-totals--overview{margin:-1px 12px 18px;padding:12px;border:1px solid rgba(235,230,216,.17);background:#101821}.faction-totals article{padding:12px;border:1px solid var(--accent);background:#0a1117}.faction-totals b,.faction-totals span{display:block}.faction-totals span{margin-top:5px;color:#d8c77f;font-size:14px}.faction-select{margin:14px 0;padding:14px;border:1px solid #45535c;background:#0a1117}.faction-select>b,.faction-select>span{display:block}.faction-select>span{margin:5px 0;color:#89969b;font-size:14px}.faction-select>div{display:flex;gap:8px;margin-top:10px}.faction-select button,.cancel-match{padding:9px 14px;border:1px solid #887239;background:#211d10;color:#f0d582}.cancel-match{min-width:220px;margin-top:22px}
.match-found-stage{display:grid;min-height:260px;place-items:center;padding:36px;text-align:center}.match-found-stage small{color:#50c4cc;font:900 14px monospace;letter-spacing:.2em}.match-found-stage h2{margin:4px 0 0;font-size:30px}.match-found-stage p{margin:0;color:#9aa5aa;font-size:14px}.match-found-stage code{padding:8px 12px;border:1px solid #d9bc6d;color:#f0d889;letter-spacing:.18em}
.ranked-rules-modal{grid-template-rows:auto minmax(0,1fr) auto;height:min(820px,92vh);min-height:0}
.ranked-rules-scroll{min-height:0;align-content:start;overflow-x:hidden;overflow-y:scroll;overscroll-behavior:contain;scrollbar-gutter:stable}
@media(max-width:520px){.ranked-rules-backdrop{padding:10px}.ranked-rules-modal{width:calc(100vw - 20px);max-height:calc(100vh - 20px)}.ranked-rules-modal>header,.ranked-rules-modal>footer{padding:13px 14px}.ranked-rules-scroll{padding:12px}.ranked-rules-scroll article{padding:11px}}
@media(max-width:520px){.battle-hub{padding:14px 10px 34px}.page-head{gap:7px;margin-bottom:13px}.page-head small,.panel>small,.panel header small,.match-found-stage small{font-size:10px;letter-spacing:.13em}.page-head h1{margin:3px 0;font-size:24px}.page-head p,.mode-panel>p,.server-state,.current-deck small,.current-deck span,.mode-panel label,.join-row span,.room-current-deck span,.room-current-deck>p,.battle-notice,.account-identity span,.account-identity b,.account-identity a,.player-online,.room-rule-summary b,.room-rule-summary span,.maintenance-banner,.policy-warning,.maintenance-banner strong,.long-term-announcements b,.long-term-announcements span,.room-rule-editor>header span{font-size:12px}.panel{box-shadow:0 10px 28px rgba(0,0,0,.16)}.current-deck{gap:8px;padding:11px}.deck-thumb{width:42px;height:56px;font-size:16px}.current-deck b{margin:2px 0;font-size:14px}.current-deck-actions button,.room-current-deck button,.room-code button{min-height:44px;margin-top:5px;padding:7px 9px;font-size:12px}.mode-tabs{margin:12px 0}.mode-tabs button{min-height:44px;padding:8px;font-size:12px}.mode-panel{padding:14px}.mode-panel h2{margin:3px 0 5px;font-size:18px}.mode-panel label{margin:13px 0 7px}.mode-panel input,.mode-panel select{min-height:44px;padding:8px;font-size:12px}.mode-panel>button.primary,.cancel-match{min-width:0;min-height:44px;margin-top:14px;padding:9px;font-size:13px}.match-options{gap:7px;margin-top:13px}.match-options button{min-height:44px;padding:8px;font-size:12px}.join-row{gap:7px}.join-row button{height:40px;padding:0 11px;font-size:12px}.room-settings{gap:8px;margin-top:12px}.room-settings>div{padding:10px}.room-settings b{margin-bottom:5px;font-size:12px}.room-stage{padding:14px}.room-stage h2{font-size:18px}.room-stage code{padding:7px 8px;font-size:13px}.versus{margin:14px 0}.versus article{min-height:104px}.versus span{font-size:10px}.versus article>b{margin:6px 0 2px;font-size:15px}.versus p,.versus em{font-size:12px}.room-stage footer{margin-top:14px}.room-stage footer a{font-size:12px}.room-stage footer button{min-width:0;min-height:44px;padding:9px;font-size:13px}.account-identity{gap:7px;margin:12px 0;padding:9px}.room-rule-summary{gap:5px;margin:-3px 0 12px;padding:8px}.faction-totals{gap:5px;margin:12px 0}.faction-totals article,.faction-totals--overview{padding:8px}.faction-totals span,.faction-select>span{font-size:12px}.faction-select{margin:10px 0;padding:10px}.faction-select>div{flex-wrap:wrap;margin-top:7px}.faction-select button{min-height:44px;padding:7px 9px;font-size:12px}.match-found-stage{min-height:190px;padding:20px}.match-found-stage h2{font-size:23px}.match-found-stage p{font-size:12px}.ranked-rules-modal>header{padding:11px 12px}.ranked-rules-modal header small{font-size:10px}.ranked-rules-modal header h2{font-size:18px}.ranked-rules-modal header p,.ranked-rules-scroll p{font-size:12px}.ranked-rules-scroll{padding:10px}.ranked-rules-scroll article{padding:9px}.ranked-rules-scroll h3{font-size:14px}.ranked-rules-modal>footer{padding:10px 12px}.ranked-rules-modal>footer button{min-height:44px;padding:8px 16px;font-size:12px}}
@media(max-width:700px){.public-match-head{align-items:center}.public-match-head>div{min-width:0}.ranked-rules-button{flex:0 0 auto;font-size:12px}.page-head small,.panel>small,.panel header small{font-size:var(--l12-site-eyebrow,10.5px);letter-spacing:.13em}}
/* A banner is a 12:5 card, not a full-row 104px strip. Wrap its actions by available host width. */
.current-deck,.room-current-deck{display:flex;flex-wrap:wrap;align-items:center}
.current-deck> :deep(.deck-cover),.room-current-deck> :deep(.deck-cover){flex:1 1 280px;max-width:420px;min-width:0;text-align:left}
.current-deck-actions,.room-current-deck>div:not(.deck-cover){flex:1 1 160px;min-width:0}
.ranked-broadcast-history{margin-top:24px;padding-top:20px;border-top:1px solid #34444e;min-width:0}
.ranked-broadcast-history>header{display:flex;align-items:center;justify-content:space-between;gap:12px;margin:0 0 10px}
.ranked-broadcast-history h3{margin:0;color:#dfc16d;font-size:15px;line-height:1.5}
.ranked-broadcast-history>header>span{color:#8c9ba2;font-size:12px;white-space:nowrap}
.ranked-broadcast-history ol{list-style:none;margin:0;padding:0}
.ranked-broadcast-history li{display:grid;grid-template-columns:84px max-content minmax(0,1fr);align-items:baseline;gap:12px;padding:16px 0;border-bottom:1px solid #26343c}
.ranked-broadcast-history li:last-child{border-bottom:0;padding-bottom:0}
.ranked-broadcast-history time{color:#819199;font-size:12px;line-height:1.7;font-variant-numeric:tabular-nums}
.ranked-broadcast-history .broadcast-kind{align-self:start;margin-top:1px;padding:0 3px;border:1px solid #5d5331;background:#29261b;color:#c9b46e;text-align:center;font-size:11px;line-height:1.65}
.ranked-broadcast-history li>p{min-width:0;margin:0;color:#d5dddf;white-space:pre-wrap;overflow-wrap:anywhere;font-size:13px;line-height:1.7}
.ranked-broadcast-history .broadcast-state{display:flex;align-items:center;justify-content:space-between;gap:12px;margin:0;padding:12px 0 0;color:#8c9ba2;font-size:13px}
.ranked-broadcast-history .broadcast-state--error{color:#e1b2bb}
.ranked-broadcast-history .broadcast-state>button{flex:0 0 auto;min-height:44px;padding:7px 14px;border:1px solid #887239;background:#211d10;color:#f0d582;font-size:12px}
@media(max-width:520px){.ranked-broadcast-history{margin-top:18px;padding-top:16px}.ranked-broadcast-history li{grid-template-columns:74px max-content minmax(0,1fr);gap:8px;padding:14px 0}.ranked-broadcast-history time{font-size:11px}.ranked-broadcast-history li>p,.ranked-broadcast-history .broadcast-state{font-size:12px}}

/* Keep match actions above the seasonal totals and the shared 12:5 deck cover. */
.battle-hub:not(.matchmaking-only){padding-block:18px 32px}
.battle-hub .page-head{margin-bottom:12px}
.page-head h1{font-size:clamp(23px,2.1vw,31px);margin:3px 0}
.page-head p,.public-match-head small,.deck-selection-block--match>header small{display:none}
.mode-tabs{margin:10px 0 14px}
.mode-tabs button.active{box-shadow:inset 0 -3px #63d1d6}
.public-match{container-type:inline-size;padding:14px 22px 18px;background:linear-gradient(155deg,#203039de,#0a141cee);border:0;border-top:1px solid #485961}
.public-match-head{align-items:center;min-height:72px}
.match-identity,.ranked-actions{display:flex;align-items:center;gap:12px}
.match-identity,.match-summary{min-width:0}
.match-summary{display:flex;flex-wrap:wrap;align-items:baseline;gap:4px 12px;overflow-wrap:anywhere}
.rank-emblem{flex:none;object-fit:contain;filter:drop-shadow(0 2px 1px #0006)}
.public-match-head h2{width:100%;font-size:22px;margin:0}
.public-match .season-name{color:#bdcdd2;font-size:14px}
.public-match .ranked-profile{display:contents}
.public-match .ranked-profile b,.faction-totals--overview b{
  color:var(--accent,#eee);
  color:color-mix(in srgb,var(--accent,#eee) 55%,white);
  color:oklch(from var(--accent,#eee) max(l,.78) c h);
}
.public-match .ranked-profile span{font-size:14px;color:#f0d88d;font-variant-numeric:tabular-nums}
.ranked-actions{flex:none;gap:16px}
.ranked-actions button{min-height:44px;padding:0 2px;border:0;background:none;color:#c7d7dc;font-weight:700}
.ranked-actions button:hover{color:#fff}
.faction-mark{display:inline-block;flex:none;width:30px;height:28px;mask:center / contain no-repeat;background:var(--accent)}
.faction-select>div>button{display:inline-flex;align-items:center;gap:5px;min-height:44px}
.faction-select .faction-mark{width:22px;height:22px}
.public-match .match-action-stack{grid-template-columns:minmax(0,1.6fr) minmax(155px,1fr);align-items:stretch;gap:10px;margin:10px 0 0;padding:0;border:0;background:none}
.match-action-stack .match-options{grid-template-columns:repeat(2,minmax(0,1fr));gap:2px;border-bottom:1px solid #42535b}
.match-options button{min-height:44px;padding:8px 4px;border:0;background:transparent;color:#b1c0c6}
.match-options button:hover{color:#fff}
.match-action-stack>.primary{
  position:relative;border:0;letter-spacing:.06em;
}
.match-action-stack>.primary::before,.match-action-stack>.primary::after{
  content:'';position:absolute;top:50%;left:4%;width:9%;height:20px;transform:translateY(-50%);
  background:url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 40 20' fill='none' stroke='%235c3914'%3E%3Cpath d='M0 10H31L35 6L39 10L35 14L31 10M0 7H10L15 10L10 13H0'/%3E%3C/svg%3E") center/contain no-repeat;
  filter:drop-shadow(0 1px #fff2bd94);opacity:.64;pointer-events:none
}
.match-action-stack>.primary::after{left:auto;right:4%;transform:translateY(-50%) scaleX(-1)}
.match-action-stack>.primary:disabled{filter:grayscale(.5);opacity:.55}
@media(hover:hover){.match-action-stack>.primary:enabled:hover{filter:brightness(1.06)}}
.match-action-stack>.primary:enabled:active{box-shadow:inset 0 1px 3px #75430fb3;filter:brightness(.96)}
@media(prefers-reduced-motion:no-preference){
  .match-action-stack>.primary{transition:transform 90ms,box-shadow 140ms,filter 140ms}
  .match-action-stack>.primary:enabled:active{transform:translateY(1px)}
}
.public-match button:focus-visible{outline:2px solid #78e5e8;outline-offset:2px}
.faction-totals--overview{grid-template-columns:auto repeat(3,minmax(0,1fr));align-items:center;gap:0;margin:12px 0 0;padding:10px 0;border:0;border-top:1px solid #394851;background:none}
.faction-totals--overview h3{margin:0;font-size:14px;color:#c5d3d9}
.faction-totals--overview article{display:flex;align-items:center;justify-content:center;gap:8px;min-width:0;padding:0 5px;border:0;background:none;overflow-wrap:anywhere}
.faction-totals--overview article+article{border-left:1px solid #394851}
.faction-totals--overview span{margin:0;color:#eef4f5;font-size:16px;font-weight:750;font-variant-numeric:tabular-nums}
.deck-selection-block--match{margin-top:8px;padding-top:12px}
.deck-selection-block--match .deck-selection-trigger{max-width:400px}
@media(max-width:700px){
  .battle-hub:not(.matchmaking-only){padding-block:12px 28px}
  .mode-tabs button{min-height:66px}
  .public-match{padding:10px}
  .deck-selection-block--match{margin:0;gap:6px}
  .deck-selection-block--match>header span{margin-top:3px}
  .deck-selection-block--match .deck-selection-trigger{max-width:none}
}
@media(prefers-reduced-motion:reduce){
  .mode-tabs button,.mode-tabs button .mode-tab-art{transition:none!important;transform:none!important}
}
@container (max-width:680px){
  .public-match-head{gap:6px;min-height:68px}
  .match-identity{gap:6px}
  .rank-emblem{width:clamp(40px,16cqw,56px);height:56px}
  .match-summary{gap:2px 6px;font-size:13px}
  .public-match-head h2{width:auto;font-size:18px}
  .public-match .season-name{font-size:12px}
  .public-match .ranked-profile{display:flex;gap:1px 8px;flex-wrap:wrap;width:100%;font-size:13px}
  .public-match .ranked-profile span{font-size:12px}
  .ranked-actions{flex-direction:column;gap:0}
  .ranked-actions button{min-height:36px;font-size:12px}
  .faction-select>div>button{padding:6px;gap:4px}
  .faction-mark{width:23px;height:22px}
  .public-match .match-action-stack{grid-template-columns:1fr;gap:7px}
  .faction-totals--overview{grid-template-columns:repeat(3,minmax(0,1fr));gap:6px 0}
  .faction-totals--overview h3{grid-column:1/-1;font-size:13px}
  .faction-totals--overview article{flex-wrap:wrap;gap:2px 4px;padding:0;font-size:13px}
  .faction-totals--overview span{width:100%;text-align:center;font-size:14px}
}
.watch-disclosure{margin:10px 0 0;color:#aebdc4;font-size:12px}
.battle-hub:has(>.mode-tabs){width:min(1116px,calc(100% - 40px))}
@media(max-height:825px) and (min-width:701px){
  .mode-tabs button{min-height:78px;padding-block:10px!important}
}
@media(max-width:700px){
  .battle-hub:has(>.mode-tabs){width:auto}
  .mode-tabs button{padding-inline:7px!important}
  .mode-tabs button b{margin:0;text-shadow:0 1px 5px #000}
}
@media(max-width:374px){.mode-tabs button{padding-inline:4px!important}.mode-tabs button b{font-size:13px}}
/* Keep lobby controls stationary when a one-shot announcement mounts or retires. */
.battle-hub:not(.matchmaking-only){position:relative;padding-top:36px}
.battle-hub>.ranked-ticker{position:absolute;inset:1px 0 auto}
</style>

<style scoped src="../browseControls.css"></style>

<style src="./battleLounge.css"></style>
