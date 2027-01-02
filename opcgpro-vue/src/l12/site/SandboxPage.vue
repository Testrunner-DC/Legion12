<script setup lang="ts">
import { openingKey } from '../openingChannel'
import { warmGameAssets } from '@/l12/gameEntryAssets'
import { computed, defineAsyncComponent, inject, onBeforeUnmount, onMounted, ref, unref, watch } from 'vue'
import { connect, createSandbox, createVariantSandbox, l12State } from '@/l12/net'
import { ensureOfficialPrebuiltDecks, deckErrorBelongsToCurrentAccount, loadSavedDecksState, loadDeckCatalog, loadPrivateDeckBody,
  loadSelectedDeckName, saveSelectedDeckName, initializeDeckCache, loadSavedDecks, hasSavedDeckSelection, validateDeck, type DeckCard, type L12DeckSelectionScope,
  type PrivateDeckSummary, type SavedL12Deck } from '@/l12/decks'
import { authState, platformState, publicTournamentApi } from '@/l12/platform'
import { useRoute } from 'vue-router'
import { takeLabTrial } from '../labTrial'
import { awardCopy, tournamentReport } from './tournamentReport'
import DeckCover from '@/l12/DeckCover.vue'
import SavedDeckSelector from '@/l12/SavedDeckSelector.vue'
import VariantModePicker from '@/l12/VariantModePicker.vue'
import VariantRoster from '@/l12/VariantRoster.vue'
import { useDirectorAccess } from '@/l12/directorAccess'
import { variantsOpen } from '@/l12/variantAccess'
import type { MatchVariant } from '@/l12/types'

type SandboxScope = Extract<L12DeckSelectionScope, 'sandbox-player' | 'sandbox-opponent'>
type SandboxDeckSelection = { id: string; revision: number; name: string; body: SavedL12Deck; summary?: PrivateDeckSummary }
type DeckSelectionCandidate = PrivateDeckSummary | SavedL12Deck
type VariantMode = 'standard' | MatchVariant
type VariantSide = 0 | 1
const VARIANT_SIDES: Record<MatchVariant, readonly VariantSide[]> = {
  fury: [0, 1],
  deity: [0, 1, 1],
  doubleDragon: [0, 0, 1, 1],
}

const StandardSample = import.meta.env.MODE === 'testrun'
  ? defineAsyncComponent(() => import('../tutorial/G01Entry.vue')) : null
const route = useRoute()
const { wide } = useDirectorAccess()
const trial = ref<SavedL12Deck | null>(null)
const labMode = computed(() => typeof route.query?.lab === 'string' && !!route.query.lab)
async function readAward() {
  const code = String(route.query?.award ?? '')
  const rank = Number(route.query?.rank)
  if (!code || code.length > 64 || ![1,2,3].includes(rank)) throw new Error('获奖牌库链接无效')
  const result = tournamentReport(await publicTournamentApi.getByCode(code))
  const list = result?.places.find(p => p.rank === rank)?.list
  if (!list) throw new Error('获奖牌库已撤回或不可用，请重新选择')
  return awardCopy(list, rank)
}
const cachedDecks = ref<Record<string, SavedL12Deck>>({})
const catalog = ref<DeckCard[]>([])
const playerDeckName = ref('')
const opponentDeckName = ref('')
const selectedDecks = ref<Record<SandboxScope, SandboxDeckSelection | null>>({ 'sandbox-player': null, 'sandbox-opponent': null })
const selectionMessages = ref<Record<SandboxScope, string>>({ 'sandbox-player': '', 'sandbox-opponent': '' })
const selectorTarget = ref<'sandbox-player' | 'sandbox-opponent' | null>(null)
const selectorConfirming = ref(false)
const selectorError = ref('')
const variantsEnabled = computed(() => !!unref(variantsOpen))
const isWide = computed(() => !!unref(wide))
const variantMode = ref<VariantMode>('standard')
const variantSeats = ref<Array<SandboxDeckSelection | null>>([null, null, null, null])
const variantSeatMessages = ref<string[]>(['', '', '', ''])
const variantSelectorSeat = ref<number | null>(null)
const variantSelectorConfirming = ref(false)
const variantSelectorError = ref('')
const variantRevision = ref(1)
const disasterMode = ref<'all' | 'random' | 'none' | 'custom'>('none')
const creating = ref(false)
const loadingDecks = ref(true)
const loadError = ref('')
const awaitingRoom = ref(false)
const requestError = ref('')
const busy = computed(() => creating.value || awaitingRoom.value)
let roomTimer: number | undefined
function stopWaiting() {
  window.clearTimeout(roomTimer)
  awaitingRoom.value = false
}
function submitSandbox(player: SavedL12Deck, opponent: SavedL12Deck, mode: typeof disasterMode.value) {
  awaitingRoom.value = true
  roomTimer = window.setTimeout(() => {
    stopWaiting()
    requestError.value = '暂未收到沙盒确认，请检查连接后重试。'
  }, 15000)
  try {
    createSandbox(player, opponent, mode)
  } catch (error) {
    stopWaiting()
    throw error
  }
}
function submitVariantSandbox(variantId: MatchVariant, seatDecks: SavedL12Deck[]) {
  awaitingRoom.value = true
  roomTimer = window.setTimeout(() => {
    stopWaiting()
    requestError.value = '暂未收到沙盒确认，请检查连接后重试。'
  }, 15000)
  try {
    createVariantSandbox(variantId, seatDecks)
  } catch (error) {
    stopWaiting()
    throw error
  }
}
watch(() => [l12State.notice, l12State.room, l12State.status] as const, ([notice, room, status]) => {
  if (awaitingRoom.value && (notice || room || status === 'offline')) stopWaiting()
}, { flush: 'sync' })
const canUseSandbox = computed(() => authState.verified && !!platformState.token && !!platformState.account?.id
  && !platformState.account.disabled && !platformState.account.deleted
  && !platformState.account.mustChangePassword && !platformState.account.mustChangeUsername)
const accessMessage = computed(() => {
  const account = platformState.account
  if (!account || !platformState.token) return '请先登录后使用测试沙盒。'
  if (account.disabled || account.deleted) return '当前账号无法使用测试沙盒。'
  if (account.mustChangePassword || account.mustChangeUsername) return '请先在“我的”完成账号信息修改。'
  return '请先登录并完成账号验证后使用测试沙盒。'
})
const variantEligibility = computed(() => variantsEnabled.value && canUseSandbox.value
  && !trial.value && !labMode.value && !route.query.award)
const activeVariant = computed<MatchVariant | null>(() => variantsEnabled.value && variantMode.value !== 'standard'
  ? variantMode.value : null)
const isVariantMode = computed(() => activeVariant.value !== null)
const variantSides = computed<VariantSide[]>(() => activeVariant.value ? [...VARIANT_SIDES[activeVariant.value]] : [])
const variantSeatsLayout = computed<number[]>(() => variantSides.value.map((_, index) => index))
const variantSeatCount = computed(() => variantSides.value.length)
const showVariantPicker = computed(() => variantEligibility.value)
const rosterVariant = computed<MatchVariant>(() => activeVariant.value ?? 'fury')
const guestDecks = computed(() => platformState.account?.id && platformState.token ? [] : Object.values(cachedDecks.value))
const playerDeck = computed(() => trial.value ?? selectedDecks.value['sandbox-player']?.body)
const opponentDeck = computed(() => selectedDecks.value['sandbox-opponent']?.body)
const byId = computed(() => new Map(catalog.value.map(card => [card.id, card])))
const variantPlayers = computed(() => {
  const count = variantSeatCount.value
  return Array.from({ length: count }, (_, playerIndex) => {
    const selection = variantSeats.value[playerIndex] ?? null
    const deck = selection?.body
    const card = deck ? byId.value.get(deck.masterId) : undefined
    return {
      playerIndex,
      name: playerIndex === 0 ? (platformState.account?.username || '测试账号') : `测试席位 ${playerIndex + 1}`,
      ready: !!deck,
      connected: true,
      masterName: card?.nameZh || deck?.name || '',
    }
  })
})
const opening = inject(openingKey, null)
watch(busy, pending => {
  if (!opening) return
  if (isVariantMode.value) {
    opening.sandbox = pending ? { you: 0, players: [] } : null
    return
  }
  const players = [playerDeck.value, opponentDeck.value].map((deck, playerIndex) => {
    const card = deck && byId.value.get(deck.masterId)
    if (!card || deck?.alternateArtSelections?.[card.id]) return null
    return { playerIndex, name: playerIndex ? '测试对手' : '你', faction: card.faction,
      master: { masterId: card.id, masterName: card.nameZh, masterImageUrl: card.imageUrl } }
  })
  const [mine, opponent] = players
  // Keep the pending action even if only the server can resolve the selected artwork.
  opening.sandbox = pending ? { you: 0, players: mine && opponent ? [mine, opponent] : [] } : null
}, { flush: 'sync' })
onBeforeUnmount(() => { if (opening) opening.sandbox = null })
const playerDeckError = computed(() => selectionMessages.value['sandbox-player']
  || (playerDeck.value ? (!catalog.value.length ? '正在加载沙盒构筑规则' : validateDeck(playerDeck.value, catalog.value)) : '请选择我方牌库'))
const opponentDeckError = computed(() => selectionMessages.value['sandbox-opponent']
  || (opponentDeck.value ? (!catalog.value.length ? '正在加载沙盒构筑规则' : validateDeck(opponentDeck.value, catalog.value)) : '请选择对手牌库'))
const variantDeckError = computed(() => {
  if (!isVariantMode.value) return ''
  for (let seat = 0; seat < variantSeatCount.value; seat++) {
    const selection = variantSeats.value[seat] ?? null
    if (!selection) return `请为第 ${seat + 1} 席选择牌库`
    const error = variantSeatError(seat)
    if (error) return `第 ${seat + 1} 席：${error}`
  }
  return ''
})
const hasDeckError = computed(() => isVariantMode.value
  ? !!variantDeckError.value
  : (!!playerDeckError.value || !!opponentDeckError.value))
const createDisabled = computed(() => {
  if (busy.value || l12State.pendingAction || loadingDecks.value || !!loadError.value || !canUseSandbox.value) return true
  if (isVariantMode.value) return !!variantDeckError.value || !isWide.value || !variantEligibility.value
  return !playerDeck.value || !opponentDeck.value || !!playerDeckError.value || !!opponentDeckError.value
})
const selectorCurrentName = computed(() => selectorTarget.value === 'sandbox-opponent'
  ? opponentDeckName.value : playerDeckName.value)
const selectorCurrent = computed(() => selectorTarget.value ? selectedDecks.value[selectorTarget.value] : null)
const variantSelectorCurrent = computed(() => variantSelectorSeat.value === null
  ? null : variantSeats.value[variantSelectorSeat.value] ?? null)
const variantSelectorCurrentName = computed(() => variantSelectorCurrent.value?.name || '')

let componentAlive = true
let identityEpoch = 0
let selectorActionEpoch = 0
let createActionEpoch = 0

function identityCurrent(epoch: number, accountId: string | undefined, token: string) {
  return componentAlive && identityEpoch === epoch && platformState.account?.id === accountId && platformState.token === token
}
function hasStoredSelection(scope: SandboxScope) {
  return hasSavedDeckSelection(scope)
}
function selectionCurrent(scope: SandboxScope, id: string, revision: number) {
  if (scope === 'sandbox-player' && trial.value) return id === (labMode.value ? 'lab' : 'award')
  const selection = selectedDecks.value[scope]
  return selection?.id === id && selection.revision === revision
}
function selectionCurrentVariant(seat: number, id: string, revision: number) {
  const selection = variantSeats.value[seat] ?? null
  return selection?.id === id && selection.revision === revision
}
function variantSeatDeck(seat: number) {
  return variantSeats.value[seat] ?? null
}
function variantSeatBody(seat: number) {
  return variantSeats.value[seat]?.body ?? null
}
function seatHasCity(seat: number) {
  return activeVariant.value === 'fury' || (activeVariant.value === 'deity' && seat === 0)
}
function variantSeatError(seat: number) {
  const message = variantSeatMessages.value[seat]
  if (message) return message
  const selection = variantSeats.value[seat] ?? null
  if (!selection) return '请选择牌库'
  if (!catalog.value.length) return '正在加载沙盒构筑规则'
  return validateDeck(selection.body, catalog.value, [], seatHasCity(seat))
}
function requestStatus(error: unknown) {
  return error && typeof error === 'object' && 'status' in error && typeof error.status === 'number' ? error.status : 0
}
function bodyFailureMessage(error: unknown, scope: SandboxScope, markSelection = true) {
  const status = requestStatus(error)
  if (status === 404) {
    const message = '牌库已不可用，请重新选择。'
    if (markSelection) selectionMessages.value[scope] = message
    return message
  }
  if (status === 409) {
    const message = '牌库已更新，请刷新目录并重新选择。'
    if (markSelection) selectionMessages.value[scope] = message
    return message
  }
  return error instanceof Error ? error.message : '牌库正文暂不可读取'
}
function variantBodyFailureMessage(error: unknown) {
  const status = requestStatus(error)
  if (status === 404) return '牌库已不可用，请重新选择。'
  if (status === 409) return '牌库已更新，请刷新目录并重新选择。'
  return error instanceof Error ? error.message : '牌库正文暂不可读取'
}

function hydrateScope(scope: SandboxScope) {
  // Fetching one side caches its body. Never infer the other side from the first cache entry.
  const stored = hasStoredSelection(scope)
  const name = stored ? loadSelectedDeckName(scope, cachedDecks.value) : ''
  const previous = selectedDecks.value[scope]
  const deck = name ? cachedDecks.value[name] : undefined
  if (scope === 'sandbox-player') playerDeckName.value = name
  else opponentDeckName.value = name
  selectedDecks.value[scope] = deck?.id && deck.revision
    ? { id: deck.id, revision: deck.revision, name: deck.name, body: deck }
    : null
  if (deck && previous?.id === deck.id && previous?.revision === deck.revision) return
  selectionMessages.value[scope] = !deck && stored
    ? '原牌库无法确认，请重新选择。'
    : ''
}

function refreshCacheView() {
  if (loadingDecks.value || !catalog.value.length) return
  const snapshot = loadSavedDecksState()
  cachedDecks.value = snapshot.status === 'unavailable' ? {} : snapshot.decks
  playerDeckName.value = ''; opponentDeckName.value = ''
  if (snapshot.status === 'unavailable') {
    selectedDecks.value['sandbox-player'] = null
    selectedDecks.value['sandbox-opponent'] = null
    loadError.value = snapshot.error.message
    return
  }
  loadError.value = ''
  try {
    // A cache notification must not replace the preview or silently fall back after an expired handoff.
    if (!trial.value && !(labMode.value && selectionMessages.value['sandbox-player'])) hydrateScope('sandbox-player')
    hydrateScope('sandbox-opponent')
  } catch (error) { loadError.value = error instanceof Error ? error.message : '牌库选择暂不可读取' }
}

async function initializeSandbox() {
  loadingDecks.value = true
  trial.value = null
  loadError.value = ''
  const epoch = identityEpoch
  const account = platformState.account?.id, token = platformState.token
  try {
    const [savedDecks] = await Promise.all([
      account && token ? initializeDeckCache().then(() => loadSavedDecks()) : ensureOfficialPrebuiltDecks(),
      loadDeckCatalog().then(cards => {
        if (identityCurrent(epoch, account, token)) catalog.value = cards
      }),
    ])
    if (!identityCurrent(epoch, account, token)) return
    cachedDecks.value = savedDecks
    hydrateScope('sandbox-player')
    hydrateScope('sandbox-opponent')
    if (labMode.value && canUseSandbox.value) {
      try {
        trial.value = takeLabTrial(String(route.query.lab), account || '', token)
        selectionMessages.value['sandbox-player'] = ''
      } catch (error) {
        selectionMessages.value['sandbox-player'] = error instanceof Error ? error.message : '请重新带入试配副本'
        selectedDecks.value['sandbox-player'] = null
        playerDeckName.value = ''
      }
    } else if (route.query?.award && canUseSandbox.value) {
      try {
        const copy = await readAward()
        if (!identityCurrent(epoch, account, token)) return
        trial.value = copy
        selectionMessages.value['sandbox-player'] = ''
      } catch (error) {
        if (!identityCurrent(epoch, account, token)) return
        selectionMessages.value['sandbox-player'] = error instanceof Error ? error.message : '读取获奖牌库失败'
        selectedDecks.value['sandbox-player'] = null
      }
    }
    if (platformState.account && platformState.token && l12State.status === 'offline') {
      try { await connect() } catch { /* 页面保留服务端提示。 */ }
    }
  } catch (error) {
    if (identityCurrent(epoch, account, token) && deckErrorBelongsToCurrentAccount(error))
      loadError.value = error instanceof Error ? error.message : '牌库暂不可读取'
  } finally {
    if (identityCurrent(epoch, account, token)) loadingDecks.value = false
  }
}

watch(() => [platformState.account?.id, platformState.token, route.query?.award, route.query?.rank, route.query?.lab] as const, () => {
  identityEpoch++
  selectorActionEpoch++
  createActionEpoch++
  cancelDeckSelection()
  resetVariantState()
  stopWaiting()
  creating.value = false
  requestError.value = ''
  cachedDecks.value = {}
  selectedDecks.value = { 'sandbox-player': null, 'sandbox-opponent': null }
  selectionMessages.value = { 'sandbox-player': '', 'sandbox-opponent': '' }
  playerDeckName.value = ''; opponentDeckName.value = ''
  void initializeSandbox()
}, { flush: 'sync' })

watch(canUseSandbox, allowed => {
  if (!allowed) {
    cancelDeckSelection()
    resetVariantState()
    stopWaiting()
    createActionEpoch++
    creating.value = false
  }
}, { flush: 'sync' })

onMounted(async () => {
  window.addEventListener('l12-deck-cache-changed', refreshCacheView)
  await initializeSandbox()
})

onBeforeUnmount(() => {
  window.removeEventListener('l12-deck-cache-changed', refreshCacheView)
  stopWaiting()
  componentAlive = false
  identityEpoch++
  selectorActionEpoch++
  createActionEpoch++
})

async function confirmDeckSelection(candidate: DeckSelectionCandidate) {
  const scope = selectorTarget.value
  if (!scope || selectorConfirming.value || creating.value) return
  const action = ++selectorActionEpoch
  const epoch = identityEpoch
  const accountId = platformState.account?.id
  const token = platformState.token
  const id = candidate.id
  const revision = candidate.revision
  const current = () => identityCurrent(epoch, accountId, token) && selectorActionEpoch === action
    && selectorTarget.value === scope && !creating.value
  selectorConfirming.value = true
  selectorError.value = ''
  try {
    if (!id || !revision) throw new Error('牌库缺少稳定身份或修订，请重新选择')
    const deck = 'counts' in candidate
      ? await loadPrivateDeckBody({ id, revision }, current)
      : candidate
    if (!current()) return
    if (deck.id !== id || deck.revision !== revision) throw new Error('服务器返回了不同的牌库身份或修订，请重新选择')
    const invalid = !catalog.value.length ? '正在加载沙盒构筑规则' : validateDeck(deck, catalog.value)
    if (invalid) { selectorError.value = invalid; return }
    await saveSelectedDeckName(scope, deck.name)
    if (!current()) return
    const nextCache = { ...cachedDecks.value }
    Object.keys(nextCache).filter(name => nextCache[name]?.id === deck.id).forEach(name => delete nextCache[name])
    nextCache[deck.name] = deck
    cachedDecks.value = nextCache
    if (scope === 'sandbox-player') trial.value = null
    selectedDecks.value[scope] = { id, revision, name: deck.name, body: deck,
      summary: 'counts' in candidate ? candidate : undefined }
    selectionMessages.value[scope] = ''
    if (scope === 'sandbox-player') playerDeckName.value = deck.name
    else opponentDeckName.value = deck.name
    selectorTarget.value = null
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error)) selectorError.value = bodyFailureMessage(error, scope, false)
  } finally {
    if (identityCurrent(epoch, accountId, token) && selectorActionEpoch === action) selectorConfirming.value = false
  }
}

function resetVariantState() {
  variantMode.value = 'standard'
  variantSeats.value = [null, null, null, null]
  variantSeatMessages.value = ['', '', '', '']
  variantSelectorSeat.value = null
  variantSelectorConfirming.value = false
  variantSelectorError.value = ''
  variantRevision.value++
}

function changeVariantMode(mode: VariantMode) {
  if (busy.value || mode === variantMode.value) return
  if (!variantsEnabled.value) return
  if (mode !== 'standard' && (!isWide.value || !variantEligibility.value || loadingDecks.value || !!loadError.value)) return
  variantMode.value = mode
  cancelDeckSelection()
  selectorError.value = ''
  requestError.value = ''
  if (mode !== 'standard') {
    variantRevision.value++
    if (disasterMode.value === 'custom') disasterMode.value = 'none'
  }
}

function openVariantDeckPicker(seat: number) {
  if (!canUseSandbox.value || busy.value || loadingDecks.value || loadError.value) return
  if (!isVariantMode.value || !isWide.value) return
  if (!Number.isInteger(seat) || seat < 0 || seat >= variantSeatCount.value) return
  cancelDeckSelection()
  requestError.value = ''
  variantSelectorError.value = ''
  variantSelectorSeat.value = seat
}

function cancelDeckSelection() {
  selectorActionEpoch++
  selectorConfirming.value = false
  selectorError.value = ''
  selectorTarget.value = null
  variantSelectorConfirming.value = false
  variantSelectorError.value = ''
  variantSelectorSeat.value = null
}

async function confirmVariantDeckSelection(candidate: DeckSelectionCandidate) {
  const seat = variantSelectorSeat.value
  if (seat === null || variantSelectorConfirming.value || creating.value) return
  const action = ++selectorActionEpoch
  const epoch = identityEpoch
  const accountId = platformState.account?.id
  const token = platformState.token
  const id = candidate.id
  const revision = candidate.revision
  const current = () => identityCurrent(epoch, accountId, token) && selectorActionEpoch === action
    && variantSelectorSeat.value === seat && !creating.value && isVariantMode.value
    && canUseSandbox.value && isWide.value && seat < variantSeatCount.value
  variantSelectorConfirming.value = true
  variantSelectorError.value = ''
  try {
    if (!id || !revision) throw new Error('牌库缺少稳定身份或修订，请重新选择')
    const deck = 'counts' in candidate
      ? await loadPrivateDeckBody({ id, revision }, current)
      : candidate
    if (!current()) return
    if (deck.id !== id || deck.revision !== revision) throw new Error('服务器返回了不同的牌库身份或修订，请重新选择')
    const invalid = !catalog.value.length ? '正在加载沙盒构筑规则' : validateDeck(deck, catalog.value, [], seatHasCity(seat))
    if (invalid) { variantSelectorError.value = invalid; return }
    const next = [...variantSeats.value]
    while (next.length <= seat) next.push(null)
    next[seat] = { id, revision, name: deck.name, body: deck,
      summary: 'counts' in candidate ? candidate : undefined }
    variantSeats.value = next
    const messages = [...variantSeatMessages.value]
    messages[seat] = ''
    variantSeatMessages.value = messages
    variantRevision.value++
    variantSelectorSeat.value = null
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error)) variantSelectorError.value = variantBodyFailureMessage(error)
  } finally {
    if (identityCurrent(epoch, accountId, token) && selectorActionEpoch === action) variantSelectorConfirming.value = false
  }
}

async function loadSelectionBody(scope: SandboxScope, id: string, revision: number, current: () => boolean,
    cacheAfter?: Promise<unknown>) {
  const selection = selectedDecks.value[scope]
  if (!selection || selection.id !== id || selection.revision !== revision)
    throw new Error('沙盒牌库选择已改变，请重新确认')
  const body = await loadPrivateDeckBody({ id, revision }, current, cacheAfter)
  if (!current()) return null
  if (body.id !== id || body.revision !== revision) throw new Error('服务器返回了不同的牌库身份或修订，请重新选择')
  const nextCache = { ...cachedDecks.value }
  Object.keys(nextCache).filter(name => nextCache[name]?.id === body.id).forEach(name => delete nextCache[name])
  nextCache[body.name] = body
  cachedDecks.value = nextCache
  selectedDecks.value[scope] = { ...selection, name: body.name, body }
  if (scope === 'sandbox-player') playerDeckName.value = body.name
  else opponentDeckName.value = body.name
  return body
}

async function startSandbox() {
  if (!canUseSandbox.value) { l12State.notice = '请先登录并完成账号验证后建立测试沙盒'; return }
  if (creating.value || awaitingRoom.value || loadingDecks.value || loadError.value) return
  requestError.value = ''
  if (!platformState.account || !platformState.token) { l12State.notice = '请先登录账号'; return }
  const player = trial.value ? { id: labMode.value ? 'lab' : 'award', revision: 0 } : selectedDecks.value['sandbox-player']
  const opponent = selectedDecks.value['sandbox-opponent']
  if (!player || !opponent) {
    l12State.notice = playerDeckError.value || opponentDeckError.value || '请选择双方牌库'
    return
  }
  const action = ++createActionEpoch
  const epoch = identityEpoch
  const accountId = platformState.account.id
  const token = platformState.token
  const mode = disasterMode.value
  const current = () => canUseSandbox.value && identityCurrent(epoch, accountId, token) && createActionEpoch === action
    && disasterMode.value === mode && selectionCurrent('sandbox-player', player.id, player.revision)
    && selectionCurrent('sandbox-opponent', opponent.id, opponent.revision)
  let failureScope: SandboxScope | null = 'sandbox-player'
  creating.value = true
  try {
    const shared = player.id === opponent.id && player.revision === opponent.revision
    const playerRead = trial.value
      ? (labMode.value ? Promise.resolve(trial.value) : readAward())
      : loadSelectionBody('sandbox-player', player.id, player.revision, current)
    // Only ordinary, distinct selections can overlap. Observe an early opponent
    // rejection immediately, while preserving the player's error priority.
    const parallel = !trial.value && !shared
      ? loadSelectionBody('sandbox-opponent', opponent.id, opponent.revision, current, playerRead)
        .then(body => ({ body }), (error: unknown) => ({ error }))
      : null
    warmGameAssets({ awaitingDecks: true })
    const playerBody = await playerRead
    if (current() && trial.value && JSON.stringify(playerBody) !== JSON.stringify(trial.value))
      throw new Error('获奖牌库已变化，请重新打开战报')
    if (!playerBody || !current()) return
    failureScope = 'sandbox-opponent'
    const result = await parallel
    if (result && 'error' in result) throw result.error
    const opponentBody = result ? result.body
      : shared ? playerBody
        : await loadSelectionBody('sandbox-opponent', opponent.id, opponent.revision, current)
    if (!opponentBody || !current()) return
    if (shared) {
      selectedDecks.value['sandbox-opponent'] = { ...opponent, name: opponentBody.name, body: opponentBody }
      opponentDeckName.value = opponentBody.name
    }
    const playerError = validateDeck(playerBody, catalog.value)
    const opponentError = validateDeck(opponentBody, catalog.value)
    if (playerError || opponentError) {
      selectionMessages.value['sandbox-player'] = playerError || ''
      selectionMessages.value['sandbox-opponent'] = opponentError || ''
      return
    }
    failureScope = null
    if (l12State.status !== 'online') await connect()
    if (!current()) return
    submitSandbox(playerBody, opponentBody, mode)
  } catch (error) {
    if (!current() || !deckErrorBelongsToCurrentAccount(error)) return
    if (failureScope) {
      const message = bodyFailureMessage(error, failureScope)
      if (!selectionMessages.value[failureScope]) {
        const side = failureScope === 'sandbox-player' ? '我方' : '对手'
        requestError.value = side + '牌库读取失败，请重试。' + message
      }
    } else {
      requestError.value = error instanceof Error ? error.message : '建立沙盒失败，请检查连接。'
    }
  } finally {
    if (identityCurrent(epoch, accountId, token) && createActionEpoch === action) creating.value = false
  }
}

async function startVariantSandbox() {
  if (!canUseSandbox.value) { l12State.notice = '请先登录并完成账号验证后建立测试沙盒'; return }
  if (creating.value || awaitingRoom.value || loadingDecks.value || loadError.value) return
  const variantId = activeVariant.value
  if (!variantId) return
  if (!isWide.value) { l12State.notice = '变体对战需要宽屏，请横屏或换用更大的屏幕。'; return }
  requestError.value = ''
  if (!platformState.account || !platformState.token) { l12State.notice = '请先登录账号'; return }
  if (!variantEligibility.value) { l12State.notice = '当前账号或牌库来源不可使用变体沙盒'; return }
  const selections = Array.from({ length: variantSeatCount.value },
    (_, seat) => variantSeats.value[seat] ?? null)
  if (selections.some(selection => !selection) || variantDeckError.value) {
    l12State.notice = variantDeckError.value || '请为所有席位选择牌库'
    return
  }
  const snapshot = selections.map(selection => ({ id: selection!.id, revision: selection!.revision }))
  const action = ++createActionEpoch
  const epoch = identityEpoch
  const accountId = platformState.account.id
  const token = platformState.token
  const current = () => canUseSandbox.value && variantEligibility.value
    && identityCurrent(epoch, accountId, token) && createActionEpoch === action
    && activeVariant.value === variantId && isWide.value
    && snapshot.every((item, seat) => selectionCurrentVariant(seat, item.id, item.revision))
  let failureSeat: number | null = null
  creating.value = true
  try {
    const bodies = new Map<string, SavedL12Deck>()
    const seatDecks: SavedL12Deck[] = []
    warmGameAssets({ awaitingDecks: true })
    for (let seat = 0; seat < snapshot.length; seat++) {
      failureSeat = seat
      const item = snapshot[seat]!
      const key = `${item.id}:${item.revision}`
      let body = bodies.get(key)
      if (!body) {
        body = await loadPrivateDeckBody({ id: item.id, revision: item.revision }, current)
        if (!body || !current()) return
        if (body.id !== item.id || body.revision !== item.revision)
          throw new Error('服务器返回了不同的牌库身份或修订，请重新选择')
        bodies.set(key, body)
      }
      const invalid = validateDeck(body, catalog.value, [], seatHasCity(seat))
      if (invalid) {
        const messages = [...variantSeatMessages.value]
        messages[seat] = invalid
        variantSeatMessages.value = messages
        return
      }
      if (selectionCurrentVariant(seat, item.id, item.revision)) {
        const next = [...variantSeats.value]
        const previous = next[seat]!
        next[seat] = { ...previous, name: body.name, body }
        variantSeats.value = next
      }
      seatDecks.push(body)
    }
    failureSeat = null
    if (!current()) return
    if (l12State.status !== 'online') await connect()
    if (!current()) return
    submitVariantSandbox(variantId, seatDecks)
  } catch (error) {
    if (!current() || !deckErrorBelongsToCurrentAccount(error)) return
    if (failureSeat !== null) {
      const message = variantBodyFailureMessage(error)
      const messages = [...variantSeatMessages.value]
      messages[failureSeat] = message
      variantSeatMessages.value = messages
      requestError.value = `第 ${failureSeat + 1} 席牌库读取失败，请重试。${message}`
    } else {
      requestError.value = error instanceof Error ? error.message : '建立沙盒失败，请检查连接。'
    }
  } finally {
    if (identityCurrent(epoch, accountId, token) && createActionEpoch === action) creating.value = false
  }
}

function handlePrimaryAction() {
  if (isVariantMode.value) void startVariantSandbox()
  else void startSandbox()
}
</script>

<template>
  <div class="sandbox-page">
    <section>
      <header>
        <div><small>TEST SANDBOX</small><h1>测试沙盒</h1></div>
        <span :class="l12State.status"><i/>{{ l12State.status === 'online' ? '服务器在线' : l12State.status === 'connecting' ? '正在连接' : '服务器离线' }}</span>
        <p>沙盒不会进入个人对局记录或排位统计。GM 指令仅在本局生效。</p>
      </header>
      <p v-if="!canUseSandbox" class="notice" role="status">{{ accessMessage }} <router-link v-if="!platformState.account" to="/me">前往登录</router-link></p>
      <p v-else-if="loadError" class="notice" role="alert">{{ loadError }} <button @click="initializeSandbox">重新读取</button></p>
      <StandardSample v-if="StandardSample && canUseSandbox && !labMode && !route.query.award" :busy="busy" />
      <div v-if="canUseSandbox" class="sandbox-grid">
        <VariantModePicker v-if="showVariantPicker" class="variant-picker-row" :model-value="variantMode"
          :wide="isWide" :disabled="busy || !canUseSandbox || loadingDecks || !!loadError"
          @update:model-value="changeVariantMode"/>
        <template v-if="!isVariantMode">
          <section class="sandbox-deck player" aria-labelledby="player-label">
            <b id="player-label">我方牌库{{ trial ? (labMode ? ' · 试配副本' : ' · 获奖牌库副本') : '' }}</b>
            <DeckCover v-if="playerDeck" variant="compact" :master-id="playerDeck.masterId" :master-name="byId.get(playerDeck.masterId)?.nameZh" :name="playerDeck.name" :catalog="catalog" :cover-card-ids="playerDeck.representativeCardIds" :source-card-ids="playerDeck.cardIds"/>
            <p v-else class="empty-cover">{{ loadingDecks ? '正在读取牌库…' : '我方尚未选定牌库' }}</p>
            <span id="player-status" aria-live="polite" :class="{ invalid: !!playerDeckError && (!!playerDeck || !!selectionMessages['sandbox-player']) }">
              {{ loadingDecks || loadError || !canUseSandbox || (!playerDeck && !selectionMessages['sandbox-player']) ? '' : playerDeckError || '符合沙盒构筑规则' }}
            </span>
            <button type="button" aria-describedby="player-status" aria-haspopup="dialog"
              :aria-label="(playerDeck ? '更换我方牌库，当前为' + playerDeck.name : '选择我方牌库')"
              :disabled="busy || !canUseSandbox || loadingDecks || !!loadError"
              @click="requestError = ''; selectorError = ''; selectorTarget = 'sandbox-player'">
              {{ playerDeck ? '更换牌库' : '选择牌库' }}<i aria-hidden="true">⇄</i>
            </button>
          </section>
          <section class="sandbox-deck opponent" aria-labelledby="opponent-label">
            <b id="opponent-label">对手牌库</b>
            <DeckCover v-if="opponentDeck" variant="compact" :master-id="opponentDeck.masterId" :master-name="byId.get(opponentDeck.masterId)?.nameZh" :name="opponentDeck.name" :catalog="catalog" :cover-card-ids="opponentDeck.representativeCardIds" :source-card-ids="opponentDeck.cardIds"/>
            <p v-else class="empty-cover">{{ loadingDecks ? '正在读取牌库…' : '对手尚未选定牌库' }}</p>
            <span id="opponent-status" aria-live="polite" :class="{ invalid: !!opponentDeckError && (!!opponentDeck || !!selectionMessages['sandbox-opponent']) }">
              {{ loadingDecks || loadError || !canUseSandbox || (!opponentDeck && !selectionMessages['sandbox-opponent']) ? '' : opponentDeckError || '符合沙盒构筑规则' }}
            </span>
            <button type="button" aria-describedby="opponent-status" aria-haspopup="dialog"
              :aria-label="(opponentDeck ? '更换对手牌库，当前为' + opponentDeck.name : '选择对手牌库')"
              :disabled="busy || !canUseSandbox || loadingDecks || !!loadError"
              @click="requestError = ''; selectorError = ''; selectorTarget = 'sandbox-opponent'">
              {{ opponentDeck ? '更换牌库' : '选择牌库' }}<i aria-hidden="true">⇄</i>
            </button>
          </section>
        </template>
        <VariantRoster v-else class="variant-roster-row" :variant-id="rosterVariant" :seats="variantSeatsLayout"
          :sides="variantSides" :revision="variantRevision" :players="variantPlayers" :me="0" sandbox
          :disabled="busy || !canUseSandbox || loadingDecks || !!loadError || !isWide || !variantEligibility"
          @pick="openVariantDeckPicker">
          <template #deck="{ seat }">
            <template v-if="variantSeatBody(seat)">
              <DeckCover variant="compact" :master-id="variantSeatBody(seat)?.masterId ?? ''"
                :master-name="byId.get(variantSeatBody(seat)?.masterId ?? '')?.nameZh"
                :name="variantSeatBody(seat)?.name ?? ''" :catalog="catalog"
                :cover-card-ids="variantSeatBody(seat)?.representativeCardIds ?? []"
                :source-card-ids="variantSeatBody(seat)?.cardIds ?? []"/>
              <span class="variant-deck-name">{{ variantSeatBody(seat)?.name }}</span>
            </template>
            <span v-else class="variant-deck-empty">{{ loadingDecks ? '正在读取牌库…' : '尚未选定牌库' }}</span>
            <span class="variant-deck-status" :class="{ invalid: !!variantSeatBody(seat) && !!variantSeatError(seat) }">
              {{ loadingDecks || loadError || !canUseSandbox ? '' : (variantSeatBody(seat) ? variantSeatError(seat) || '符合沙盒构筑规则' : '') }}
            </span>
          </template>
        </VariantRoster>
        <div class="sandbox-account">
          <b>测试账号</b><span>{{ platformState.account?.username || '尚未登录' }}</span>
        </div>
        <label v-if="!isVariantMode"><b>天灾模式</b>
          <select v-model="disasterMode" :disabled="busy || !canUseSandbox">
            <option value="none">不使用天灾</option>
            <option value="random">随机天灾</option>
            <option value="all">全部天灾</option>
            <option value="custom">自定天灾（四张始终公开）</option>
          </select>
        </label>
        <label v-else><b>天灾模式</b><span class="variant-disaster">天灾从5张中选</span></label>
      </div>
      <details class="sandbox-help">
        <summary>沙盒能做什么</summary>
        <div class="capabilities">
          <article><b>卡牌与区域</b><span>添加卡牌、置顶或置底、移入墓地、无视费用打出，或切换卡牌状态。</span></article>
          <article><b>阶段与数值</b><span>切换回合玩家和阶段，调整血量、天灾值和士气，或触发天灾。</span></article>
          <article><b>可复现记录</b><span>沙盒沿用正式规则。服务器校验每条 GM 指令，并保存对局状态快照。</span></article>
        </div>
      </details>
      <p v-if="canUseSandbox && !loadError && (requestError || (!creating && !hasDeckError && l12State.notice))" class="notice" role="alert">{{ requestError || l12State.notice }}</p>
      <footer>
        <router-link to="/me">← 返回我的</router-link>
        <button class="primary" :aria-busy="busy"
          :disabled="createDisabled"
          @click="handlePrimaryAction">{{ awaitingRoom ? '等待服务器确认…' : creating ? '正在校验双方牌库…' : '建立测试沙盒' }}</button>
      </footer>
    </section>
    <SavedDeckSelector :open="!!selectorTarget" :mode="selectorTarget || 'sandbox-player'" :guest-decks="guestDecks"
      :catalog="catalog" :current-deck-id="selectorCurrent?.id" :current-deck-revision="selectorCurrent?.revision"
      :current-deck-name="selectorCurrentName" :loading="!catalog.length" :disabled="busy || !canUseSandbox"
      :confirming="selectorConfirming" :action-error="selectorError"
      @cancel="cancelDeckSelection" @confirm="confirmDeckSelection"/>
    <SavedDeckSelector :open="variantSelectorSeat !== null" :with-city="variantSelectorSeat !== null && seatHasCity(variantSelectorSeat)" mode="sandbox-player" :guest-decks="guestDecks"
      :catalog="catalog" :current-deck-id="variantSelectorCurrent?.id"
      :current-deck-revision="variantSelectorCurrent?.revision"
      :current-deck-name="variantSelectorCurrentName" :loading="!catalog.length"
      :disabled="busy || !canUseSandbox || !isWide"
      :confirming="variantSelectorConfirming" :action-error="variantSelectorError"
      @cancel="cancelDeckSelection" @confirm="confirmVariantDeckSelection"/>
  </div>
</template>

<style scoped>
.sandbox-page {
  --line:#91c4cd30;--muted:#afc1c7;--accent:#74d7db;
  display:grid;place-items:center;box-sizing:border-box;min-height:100%;padding:24px;color:#f1eee6;
}
.sandbox-page>section {
  box-sizing:border-box;width:min(960px,100%);min-width:0;padding:26px 34px;
  background:linear-gradient(135deg,#1a2e38,#0e1a22 65%,#0d171e);border-block:1px solid var(--line);
}
header{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:7px 16px;align-items:center;padding-bottom:18px;border-bottom:1px solid var(--line)}
header small{color:var(--accent);font-size:11px;font-weight:800;letter-spacing:.18em}
h1{margin:4px 0 0;font-size:28px;line-height:1.25}
header p{margin:0;grid-column:1/-1;color:var(--muted);font-size:14px;line-height:1.5}
header>span{display:flex;align-items:center;gap:7px;color:#efa5a2;font-size:13px}
header>span.online{color:#86d8bb}
header>span.connecting{color:#e9ce90}
header i{width:6px;height:6px;border-radius:50%;background:currentColor;box-shadow:0 0 8px currentColor}
.sandbox-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px 30px;margin:12px 0}
.variant-picker-row,.variant-roster-row{grid-column:1/-1}
.variant-roster-row :deep(.deck-cover){width:100%}
.variant-deck-name{display:block;min-width:0;color:var(--muted);font-size:13px;line-height:1.4;overflow-wrap:anywhere}
.variant-deck-empty{color:var(--muted);font-size:13px;line-height:1.4}
.variant-deck-status{display:block;min-width:0;font-size:12px;line-height:1.45;color:#9fc9bd;overflow-wrap:anywhere}
.variant-deck-status.invalid{color:#ffb4ad}
.variant-disaster{color:var(--muted);font-size:14px;line-height:1.5}
.sandbox-deck{--switch-height:44px;position:relative;display:grid;grid-template-columns:minmax(0,1fr);align-content:start;align-items:center;min-width:0;gap:6px 8px}
.sandbox-deck>b{min-height:var(--switch-height);display:flex;align-items:center;gap:9px;font-size:17px}
.sandbox-deck>b::before{content:'';height:15px;width:3px;background:var(--accent)}
.opponent>b::before{background:#deb779}
.sandbox-deck :deep(.deck-cover),.empty-cover,.sandbox-deck>span{grid-column:1/-1}
.sandbox-deck :deep(.deck-cover__copy b){font-size:clamp(14px,1.3vw,18px)}
.sandbox-deck :deep(.deck-cover__copy span){font-size:13px}
.empty-cover{display:grid;place-items:center;aspect-ratio:12/5;width:100%;margin:0;color:var(--muted);background:#07151c66;font-size:14px}
.sandbox-deck>span{font-size:13px;line-height:1.5;color:#9fc9bd;overflow-wrap:anywhere}
.sandbox-deck>span.invalid,.notice{color:#ffb4ad}
.sandbox-deck>button,.notice button{border:0;background:transparent;color:var(--accent);font-size:14px;font-weight:700;min-height:44px;padding:0 2px}
.sandbox-deck>button{position:absolute;inset:0;width:100%;height:100%;z-index:1;display:flex;justify-content:flex-end;align-items:flex-start;line-height:var(--switch-height)}
.sandbox-deck>button:enabled{cursor:pointer}
.sandbox-deck>button:active{transform:none}
.sandbox-deck>button i{margin-left:8px;font-style:normal}
.sandbox-deck>button:hover:not(:disabled),.sandbox-page a:hover{color:#e3ffff}
.sandbox-page :is(button,select):disabled{opacity:.5;cursor:not-allowed}
.sandbox-page :is(button,select,summary,a):focus-visible{outline:2px solid var(--accent);outline-offset:2px}
.sandbox-account,.sandbox-grid label{display:flex;align-items:center;gap:16px;min-width:0;min-height:46px;padding-top:12px;border-top:1px solid var(--line);font-size:15px}
.sandbox-account b,.sandbox-grid label b{flex:none;color:var(--muted);font-size:14px}
.sandbox-account span{overflow-wrap:anywhere;font-weight:700}
.sandbox-grid select{min-width:0;flex:1;min-height:44px;padding:7px 10px;background:#09151c;border:1px solid #466270;color:#e9eeef;font-size:14px;color-scheme:dark}
.sandbox-grid option{background:#102029;color:#e9eeef}
.sandbox-help{border-block:1px solid var(--line)}
.sandbox-help summary{color:var(--muted);font-weight:700;cursor:pointer;font-size:14px;padding:13px 0}
.sandbox-help summary::marker{color:var(--accent)}
.capabilities{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:20px;padding:4px 0 18px;font-size:14px}
.capabilities span{display:block;margin-top:6px;color:var(--muted);line-height:1.6}
.notice{margin:10px 0;padding:6px 10px;border-left:2px solid #d0827c;background:#421d2659;font-size:14px;line-height:1.5;overflow-wrap:anywhere}
footer{display:flex;align-items:center;justify-content:space-between;gap:10px;padding-top:18px}
.sandbox-page a{display:inline-flex;align-items:center;min-height:44px;white-space:nowrap;color:var(--accent);font-size:14px;text-decoration:none}
footer button{min-width:220px;min-height:46px;padding:9px 18px;background:linear-gradient(#f9e5a5,#c79c47);border:1px solid #dfc26d;color:#231d11;font-size:16px;font-weight:900}
@media(max-width:740px){
  .sandbox-page{padding:12px}
  .sandbox-page>section{padding:18px}
  .sandbox-grid{gap:12px}
  .sandbox-account,.sandbox-grid label{gap:6px}
}
@media(max-width:530px){
  .sandbox-grid,.capabilities{grid-template-columns:minmax(0,1fr)}
  footer button{min-width:0;padding-inline:9px;font-size:14px}
}
</style>
<style src="./SandboxPage.mobile.css"></style>
<style src="./sandboxSurfaces.css"></style>
