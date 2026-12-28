<script setup lang="ts">
import { matchesCardLookup } from './cardLookup'
import { deckCorrections, type CorrectionTarget } from './site/deckChecklist'
import CardChoiceField from './CardChoiceField.vue'
import { vHorizontalScrollArrows } from './horizontalScrollArrows'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { onBeforeRouteLeave, useRoute, useRouter } from 'vue-router'
import { cardTypeFilterKey, cardTypeLabel, isHorizontalCardType } from './cardPresentation'
import DeckCover from './DeckCover.vue'
import { compareDeckCards } from './deckOrdering'
import { createDeckImagePreview, type DeckImagePreview } from './site/deckImagePreview'
import { createDeckImageBlob, downloadDeckImage } from './site/deckShare'
import { dealOpeningHand, exchangeOpeningHand, type Deal } from './site/publicDeckHands'
import {
  MAIN_DECK_TYPES, automaticExtraCardIdsForMaster, derivedExtraCardIdsForMaster, buildMoraleDeck, cardProductLabels, deckProductOptions, deckCountSummary, deleteDeck, doesNotCountTowardMainDeck, effectiveDeckLimit, resolveDeckRestriction, enableRepresentativeCards, ensureOfficialPrebuiltDecks, filterableCardCost, isDerivedSpecialCard, loadDeckCatalog, loadSavedDecks, loadSavedDecksState, deckErrorBelongsToCurrentAccount, normalOpeningHandCopies, trialCapacityForMaster,
  loadPrivateDeckBody, loadPrivateDeckSummaryPage, uniqueDeckCopyName, saveDeck, validateDeck, initializeDeckCache, loadLegacyDeckImports, legacyDeckCacheCandidates, legacyDeckImportWarning, deckCacheReady, whenDeckCacheReady, type DeckCard,
  type PrivateDeckSummary, type PrivateDeckSummaryPage, type SavedL12Deck,
} from './decks'
import { alternateArtApi, getEffectiveOperationsPolicy, platformState, publicDeckApi, type AlternateArt, type OperationsCardRestriction } from './platform'
import CardImage from './CardImage.vue'
import CardDetailContent from './CardDetailContent.vue'
import DeckCostCurve from './DeckCostCurve.vue'
import DeckLab from './DeckLab.vue'
import { makeLabTrial, stageLabTrial } from './labTrial'
import { isNormalOpeningHandCard } from './openingHandEligibility'
import DeckVersionCompare, { type DeckSnapshot } from './DeckVersionCompare.vue'
import { buildDeckCostStatistics } from './deckStatistics'
import PublicDeckContentEditor from './site/PublicDeckContentEditor.vue'
import L12SettingsModal from './site/L12SettingsModal.vue'
import { closeSettingsAndRestore, openBugFeedbackFromSettings, rememberSettingsOpener } from './site/bugFeedbackEntry'
import { matchesPublishedDeckReference, publicDeckRouteReference } from './site/publicDeckEntry'
import { deckEditorReturnTarget } from './site/deckEditorNavigation'
import { draftOwner, readDeckEditorDraft, transactionalDraftScope, readTransactionalDeckDrafts, writeTransactionalDeckDraft, clearTransactionalDeckDraft, type TransactionalDeckDraft, type DeckEditorDraft } from './site/deckEditorDraft'
import type { LegacyDeckImport } from './deckCacheDatabase'
import { deploymentBasePath } from './deploymentBase'
import { deckEditorPortrait } from './deckEditorViewport'

const router = useRouter()
const route = useRoute()
const returnTo = computed(() => deckEditorReturnTarget(route.query.returnTo))
const catalog = ref<DeckCard[]>([])
const savedDecks = ref<Record<string, SavedL12Deck>>({})
type EditorSavedDeck = SavedL12Deck | PrivateDeckSummary
const savedDirectory = ref<PrivateDeckSummaryPage | null>(null)
const savedDirectorySearch = ref('')
const savedDirectoryKeyword = ref('')
const savedDirectoryLoading = ref(false)
const savedDirectoryError = ref('')
const deckReadBusy = ref(false)
let directoryReadSequence = 0
let deckReadSequence = 0
let editorAlive = true
const authenticatedEditor = computed(() => Boolean(platformState.account?.id && platformState.token))
const savedDirectoryDecks = computed<EditorSavedDeck[]>(() => authenticatedEditor.value
  ? savedDirectory.value?.items ?? [] : Object.values(savedDecks.value))
const savedDirectoryTotal = computed(() => authenticatedEditor.value
  ? savedDirectory.value?.total ?? 0 : Object.keys(savedDecks.value).length)
const savedDirectoryPages = computed(() => Math.max(1, Math.ceil(savedDirectoryTotal.value / 30)))
const loading = ref(true)
const notice = ref('')
const deckName = ref('新牌库')
const masterId = ref('')
const counts = ref<Record<string, number>>({})
const representativeCardIds = ref<string[]>([])
const representativesEnabled = ref(false)
const benchCounts = ref<Record<string, number>>({})
const query = ref('')
const typeFilter = ref('all')
const factionFilter = ref('all')
const productFilters = ref<string[]>([])
const costFilter = ref('all')
const troopsFilter = ref('all')
const disasterFilter = ref('all')
const legalityFilter = ref('all')
const sortMode = ref<'number' | 'cost' | 'troops' | 'name'>('number')
const selected = ref<DeckCard | null>(null)
const activeDeckName = ref<string | null>(null)
const activeDeckId = ref<string | null>(null)
const activeDeckRevision = ref<number | null>(null)
const specialIds = ref<string[]>([])
const catalogTab = ref<'master' | 'main' | 'extra'>('master')
const pendingDeleteName = ref('')
const pendingDeleteDeck = ref<EditorSavedDeck | null>(null)
const deckMutationBusy = ref(false)
const deletingDeck = ref(false)
const imagePreview = ref<DeckImagePreview | null>(null)
const imageSession = createDeckImagePreview(imagePreview)
const deckImageUrl = computed(() => imagePreview.value?.url ?? '')
const generatingDeckImage = ref(false)
const publicationId = ref('')
const publicationCode = ref(typeof route.query.published === 'string' ? route.query.published : '')
const publicationVersion = ref<number | null>(null)
const editorContentRevision = ref(0)
const persistedContentRevision = ref(0)
const localDraft = ref<DeckEditorDraft | null>(null)
const draftBusy = ref(false)
const draftConflict = ref(false)
const draftEntries = ref<TransactionalDeckDraft[]>([])
const selectedDraftSlot = ref('')
const localDraftEntry = computed(() => draftEntries.value.find(item => item.slot === selectedDraftSlot.value) ?? draftEntries.value[0] ?? null)
watch(selectedDraftSlot, () => { localDraft.value = localDraftEntry.value?.draft ?? null }, { flush: 'sync' })
const legacySources = ref<LegacyDeckImport[]>([])
const legacySourceId = ref('')
const legacySource = computed(() => legacySources.value.find(item => item.id === legacySourceId.value) ?? legacySources.value[0] ?? null)
const legacyCandidates = computed(() => {
  const source = legacySource.value
  if (!source) return []
  try {
    if (source.source === 'cache') return legacyDeckCacheCandidates(source)
    const draft = readDeckEditorDraft({ getItem: () => source.raw }, draftOwner(platformState.account?.id), 2)
    return draft ? [draft.deck] : []
  } catch { return [] }
})
const pendingAccountDrafts = new Map<string, { accountId: string | undefined; scope?: ReturnType<typeof transactionalDraftScope>; deck: SavedL12Deck; name: string | null; id: string | null; revision: number | null }>()
const pendingDraftCount = ref(0)
let recoveringAccountDrafts = false
const restoredLocalDraft = ref(false)
const hasUnsavedChanges = computed(() => editorContentRevision.value !== persistedContentRevision.value)
const editorSaveState = computed(() => {
  if (loading.value || deckReadBusy.value) return '读取中'
  if (deletingDeck.value) return '删除中'
  if (deckMutationBusy.value) return '保存中'
  if (draftBusy.value) return '暂存中'
  if (hasUnsavedChanges.value) return '未保存'
  if (restoredLocalDraft.value) return '本地草稿'
  return activeDeckName.value ? '已保存' : '新牌库'
})
// A success message describes the last revision. Keep errors and recovery instructions intact.
watch([editorContentRevision, () => route.fullPath, () => platformState.account?.id, () => platformState.token],
  closeDeckImage, { flush: 'sync' })
watch(editorContentRevision, () => {
  if (/^(已保存〈|已另存为〈|已暂存到本机|已恢复本地草稿|已新建空白牌库)/.test(notice.value)) notice.value = ''
}, { flush: 'sync' })
const ownedAlternateArts = ref<AlternateArt[]>([])
const ownedArtLoading = ref(false)
const ownedArtError = ref('')
let ownedArtAccountId = ''
let ownedArtRead: { accountId: string; token: string; epoch: number; dirty: boolean } | null = null
let ownedArtRequest = 0
let editorAccountEpoch = 0
let editorDocumentEpoch = 0
const editorContext = () => ({ accountId: platformState.account?.id, token: platformState.token,
  accountEpoch: editorAccountEpoch, documentEpoch: editorDocumentEpoch, route: route.fullPath })
const isCurrentEditorContext = (context: ReturnType<typeof editorContext>) => editorAlive
  && context.accountId === platformState.account?.id && context.token === platformState.token
  && context.accountEpoch === editorAccountEpoch && context.documentEpoch === editorDocumentEpoch
  && context.route === route.fullPath

function savedDeckCountLabel(deck: EditorSavedDeck) {
  if (!('counts' in deck)) return `${deck.cardIds.length} 张主牌`
  return `${deck.counts.main}${deck.counts.uncountedMain ? `（${deck.counts.uncountedMain} 不计构筑）` : ''} 张主牌`
}
function savedDeckCoverIds(deck: EditorSavedDeck) {
  return 'counts' in deck ? deck.coverCardIds : deck.representativeCardIds?.length ? deck.representativeCardIds : undefined
}
function savedDeckSourceIds(deck: EditorSavedDeck) {
  return 'counts' in deck ? undefined : deck.cardIds
}

async function loadSavedDirectory(page = 1) {
  if (!authenticatedEditor.value) return
  const call = ++directoryReadSequence
  const accountId = platformState.account?.id, token = platformState.token, epoch = editorAccountEpoch
  const current = () => editorAlive && call === directoryReadSequence && epoch === editorAccountEpoch
    && accountId === platformState.account?.id && token === platformState.token
  savedDirectoryLoading.value = true
  savedDirectoryError.value = ''
  try {
    const result = await loadPrivateDeckSummaryPage({ page, pageSize: 30, keyword: savedDirectoryKeyword.value || undefined })
    if (current()) savedDirectory.value = result
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error))
      savedDirectoryError.value = mutationError(error, '牌库列表暂不可读取，请重试')
  } finally { if (current()) savedDirectoryLoading.value = false }
}

function searchSavedDirectory() {
  savedDirectoryKeyword.value = savedDirectorySearch.value.trim()
  void loadSavedDirectory(1)
}

async function loadRequestedSavedDeck() {
  const requestedId = typeof route.query.deckId === 'string' ? route.query.deckId : ''
  const requestedName = typeof route.query.deck === 'string' ? route.query.deck : ''
  if (!requestedId && !requestedName) return
  const cached = requestedId ? Object.values(savedDecks.value).find(deck => deck.id === requestedId)
    : savedDecks.value[requestedName]
  const summary = requestedId ? savedDirectory.value?.items.find(deck => deck.id === requestedId)
    : savedDirectory.value?.items.find(deck => deck.name === requestedName)
  const candidate = cached ?? summary
  if (candidate) await requestLoadDeck(candidate)
  else notice.value = '请在已保存牌库中搜索并选择这份牌库'
}

function refreshSavedDirectoryAfterMutation() {
  // A failed directory refresh is not a failed save/delete; its error stays next to the list.
  if (authenticatedEditor.value) void loadSavedDirectory(savedDirectory.value?.page ?? 1)
}
async function refreshOwnedAlternateArts() {
  const accountId = platformState.account?.id, token = platformState.token
  // The platform coalesces identical in-flight GETs. An invalidation must wait for
  // that read to settle, discard its stale result, then perform a fresh read.
  if (accountId && token && ownedArtRead?.accountId === accountId && ownedArtRead.token === token
    && ownedArtRead.epoch === editorAccountEpoch) {
    ownedArtRead.dirty = true
    return
  }
  const request = ++ownedArtRequest, epoch = editorAccountEpoch
  if (ownedArtAccountId !== (accountId ?? '') || !token) ownedAlternateArts.value = []
  ownedArtAccountId = accountId ?? ''
  ownedArtError.value = ''
  ownedArtLoading.value = false
  ownedArtRead = null
  if (!accountId || !token) return
  const read = { accountId, token, epoch, dirty: false }
  ownedArtRead = read
  const current = () => editorAlive && request === ownedArtRequest && epoch === editorAccountEpoch
    && ownedArtRead === read && platformState.account?.id === accountId && platformState.token === token
  ownedArtLoading.value = true
  try {
    const arts = await alternateArtApi.mine()
    if (current() && !read.dirty) ownedAlternateArts.value = arts
  } catch {
    if (current() && !read.dirty) ownedArtError.value = '异画权益读取失败；当前保留本账号上次确认的资料，新获异画可能暂未显示。'
  } finally {
    if (current()) {
      ownedArtRead = null
      ownedArtLoading.value = false
      if (read.dirty) void refreshOwnedAlternateArts()
    }
  }
}
function onAlternateArtResource() { void refreshOwnedAlternateArts() }
onMounted(() => window.addEventListener('l12-resource-alternateArtNotifications', onAlternateArtResource))
const alternateArtSelections = ref<Record<string, string>>({})
const alternateArtCopies = ref<Record<string, string[]>>({})
const operationsRestrictions = ref<OperationsCardRestriction[]>([])
const operationsPolicyLoaded = ref(false)
const workspace = ref<'gallery' | 'stats' | 'hand' | 'content'>('gallery')
const mobilePane = ref<'pool' | 'deck' | 'insights'>('pool')
const mobileDetailOpen = ref(false)
const mobileSavedDecksOpen = ref(false)
const poolSelectorOpen = ref(false)
const secondaryActionsOpen = ref(false)
const detailCollapsed = ref(false)
const publicPickerOpen = ref(false)
const settingsOpen = ref(false)
const settingsOpener = ref<HTMLElement | null>(null)
const editorScrollContainer = ref<HTMLElement | null>(null)
const paneScrollPositions = new Map<string, number>()
let scrollRestoreGeneration = 0
watch(() => `${mobilePane.value}:${workspace.value}`, async (key, previousKey) => {
  if (!editorScrollContainer.value || poolScrollRoot() !== editorScrollContainer.value) return
  paneScrollPositions.set(previousKey, editorScrollContainer.value.scrollTop)
  const generation = ++scrollRestoreGeneration
  await nextTick()
  if (generation === scrollRestoreGeneration && poolScrollRoot() === editorScrollContainer.value)
    editorScrollContainer.value?.scrollTo({ top: paneScrollPositions.get(key) ?? 0, behavior: 'instant' })
}, { flush: 'pre' })
const checkOpen = ref(false)
const detailEntry = ref<PoolCardAppearance | null>(null)
const compareOpen = ref(false)
const editorModalOpen = computed(() => checkOpen.value || compareOpen.value || mobileDetailOpen.value || mobileSavedDecksOpen.value || !!pendingDeleteName.value || !!deckImageUrl.value || publicPickerOpen.value || settingsOpen.value)
let editorModalReturnFocus: HTMLElement | null = null
watch(editorModalOpen, async (open, previousOpen) => {
  if (open && !previousOpen) editorModalReturnFocus = (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
  await nextTick()
  if (open) {
    const mask = document.querySelector<HTMLElement>('.deck-builder-shell .builder-modal-mask')
    const initial = mask?.querySelector<HTMLElement>('[data-initial-focus]:not(:disabled)')
      ?? mask?.querySelector<HTMLElement>('button:not(:disabled)')
    initial?.focus({ preventScroll: true })
  }
  else {
    const restore = editorModalReturnFocus?.isConnected && editorModalReturnFocus.getClientRects().length
      ? editorModalReturnFocus : document.querySelector<HTMLElement>('.deck-builder-shell .more-actions-trigger')
    restore?.focus({ preventScroll: true })
  }
})
const openingHandIds = ref<string[]>([])
type DeckSection = 'master' | 'main' | 'morale' | 'extra' | 'bench'
const SECTION_STORAGE_KEY = 'l12-deck-editor-sections-v1'
const collapsedSections = ref<Record<DeckSection, boolean>>({ master: false, main: false, morale: true, extra: false, bench: false })
try {
  collapsedSections.value = { ...collapsedSections.value, ...JSON.parse(localStorage.getItem(SECTION_STORAGE_KEY) || '{}') }
} catch { /* 使用默认分区状态 */ }

// Keep synchronous dirty tracking, but only traverse the edited field.
for (const field of [deckName, masterId, counts, benchCounts, specialIds, alternateArtSelections, alternateArtCopies, representativeCardIds]) {
  watch(field, () => editorContentRevision.value++, { deep: true, flush: 'sync' })
}
watch(collapsedSections, value => localStorage.setItem(SECTION_STORAGE_KEY, JSON.stringify(value)), { deep: true })

const factionLabels: Record<string, string> = {
  universal: '通用', tianting: '天廷', gaotianyuan: '高天原', asgard: '阿斯加德',
  taiyangcheng: '太阳城', olympus: '奥林匹斯', otherworld: '彼界',
}
const typeLabels: Record<string, string> = {
  legion: '军团', tactic: '战术（主动／反击）', 'active-tactic': '主动战术', 'counter-tactic': '反击战术', artifact: '圣物',
}

onMounted(async () => {
  const loadingAccountEpoch = editorAccountEpoch
  const loadingContext = editorContext()
  const loadingContentRevision = editorContentRevision.value
  const requestedPublicationCode = publicationCode.value
  try {
    catalog.value = await loadDeckCatalog()
    if (!isCurrentEditorContext(loadingContext)) return
    try {
      const enabled = await enableRepresentativeCards()
      if (isCurrentEditorContext(loadingContext)) representativesEnabled.value = enabled
    } catch (error) {
      if (isCurrentEditorContext(loadingContext)) notice.value = `代表卡暂不可用：${mutationError(error, '请检查本机存储')}`
    }
    if (!isCurrentEditorContext(loadingContext)) return
    if (authenticatedEditor.value) savedDecks.value = loadSavedDecks()
    else savedDecks.value = await ensureOfficialPrebuiltDecks()
    if (!isCurrentEditorContext(loadingContext)) return
    await Promise.all([
      loadSavedDirectory(1), refreshOwnedAlternateArts(),
      getEffectiveOperationsPolicy().then(policy => {
        if (isCurrentEditorContext(loadingContext)) {
          operationsRestrictions.value = policy.rankedCardRestrictions ?? policy.cardRestrictions
          operationsPolicyLoaded.value = true
        }
      }).catch(() => undefined),
    ])
    if (!isCurrentEditorContext(loadingContext) || editorContentRevision.value !== loadingContentRevision) return
    await loadRequestedSavedDeck()
    if (!editorAlive || loadingAccountEpoch !== editorAccountEpoch || loadingContext.token !== platformState.token
      || loadingContext.route !== route.fullPath) return
    selected.value ??= mainCards.value[0] ?? null
    if (requestedPublicationCode) publicationCode.value = requestedPublicationCode
    if (publicationId.value || publicationCode.value) await resolvePublishedDeck()
    refreshLocalDraft()
  } catch (error) {
    if (loadingAccountEpoch === editorAccountEpoch && deckErrorBelongsToCurrentAccount(error))
      notice.value = error instanceof Error ? error.message : '牌库编辑器加载失败'
  } finally {
    if (editorAlive && loadingAccountEpoch === editorAccountEpoch && loadingContext.token === platformState.token) loading.value = false
  }
})

const byId = computed(() => new Map(catalog.value.map(card => [card.id, card])))
const productOptions = computed(() => deckProductOptions(catalog.value))
// masterId/cardType=master 统一使用主宰语义；不混入未实装模式的 divinity 卡。
const masters = computed(() => catalog.value.filter(card => card.cardType === 'master' && card.id !== 'S01-02M2'))
const selectedMaster = computed(() => byId.value.get(masterId.value))
const automaticExtraCards = computed(() => automaticExtraCardIdsForMaster(selectedMaster.value?.id)
  .map(id => byId.value.get(id)).filter(Boolean) as DeckCard[])
const derivedExtraCards = computed(() => derivedExtraCardIdsForMaster(selectedMaster.value?.id)
  .map(id => byId.value.get(id)).filter(Boolean) as DeckCard[])
const mainCards = computed(() => catalog.value.filter(card => MAIN_DECK_TYPES.has(card.cardType)
  && !isDerivedSpecialCard(card)))
const mainCardIds = computed(() => Object.entries(counts.value)
  .flatMap(([id, count]) => Array(count).fill(id)))
const countSummary = computed(() => deckCountSummary(mainCardIds.value, byId.value))
const totalCards = computed(() => countSummary.value.counted)
const uncountedCards = computed(() => countSummary.value.uncounted)
const moraleIds = computed(() => buildMoraleDeck(selectedMaster.value, catalog.value))
const trialCapacity = computed(() => trialCapacityForMaster(selectedMaster.value))
const availableTrials = computed(() => catalog.value.filter(card => card.cardType === 'trial'
  && card.faction === selectedMaster.value?.faction))
const selectedTrials = computed(() => specialIds.value.map(id => byId.value.get(id)).filter(Boolean) as DeckCard[])
const selectedAlternateArts = computed(() => selected.value
  ? ownedAlternateArts.value.filter(art => art.baseCardId === selected.value!.id) : [])
const artChoices = computed(() => {
  const card = selected.value
  if (!card) return []
  const base = { cardId: card.id, number: card.number, cardType: card.cardType, faction: card.faction }
  return [
    { ...base, id: '', name: '使用原始卡图', nameZh: '使用原始卡图', cardImageId: card.id, imageUrl: card.imageUrl },
    ...selectedAlternateArts.value.map(art => {
      const name = art.artCode + ' · ' + art.displayName
      return { ...base, id: art.id, name, nameZh: name, cardImageId: art.cardImageId || card.id,
        imageUrl: art.builtIn ? undefined : art.thumbnailUrl || art.imageUrl }
    }),
  ]
})
const alternateArtsById = computed(() => new Map(ownedAlternateArts.value.map(art => [art.id, art])))
const masterAppearances = computed<PoolCardAppearance[]>(() => masters.value.flatMap(card => [
  { key: `${card.id}:original`, card },
  ...ownedAlternateArts.value.filter(art => art.baseCardId === card.id)
    .map(art => ({ key: `${card.id}:${art.id}`, card, art })),
]))
const selectedMasterArt = computed(() => {
  const art = alternateArtsById.value.get(alternateArtSelections.value[masterId.value] ?? '')
  return art?.baseCardId === masterId.value ? art : undefined
})
function extraCardPresentation(card: DeckCard) {
  const art = alternateArtsById.value.get(alternateArtSelections.value[card.id] ?? '')
  return {
    cardImageId: art?.cardImageId || card.id,
    legacyUrl: art ? (art.builtIn ? undefined : art.thumbnailUrl || art.imageUrl) : card.imageUrl,
    art,
  }
}
const entries = computed(() => Object.entries(counts.value)
  .filter(([, count]) => count > 0)
  .map(([id, count]) => ({ card: byId.value.get(id)!, count }))
  .filter(entry => entry.card)
  .sort((a, b) => compareDeckCards(a.card, b.card, selectedMaster.value?.faction)))
watch(counts, value => {
  if (!representativeCardIds.value.length) return
  const available = new Set(Object.entries(value).filter(([, count]) => count > 0).map(([id]) => id.toLowerCase()))
  const remaining = representativeCardIds.value.filter(id => available.has(id.toLowerCase()))
  if (remaining.length !== representativeCardIds.value.length) representativeCardIds.value = remaining
}, { deep: true, flush: 'sync' })
function toggleRepresentative(card: DeckCard) {
  if (!representativesEnabled.value) return
  const index = representativeCardIds.value.findIndex(id => id.toLowerCase() === card.id.toLowerCase())
  if (index >= 0) representativeCardIds.value = representativeCardIds.value.filter((_, i) => i !== index)
  else if (representativeCardIds.value.length < 3) representativeCardIds.value = [...representativeCardIds.value, card.id]
}
function representativeNumber(cardId: string) {
  const index = representativeCardIds.value.findIndex(id => id.toLowerCase() === cardId.toLowerCase())
  return index < 0 ? 0 : index + 1
}
const benchEntries = computed(() => Object.entries(benchCounts.value)
  .filter(([, count]) => count > 0)
  .map(([id, count]) => ({ card: byId.value.get(id)!, count }))
  .filter(entry => entry.card)
  .sort((a, b) => compareDeckCards(a.card, b.card, selectedMaster.value?.faction)))
const benchTotal = computed(() => benchEntries.value.reduce((sum, entry) => sum + entry.count, 0))
const moraleCards = computed(() => moraleIds.value.map(id => byId.value.get(id)).filter((card): card is DeckCard => Boolean(card)))

function restrictionFor(cardId: string) {
  return resolveDeckRestriction(cardId, masterId.value, operationsRestrictions.value)
}
function allowedCopies(card: DeckCard) {
  return effectiveDeckLimit(card, masterId.value)
}
function cardLegality(card: DeckCard) {
  const restriction = restrictionFor(card.id)
  if (!restriction) return 'allowed'
  return restriction.maxCopies <= 0 ? 'banned' : 'restricted'
}
function entryIssue(card: DeckCard, count: number) {
  if (selectedMaster.value && card.faction !== 'universal' && card.faction !== selectedMaster.value.faction) return '与当前主宰阵营不符'
  const limit = allowedCopies(card)
  if (count > limit) return `超过上限 ${limit}`
  return ''
}
function seasonEntryIssue(card: DeckCard) {
  const restriction = restrictionFor(card.id)
  if (!restriction) return ''
  const label = restriction.maxCopies === 0 ? '本赛季排位禁用' : `本赛季排位最多 ${restriction.maxCopies} 张`
  return restriction.reason ? `${label}（${restriction.reason}）` : label
}
function specificType(card: DeckCard) {
  return card.cardType === 'tactic' ? (card.isCounterTactic ? 'counter-tactic' : 'active-tactic') : cardTypeFilterKey(card.cardType)
}
function matchesCost(card: DeckCard, key: string) {
  if (key === 'all') return true
  if (key === 'printed-zero') return card.cost === 0
  if (key === 'unknown') return card.cost == null || !Number.isInteger(card.cost) || card.cost < 0
  const cost = filterableCardCost(card)
  return cost !== null && (key.endsWith('+') ? cost >= Number(key.slice(0, -1)) : cost === Number(key))
}
function filterPool(kind: 'type' | 'cost' | 'faction', value: string) {
  const filter = { type: typeFilter, cost: costFilter, faction: factionFilter }[kind]
  filter.value = filter.value === value ? 'all' : value
  catalogTab.value = 'main'
  setWorkspace('gallery')
  void nextTick(resetPoolPosition)
}
const filteredBaseCards = computed(() => {
  const keyword = query.value.trim().toLocaleLowerCase('zh-CN')
  const master = selectedMaster.value
  return mainCards.value.filter(card => {
    if (master && card.faction !== 'universal' && card.faction !== master.faction) return false
    if (factionFilter.value !== 'all' && card.faction !== factionFilter.value) return false
    if (typeFilter.value !== 'all' && cardTypeFilterKey(card.cardType) !== typeFilter.value && specificType(card) !== typeFilter.value) return false
    if (productFilters.value.length && !productFilters.value.some(product => cardProductLabels(card).includes(product))) return false
    if (!matchesCost(card, costFilter.value)) return false
    if (troopsFilter.value !== 'all') {
      const troops = card.troops ?? 0
      if (troopsFilter.value === '0-999' && troops >= 1000) return false
      if (troopsFilter.value === '1000-1999' && (troops < 1000 || troops >= 2000)) return false
      if (troopsFilter.value === '2000-2999' && (troops < 2000 || troops >= 3000)) return false
      if (troopsFilter.value === '3000+' && troops < 3000) return false
    }
    if (disasterFilter.value !== 'all' && (disasterFilter.value === 'none'
      ? !!card.disasterLevel
      : card.disasterLevel !== Number(disasterFilter.value))) return false
    if (legalityFilter.value !== 'all' && cardLegality(card) !== legalityFilter.value) return false
    return matchesCardLookup(card, keyword)
  }).sort((a, b) => {
    if (sortMode.value === 'name') return a.nameZh.localeCompare(b.nameZh, 'zh-CN')
    if (sortMode.value === 'cost') return (filterableCardCost(a) ?? 99) - (filterableCardCost(b) ?? 99) || a.number.localeCompare(b.number)
    if (sortMode.value === 'troops') return (b.troops ?? -1) - (a.troops ?? -1) || a.number.localeCompare(b.number)
    return a.number.localeCompare(b.number)
  })
})
interface PoolCardAppearance { key: string; card: DeckCard; art?: AlternateArt }
const filtered = computed<PoolCardAppearance[]>(() => filteredBaseCards.value.flatMap(card => [
  { key: `${card.id}:original`, card },
  ...ownedAlternateArts.value.filter(art => art.baseCardId === card.id)
    .map(art => ({ key: `${card.id}:${art.id}`, card, art })),
]))
const detailBody = ref<HTMLElement | null>(null)
const poolScroller = ref<HTMLElement | null>(null)
const poolFilters = ref<HTMLElement | null>(null)
const recallFilters = ref(false)
let previousPoolTop = 0
let poolScrollDistance = 0
let productSelectionChanged = false

// The narrow and short layouts use the same pane switcher and scroll container.
function poolScrollRoot() {
  return shouldOpenDeckEditorCardDetail(window.innerWidth, window.innerHeight) ? editorScrollContainer.value : poolScroller.value
}
function clearFilterRecall() {
  recallFilters.value = false
  previousPoolTop = 0
  poolScrollDistance = 0
}
function onPoolScroll(event: Event) {
  if (!poolFilters.value || mobilePane.value !== 'pool' || workspace.value !== 'gallery'
    || !shouldOpenDeckEditorCardDetail(window.innerWidth, window.innerHeight)) return
  const root = poolScrollRoot()
  if (!root || root !== event.currentTarget) return
  const top = Math.max(0, Math.min(root.scrollTop, root.scrollHeight - root.clientHeight))
  const delta = top - previousPoolTop
  previousPoolTop = top
  if (top <= 1) { clearFilterRecall(); return }
  if (!delta || editorModalOpen.value || poolSelectorOpen.value) return
  // A change of direction starts a new gesture. Ignore small reversals from touch inertia.
  poolScrollDistance = delta * poolScrollDistance < 0 ? delta : poolScrollDistance + delta
  if (poolScrollDistance <= -32) recallFilters.value = true
  if (poolScrollDistance >= 20 && !poolFilters.value.querySelector('input:focus, select:focus-visible')) recallFilters.value = false
}
watch([catalogTab, mobilePane, workspace, deckEditorPortrait], () => {
  poolSelectorOpen.value = false
  productSelectionChanged = false
  clearFilterRecall()
})
function finishPoolSelection() {
  poolSelectorOpen.value = false
  if (productSelectionChanged) resetPoolPosition()
  productSelectionChanged = false
  poolFilters.value?.querySelector<HTMLButtonElement>('.pool-selector-trigger')?.focus({ preventScroll: true })
}
watch(() => selected.value?.id, () => {
  if (detailBody.value) detailBody.value.scrollTop = 0
}, { flush: 'post' })

// Follow the visible catalog without changing the deck or opening a touch dialog.
const visiblePoolCards = computed(() => {
  if (catalogTab.value === 'main') return filteredBaseCards.value
  if (catalogTab.value === 'master') return masters.value
  return [...availableTrials.value, ...automaticExtraCards.value, ...derivedExtraCards.value]
})
watch(visiblePoolCards, cards => {
  if (mobileDetailOpen.value || workspace.value !== 'gallery') return
  if (!cards.some(card => card.id === selected.value?.id)) selected.value = cards[0] ?? null
})
function previewFocusedCard(event: FocusEvent, card: DeckCard) {
  if (!shouldOpenDeckEditorCardDetail(window.innerWidth, window.innerHeight)
    && (event.target as HTMLElement).matches(':focus-visible')) selected.value = card
}
const detailContext = computed(() => {
  const card = selected.value
  if (!card) return '卡牌信息'
  if (MAIN_DECK_TYPES.has(card.cardType) && !isDerivedSpecialCard(card))
    return `主牌库 · ${counts.value[card.id] ?? 0}/${allowedCopies(card)}`
  if (card.id === masterId.value) return '当前主宰'
  return cardTypeLabel(card.cardType, card.isCounterTactic)
})

// A changed filter must not leave the user halfway down an unrelated result set.
watch([query, typeFilter, factionFilter, costFilter, troopsFilter, disasterFilter, legalityFilter, productFilters, sortMode], () => {
  // Wait for multi-select to finish before returning to the first match.
  if (poolSelectorOpen.value) { productSelectionChanged = true; return }
  resetPoolPosition()
}, { flush: 'post' })
function resetPoolPosition() {
  if (workspace.value !== 'gallery' || catalogTab.value !== 'main' || mobilePane.value !== 'pool') return
  if (shouldOpenDeckEditorCardDetail(window.innerWidth, window.innerHeight)) {
    const root = poolScrollRoot()
    if (root) root.scrollTop = 0
    clearFilterRecall()
  } else {
    const grid = poolScroller.value?.querySelector<HTMLElement>('.deck-card-grid')
    if (grid) grid.scrollTop = 0
  }
}

const construction = computed(() => ({
  name: deckName.value, masterId: masterId.value,
  cardIds: entries.value.flatMap(entry => Array(entry.count).fill(entry.card.id)),
  moraleIds: moraleIds.value,
  specialIds: specialIds.value,
}))
const validation = computed(() => validateDeck(construction.value, catalog.value))
const seasonValidation = computed(() => validation.value ? ''
  : validateDeck(construction.value, catalog.value, operationsRestrictions.value))
const seasonAdvisory = computed(() => validation.value ? '' : !operationsPolicyLoaded.value
  ? '当前赛季排位可用性待确认'
  : seasonValidation.value ? `本赛季排位不可用：${seasonValidation.value}；仍可保存和公开`
    : '符合当前赛季构筑要求')
const costStatistics = computed(() => buildDeckCostStatistics(entries.value))
const curve = computed(() => costStatistics.value.curve)

const typeStats = computed(() => Object.entries(entries.value.reduce<Record<string, number>>((result, entry) => {
  const label = specificType(entry.card)
  result[label] = (result[label] ?? 0) + entry.count
  return result
}, {})).sort((a, b) => b[1] - a[1]))
const factionStats = computed(() => Object.entries(entries.value.reduce<Record<string, number>>((result, entry) => {
  const label = entry.card.faction
  result[label] = (result[label] ?? 0) + entry.count
  return result
}, {})).sort((a, b) => b[1] - a[1]))
interface DeckCopyPresentation {
  key: string
  card: DeckCard
  artId: string
  art?: AlternateArt
  label: string
  cardImageId: string
  legacyUrl?: string
}
function deckCopyPresentations(card: DeckCard, count = counts.value[card.id] ?? 0): DeckCopyPresentation[] {
  return normalizedAppearanceList(card.id, count).map((artId, index) => {
    const art = artId ? alternateArtsById.value.get(artId) : undefined
    return {
      key: `${card.id}:${index}:${artId || 'original'}`,
      card,
      artId,
      art,
      label: art ? `${art.artCode} · ${art.displayName}` : artId ? `异画 · ${artId}` : '原画',
      cardImageId: art?.cardImageId || (artId || card.id),
      legacyUrl: art ? (art.builtIn ? undefined : art.thumbnailUrl || art.imageUrl) : artId ? undefined : card.imageUrl,
    }
  })
}

function alternateAppearanceGroups(card: DeckCard, count = counts.value[card.id] ?? 0) {
  const groups = new Map<string, { presentation: DeckCopyPresentation; count: number }>()
  for (const presentation of deckCopyPresentations(card, count)) {
    if (!presentation.artId) continue
    const existing = groups.get(presentation.artId)
    if (existing) existing.count++
    else groups.set(presentation.artId, { presentation, count: 1 })
  }
  return [...groups.values()]
}
function originalAppearanceCount(card: DeckCard, count = counts.value[card.id] ?? 0) {
  return deckCopyPresentations(card, count).filter(presentation => !presentation.artId).length
}
const mainDeckCopies = computed(() => entries.value.flatMap(entry => deckCopyPresentations(entry.card, entry.count)))
const eligibleMainDeckCopies = computed(() => normalOpeningHandCopies(mainDeckCopies.value, copy => copy.card))
const openingHand = computed(() => {
  const copies = new Map(mainDeckCopies.value.map(copy => [copy.key, copy]))
  return openingHandIds.value.map(key => copies.get(key)).filter((copy): copy is DeckCopyPresentation => Boolean(copy))
})
const handDeal = ref<Deal>()
const exchangeSelection = ref<number[]>([])
const useRing = ref(false)
const useHammer = ref(false)
const hasRing = computed(() => eligibleMainDeckCopies.value.some(copy => copy.card.id === 'S02-0305'))
const hasHammer = computed(() => masterId.value === 'S02-03M1' && eligibleMainDeckCopies.value.some(copy => copy.card.id === 'S02-0301'))
const handSize = computed(() => hasRing.value && useRing.value ? 4 : 6)
const handAvailable = computed(() => eligibleMainDeckCopies.value.length >= handSize.value + (handSize.value === 4 ? 1 : 0))
const practiceSource = computed(() => JSON.stringify([masterId.value, eligibleMainDeckCopies.value.map(copy => copy.key)]))
watch(practiceSource, () => {
  useRing.value = false
  useHammer.value = false
  openingHandIds.value = []
}, { flush: 'sync' })
watch(openingHandIds, ids => {
  if (!ids.length) {
    handDeal.value = undefined
    exchangeSelection.value = []
  }
}, { flush: 'sync' })

function openingHandMeta(copy: DeckCopyPresentation, index: number) {
  const deal = handDeal.value
  if (deal?.exchanged) return `第 ${index + 1} 张 · 调度结束`
  if (deal?.fixed === copy.key) return '指定起始牌'
  const pool = eligibleMainDeckCopies.value.filter(c => c.key !== deal?.relic && c.key !== deal?.fixed)
  const count = pool.filter(c => c.card.id === copy.card.id).length
  return `第 ${index + 1} 张 · 首抽约 ${Math.round(count / Math.max(1, pool.length) * 100)}%`
}
function setWorkspace(next: 'gallery' | 'stats' | 'hand' | 'content') {
  workspace.value = next
  mobilePane.value = next === 'gallery' ? 'pool' : 'insights'
  if (next === 'hand' && !openingHandIds.value.length) redrawOpeningHand()
}

function publicDeckUrl(reference = publicationCode.value) {
  if (!reference || typeof window === 'undefined') return ''
  return new URL(router.resolve({ name: 'public-deck-detail', params: { deckId: reference } }).href, window.location.origin).href
}
async function resolvePublishedDeck() {
  if ((!publicationId.value && !publicationCode.value) || !publicationVersion.value) return null
  const context = editorContext()
  try {
    const published = publicationCode.value
      ? await publicDeckApi.get(publicationCode.value)
      : (await publicDeckApi.list()).find(item => item.id === publicationId.value) ?? null
    if (!isCurrentEditorContext(context) || !published || !matchesPublishedDeckReference(currentDeck(), published, platformState.account?.id)) return null
    publicationId.value = published.id
    publicationCode.value = publicDeckRouteReference(published)
    return published
  } catch { return null }
}
async function verifiedPublicDeckUrl() {
  const published = await resolvePublishedDeck()
  return published ? publicDeckUrl(publicDeckRouteReference(published)) : ''
}
function setMobilePane(next: 'pool' | 'deck' | 'insights') {
  mobilePane.value = next
  if (next === 'pool') workspace.value = 'gallery'
  if (next === 'insights' && workspace.value !== 'stats' && workspace.value !== 'hand') setWorkspace('stats')
}
function setOpeningDeal(deal: Deal) {
  handDeal.value = deal
  exchangeSelection.value = []
  openingHandIds.value = deal.hand
}
function redrawOpeningHand() {
  setOpeningDeal(dealOpeningHand(eligibleMainDeckCopies.value, masterId.value, useRing.value, useHammer.value))
}
function toggleExchange(index: number) {
  const chosen = exchangeSelection.value
  exchangeSelection.value = chosen.includes(index) ? chosen.filter(i => i !== index) : [...chosen, index]
}
function confirmExchange() {
  const deal = handDeal.value
  if (!deal || deal.exchanged || !deal.hand.length || exchangeSelection.value.length > deal.library.length) return
  setOpeningDeal(exchangeOpeningHand(deal, exchangeSelection.value))
}
function toggleSection(section: DeckSection) {
  collapsedSections.value = { ...collapsedSections.value, [section]: !collapsedSections.value[section] }
}
function shouldOpenDeckEditorCardDetail(width: number, height: number) {
  return width <= 820 || (width <= 900 && height <= 520) || (width <= 960 && height <= 480)
}
function inspectAppearance(entry: PoolCardAppearance) {
  selectCard(entry.card)
  if (mobileDetailOpen.value) detailEntry.value = entry
}
function selectCard(card: DeckCard) {
  detailEntry.value = null
  selected.value = card
  if (shouldOpenDeckEditorCardDetail(window.innerWidth, window.innerHeight)) mobileDetailOpen.value = true
}

async function chooseMobileSavedDeck(deck: EditorSavedDeck) {
  if (await requestLoadDeck(deck, () => mobileSavedDecksOpen.value)) mobileSavedDecksOpen.value = false
}

function closeEditorDialogOnEscape(event: KeyboardEvent) {
  if (event.key === 'Escape' && !editorModalOpen.value && secondaryActionsOpen.value) {
    secondaryActionsOpen.value = false
    document.querySelector<HTMLButtonElement>('.deck-builder-topbar .more-actions-trigger')?.focus()
    return
  }
  if (event.key === 'Tab' && editorModalOpen.value) {
    const mask = document.querySelector<HTMLElement>('.deck-builder-shell .builder-modal-mask')
    if (!mask) return // The public-content picker owns its Teleport focus ring.
    const focusable = [...(mask?.querySelectorAll<HTMLElement>('button:not(:disabled),input:not(:disabled),select:not(:disabled),textarea:not(:disabled),a[href],[tabindex="0"]') ?? [])]
      .filter(element => element.getClientRects().length > 0)
    const first = focusable[0], last = focusable[focusable.length - 1]
    if (!first || !last) { event.preventDefault(); return }
    if (first && last && (!mask?.contains(document.activeElement) || event.shiftKey && document.activeElement === first || !event.shiftKey && document.activeElement === last)) {
      event.preventDefault()
      ;(event.shiftKey ? last : first).focus({ preventScroll: true })
    }
    return
  }
  if (event.key !== 'Escape') return
  event.stopPropagation()
  checkOpen.value = false
  compareOpen.value = false
  mobileSavedDecksOpen.value = false
  mobileDetailOpen.value = false
  secondaryActionsOpen.value = false
  if (!deletingDeck.value) closePendingDelete()
  if (deckImageUrl.value) closeDeckImage()
}

function closeFileMenuOnExit(event: FocusEvent) {
  if (event.relatedTarget instanceof Node && !(event.currentTarget as HTMLElement).contains(event.relatedTarget))
    secondaryActionsOpen.value = false
}

function openEditorSettings(event?: Event) {
  settingsOpener.value = rememberSettingsOpener(event)
  secondaryActionsOpen.value = false
  settingsOpen.value = true
}
function editorSettingsFallback() {
  return document.querySelector<HTMLElement>('.deck-builder-shell .more-actions-trigger')
}
function closeEditorSettings() {
  void closeSettingsAndRestore(() => { settingsOpen.value = false }, settingsOpener.value, editorSettingsFallback())
}
function openEditorFeedback() {
  void openBugFeedbackFromSettings(() => { settingsOpen.value = false }, settingsOpener.value, editorSettingsFallback())
}

onMounted(() => window.addEventListener('keydown', closeEditorDialogOnEscape))

function chooseMaster(id: string) {
  masterId.value = id
  const master = byId.value.get(id)
  const next: Record<string, number> = {}
  Object.entries(counts.value).forEach(([cardId, count]) => {
    const card = byId.value.get(cardId)
    if (card && master && (card.faction === 'universal' || card.faction === master.faction)) next[cardId] = count
  })
  counts.value = next
  benchCounts.value = Object.fromEntries(Object.entries(benchCounts.value).filter(([cardId]) => {
    const card = byId.value.get(cardId)
    return card && master && (card.faction === 'universal' || card.faction === master.faction)
  }))
  alternateArtCopies.value = Object.fromEntries(Object.entries(alternateArtCopies.value)
    .filter(([cardId]) => Boolean(next[cardId])))
  alternateArtSelections.value = Object.fromEntries(Object.entries(alternateArtSelections.value)
    .filter(([cardId]) => !MAIN_DECK_TYPES.has(byId.value.get(cardId)?.cardType ?? '') || Boolean(next[cardId])))
  const capacity = trialCapacityForMaster(master)
  specialIds.value = specialIds.value.filter(specialId => {
    const card = byId.value.get(specialId)
    return card?.cardType === 'trial' && card.faction === master?.faction
  }).slice(0, capacity)
  catalogTab.value = 'main'
  openingHandIds.value = []
}
function chooseMasterAppearance(entry: PoolCardAppearance) {
  chooseMaster(entry.card.id)
  selectAlternateArt(entry.card.id, entry.art?.id ?? '')
  selected.value = entry.card
}

function toggleTrial(card: DeckCard) {
  if (specialIds.value.includes(card.id)) {
    specialIds.value = specialIds.value.filter(id => id !== card.id)
    return
  }
  if (specialIds.value.length >= trialCapacity.value) {
    notice.value = `该主宰的试炼区只能携带 ${trialCapacity.value} 张`
    return
  }
  specialIds.value = [...specialIds.value, card.id]
  selected.value = card
  notice.value = ''
}

function normalizedAppearanceList(cardId: string, count = counts.value[cardId] || 0) {
  const explicit = [...(alternateArtCopies.value[cardId] ?? [])].slice(0, count)
  if (!explicit.length && alternateArtSelections.value[cardId]) return Array(count).fill(alternateArtSelections.value[cardId]) as string[]
  while (explicit.length < count) explicit.push('')
  return explicit
}

function appearanceCount(entry: PoolCardAppearance) {
  const artId = entry.art?.id ?? ''
  return normalizedAppearanceList(entry.card.id).filter(value => value === artId).length
}

function addCardAppearance(card: DeckCard, artId = '') {
  if (!selectedMaster.value) { notice.value = '请先选择主宰'; return }
  const count = counts.value[card.id] || 0
  const limit = allowedCopies(card)
  if (count >= limit) { notice.value = `${card.nameZh} 的原画与异画合计最多 ${limit} 张`; return }
  if (!doesNotCountTowardMainDeck(card) && totalCards.value >= 50) { notice.value = '主牌库最多 50 张'; return }
  const copies = normalizedAppearanceList(card.id, count)
  copies.push(artId)
  alternateArtCopies.value = { ...alternateArtCopies.value, [card.id]: copies }
  const selections = { ...alternateArtSelections.value }; delete selections[card.id]; alternateArtSelections.value = selections
  counts.value = { ...counts.value, [card.id]: count + 1 }
  selected.value = card
  openingHandIds.value = []
  notice.value = ''
}

function add(card: DeckCard) { addCardAppearance(card) }
const labCopies = computed(() => eligibleMainDeckCopies.value.map(copy => copy.card))
const labPool = computed(() => mainCards.value.filter(card => isNormalOpeningHandCard(card)
  && (card.faction === 'universal' || card.faction === selectedMaster.value?.faction)))
async function sandboxLab(out: string, into: string, amount: number) {
  const context = editorContext(), revision = editorContentRevision.value
  if (!context.accountId || !context.token || historyBusy.value) return
  try {
    const copy = makeLabTrial(currentDeck(), out, into, amount)
    const issue = validateDeck(copy, catalog.value)
    if (issue) { notice.value = issue; return }
    if (hasUnsavedChanges.value) await saveLocalDraft()
    if (!isCurrentEditorContext(context) || hasUnsavedChanges.value || revision !== editorContentRevision.value) return
    const lab = stageLabTrial(context.accountId, context.token, copy)
    await router.push({ name: 'sandbox', query: { lab } })
  } catch (error) {
    if (isCurrentEditorContext(context)) notice.value = mutationError(error, '无法带入测试沙盒')
  }
}
function swapLabCopies(out: string, into: string, amount: number) {
  const card = labPool.value.find(c => c.id === into)
  if (!card || !selectedMaster.value || historyBusy.value || out === into || !Number.isSafeInteger(amount)
    || amount < 1 || totalCards.value > 50 || !labPool.value.some(c => c.id === out)
    || amount > (counts.value[out] ?? 0) || amount + (counts.value[into] ?? 0) > allowedCopies(card)) return
  for (let i = 0; i < amount; i++) remove(out)
  for (let i = 0; i < amount; i++) add(card)
  redrawOpeningHand()
  notice.value = '已应用试配，可撤销'
}
function addAppearance(entry: PoolCardAppearance) { addCardAppearance(entry.card, entry.art?.id ?? '') }

function remove(id: string) {
  const count = counts.value[id] || 0
  const copies = normalizedAppearanceList(id, count)
  copies.pop()
  const next = { ...counts.value }
  if ((next[id] || 0) <= 1) delete next[id]
  else next[id]--
  counts.value = next
  const nextCopies = { ...alternateArtCopies.value }
  if (copies.some(Boolean)) nextCopies[id] = copies
  else delete nextCopies[id]
  alternateArtCopies.value = nextCopies
  openingHandIds.value = []
}

function addToBench(card: DeckCard) {
  if (!selectedMaster.value) { notice.value = '请先选择主宰'; return }
  if (card.faction !== 'universal' && card.faction !== selectedMaster.value.faction) { notice.value = `${card.nameZh} 与当前主宰阵营不符`; return }
  const count = benchCounts.value[card.id] ?? 0
  const limit = effectiveDeckLimit(card, masterId.value)
  if (count >= limit) { notice.value = `${card.nameZh} 的备选区最多保存 ${limit} 张`; return }
  if (benchTotal.value >= 200) { notice.value = '备选区最多保存 200 张卡牌'; return }
  benchCounts.value = { ...benchCounts.value, [card.id]: count + 1 }
  notice.value = `已将《${card.nameZh}》加入备选区`
}

function removeFromBench(cardId: string) {
  const next = { ...benchCounts.value }
  if ((next[cardId] ?? 0) <= 1) delete next[cardId]
  else next[cardId]--
  benchCounts.value = next
}

function moveBenchToMain(card: DeckCard) {
  const before = counts.value[card.id] ?? 0
  addCardAppearance(card)
  if ((counts.value[card.id] ?? 0) > before) removeFromBench(card.id)
}

function removeAppearance(entry: PoolCardAppearance) {
  const count = counts.value[entry.card.id] || 0
  if (!count) return
  const artId = entry.art?.id ?? ''
  const copies = normalizedAppearanceList(entry.card.id, count)
  const index = copies.lastIndexOf(artId)
  if (index < 0) return
  selected.value = entry.card
  copies.splice(index, 1)
  const nextCounts = { ...counts.value }
  if (count <= 1) delete nextCounts[entry.card.id]
  else nextCounts[entry.card.id] = count - 1
  counts.value = nextCounts
  const nextCopies = { ...alternateArtCopies.value }
  if (copies.some(Boolean)) nextCopies[entry.card.id] = copies
  else delete nextCopies[entry.card.id]
  alternateArtCopies.value = nextCopies
  notice.value = ''
}

function newDeck() {
  draftConflict.value = false
  deckReadSequence++
  deckReadBusy.value = false
  editorDocumentEpoch++
  publicationVersion.value = null
  publicationId.value = ''
  publicationCode.value = ''
  activeDeckName.value = null
  activeDeckId.value = null
  activeDeckRevision.value = null
  deckName.value = '新牌库'
  masterId.value = ''
  counts.value = {}
  representativeCardIds.value = []
  benchCounts.value = {}
  specialIds.value = []
  alternateArtSelections.value = {}
  alternateArtCopies.value = {}
  openingHandIds.value = []
  selected.value = mainCards.value[0] ?? null
  persistedContentRevision.value = editorContentRevision.value
  restoredLocalDraft.value = false
  notice.value = '已新建空白牌库'
}

function draftScopeFor(accountId: string | null | undefined) { return transactionalDraftScope(accountId) }

function draftScope() { return draftScopeFor(platformState.account?.id) }

async function refreshLocalDraft() {
  const context = editorContext()
  try {
    const entries = await readTransactionalDeckDrafts(draftScope())
    if (!isCurrentEditorContext(context)) return
    draftEntries.value = entries
    if (!entries.some(item => item.slot === selectedDraftSlot.value)) selectedDraftSlot.value = entries[0]?.slot ?? ''
    localDraft.value = localDraftEntry.value?.draft ?? null
    legacySources.value = loadLegacyDeckImports()
    if (!legacySources.value.some(item => item.id === legacySourceId.value)) legacySourceId.value = legacySources.value[0]?.id ?? ''
  } catch (error) {
    if (!isCurrentEditorContext(context)) return
    localDraft.value = null
    notice.value = `无法读取本地草稿：${mutationError(error, '请检查浏览器存储')}`
  }
}

function confirmDiscardChanges() {
  if (pendingAccountDrafts.size) { notice.value = '原账号草稿尚未确认暂存，请先完成本机保存再离开编辑器'; return false }
  return !hasUnsavedChanges.value || window.confirm('当前修改尚未保存。继续操作会丢失这些修改；可先取消并暂存本地草稿。确定继续？')
}

function requestNewDeck() {
  if (!confirmDiscardChanges()) return
  newDeck()
  secondaryActionsOpen.value = false
}

async function requestLoadDeck(deck: EditorSavedDeck, actionCurrent: () => boolean = () => true) {
  if (deckReadBusy.value || deckMutationBusy.value || deletingDeck.value || !confirmDiscardChanges()) return false
  const call = ++deckReadSequence
  const context = editorContext(), revision = editorContentRevision.value
  const current = () => call === deckReadSequence && isCurrentEditorContext(context)
    && editorContentRevision.value === revision && actionCurrent()
  deckReadBusy.value = true
  try {
    const body = authenticatedEditor.value
      ? await loadPrivateDeckBody({ id: deck.id ?? '', revision: deck.revision ?? 0 }, current)
      : 'counts' in deck ? null : deck
    if (!body || !current()) return false
    const cache = loadSavedDecks()
    if (!current()) return false
    loadDeck(body, true)
    savedDecks.value = cache
    return true
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error)) notice.value = mutationError(error, '牌库暂不可载入，请刷新列表后重试')
    return false
  } finally { if (call === deckReadSequence) deckReadBusy.value = false }
}

async function saveLocalDraft(recovery = false) {
  if (deckMutationBusy.value || deletingDeck.value || draftBusy.value) return
  const asRecovery = recovery === true
  if (asRecovery && (!draftConflict.value || !window.confirm('将当前构筑另存为恢复草稿？原有草稿会完整保留，不会被覆盖。'))) return
  const context = editorContext(), contentRevision = editorContentRevision.value
  draftBusy.value = true
  try {
    const scope = draftScope()
    if (!asRecovery && localDraft.value && (localDraft.value.baseDeckName !== activeDeckName.value
      || localDraft.value.deck.name !== deckName.value.trim())
      && !window.confirm('本账号已有另一份本地草稿。要用当前构筑覆盖它吗？')) return
    const saved = await writeTransactionalDeckDraft(scope, currentDeck(), activeDeckName.value,
      activeDeckId.value, activeDeckRevision.value, localDraftEntry.value, asRecovery)
    if (!isCurrentEditorContext(context)) return
    draftConflict.value = false
    selectedDraftSlot.value = saved.slot
    await refreshLocalDraft()
    if (!isCurrentEditorContext(context) || editorContentRevision.value !== contentRevision) return
    persistedContentRevision.value = contentRevision
    restoredLocalDraft.value = true
    secondaryActionsOpen.value = false
    notice.value = '已暂存到本机；草稿尚未同步到牌库，不能用于对战或公开'
  } catch (error) {
    if (isCurrentEditorContext(context)) {
      draftConflict.value = Boolean(error && typeof error === 'object' && 'kind' in error && error.kind === 'conflict')
      notice.value = `本地草稿暂存失败：${mutationError(error, '请检查浏览器存储空间')}`
    }
  } finally { draftBusy.value = false }
}

async function restoreLocalDraft() {
  if (draftBusy.value || !confirmDiscardChanges()) return
  const context = editorContext(), contentRevision = editorContentRevision.value
  try {
    const slot = localDraftEntry.value?.slot
    const entries = await readTransactionalDeckDrafts(draftScope())
    if (!isCurrentEditorContext(context) || editorContentRevision.value !== contentRevision) return
    draftEntries.value = entries
    const draft = slot ? entries.find(item => item.slot === slot)?.draft : entries[0]?.draft
    if (slot && !draft) {
      selectedDraftSlot.value = ''
      localDraft.value = entries[0]?.draft ?? null
      notice.value = '所选草稿已被删除，请重新选择。当前构筑保持不变。'
      return
    }
    if (!draft) { localDraft.value = null; notice.value = '本账号没有可恢复的本地草稿'; return }
    const cardIds = [draft.deck.masterId, ...draft.deck.cardIds, ...(draft.deck.specialIds ?? []), ...(draft.deck.benchIds ?? [])].filter(Boolean)
    if (cardIds.some(id => !byId.value.has(id))) throw new Error('草稿含当前卡池中不存在的卡牌，已保留原草稿')
    loadDeck(draft.deck, true)
    // 草稿内容必须携带当时的基线；不能借用最新缓存的版本号绕过冲突保护。
    activeDeckName.value = draft.baseDeckName
    activeDeckId.value = draft.baseDeckId ?? draft.deck.id ?? null
    activeDeckRevision.value = draft.baseDeckRevision ?? draft.deck.revision ?? null
    localDraft.value = draft
    restoredLocalDraft.value = true
    persistedContentRevision.value = editorContentRevision.value
    secondaryActionsOpen.value = false
    notice.value = '已恢复本地草稿；完成构筑并保存牌库后才能用于对战或公开'
  } catch (error) {
    if (isCurrentEditorContext(context)) notice.value = `本地草稿恢复失败：${mutationError(error, '请检查浏览器存储')}`
  }
}

async function clearCurrentDraftAfterServerSave() {
  const context = editorContext(), contentRevision = editorContentRevision.value
  try {
    if (!restoredLocalDraft.value) {
      persistedContentRevision.value = editorContentRevision.value
      return
    }
    const cleared = localDraftEntry.value
    if (cleared) await clearTransactionalDeckDraft(draftScope(), cleared)
    if (!isCurrentEditorContext(context)) return
    draftEntries.value = draftEntries.value.filter(item => item.slot !== cleared?.slot)
    if (!draftEntries.value.some(item => item.slot === selectedDraftSlot.value)) selectedDraftSlot.value = draftEntries.value[0]?.slot ?? ''
    localDraft.value = localDraftEntry.value?.draft ?? null
    restoredLocalDraft.value = false
  } catch {
    if (!isCurrentEditorContext(context)) return
    // The authoritative save succeeded; keep the local copy visible for manual cleanup.
    refreshLocalDraft()
  }
  if (isCurrentEditorContext(context) && editorContentRevision.value === contentRevision) persistedContentRevision.value = contentRevision
}

function warnBeforeUnload(event: BeforeUnloadEvent) {
  if (!hasUnsavedChanges.value && !pendingAccountDrafts.size) return
  event.preventDefault()
  event.returnValue = ''
}

onBeforeRouteLeave(() => confirmDiscardChanges())

function currentDeck(): SavedL12Deck {
  return {
    id: activeDeckId.value ?? undefined, revision: activeDeckRevision.value ?? undefined,
    publicationId: publicationVersion.value ? publicationId.value : null, publicationVersion: publicationVersion.value,
    name: deckName.value.trim(), masterId: masterId.value,
    cardIds: entries.value.flatMap(entry => Array(entry.count).fill(entry.card.id)),
    moraleIds: moraleIds.value, specialIds: [...specialIds.value], updatedAt: new Date().toISOString(),
    benchIds: benchEntries.value.flatMap(entry => Array(entry.count).fill(entry.card.id)),
    ...(representativesEnabled.value ? { representativeCardIds: [...representativeCardIds.value] } : {}),
    alternateArtSelections: { ...alternateArtSelections.value },
    alternateArtCopies: Object.fromEntries(Object.entries(alternateArtCopies.value).map(([id, values]) => [id, [...values]])),
  }
}

function mutationError(error: unknown, fallback: string) {
  return error instanceof Error ? error.message : fallback
}

function canSaveCurrentDeck() {
  if (activeDeckName.value && (!activeDeckId.value || !activeDeckRevision.value)) {
    notice.value = '无法确认这份草稿的原牌库版本，请另存为牌库'
    return false
  }
  return true
}

async function onSave() {
  if (validation.value) { notice.value = validation.value; return }
  if (deckMutationBusy.value || deletingDeck.value || !canSaveCurrentDeck()) return
  deckMutationBusy.value = true
  const deck = currentDeck()
  const requestedRevision = editorContentRevision.value
  const context = editorContext()
  try {
    const saved = await saveDeck(deck)
    if (!isCurrentEditorContext(context)) return
    savedDecks.value = loadSavedDecks()
    refreshSavedDirectoryAfterMutation()
    const editorUnchanged = editorContentRevision.value === requestedRevision
    activeDeckName.value = saved.name
    activeDeckId.value = saved.id ?? null
    activeDeckRevision.value = saved.revision ?? null
    if (editorUnchanged) {
      deckName.value = saved.name
      await clearCurrentDraftAfterServerSave()
      void router.replace({ query: { ...route.query, deck: saved.name, deckId: saved.id } })
    }
    if (editorUnchanged) {
      notice.value = `已保存〈${saved.name}〉，可在房间中选择`
    }
  } catch (error) {
    if (isCurrentEditorContext(context) && deckErrorBelongsToCurrentAccount(error)) notice.value = error && typeof error === 'object' && 'serverConfirmed' in error && error.serverConfirmed === true
        ? mutationError(error, '请稍后重试') : `牌库保存失败：${mutationError(error, '请稍后重试')}`
  } finally {
    deckMutationBusy.value = false
  }
}

async function onSaveAs() {
  if (validation.value) { notice.value = validation.value; return }
  if (deckMutationBusy.value || deletingDeck.value) return
  const base = `${deckName.value.trim()} 副本`
  const source = currentDeck()
  const requestedRevision = editorContentRevision.value
  const context = editorContext()
  deckMutationBusy.value = true
  try {
    const current = () => isCurrentEditorContext(context) && editorContentRevision.value === requestedRevision
    const name = await uniqueDeckCopyName(base, current)
    if (!current()) return
    const deck = { ...source, id: undefined, revision: undefined, name, publicationId: null, publicationVersion: null }
    const saved = await saveDeck(deck)
    if (!isCurrentEditorContext(context)) return
    savedDecks.value = loadSavedDecks()
    refreshSavedDirectoryAfterMutation()
    if (editorContentRevision.value === requestedRevision) {
      publicationId.value = ''
      publicationCode.value = ''
      publicationVersion.value = null
      activeDeckName.value = saved.name
      activeDeckId.value = saved.id ?? null
      activeDeckRevision.value = saved.revision ?? null
      deckName.value = saved.name
      await clearCurrentDraftAfterServerSave()
      void router.replace({ query: { ...route.query, deck: saved.name, deckId: saved.id } })
      notice.value = `已另存为〈${saved.name}〉`
    }
  } catch (error) {
    if (isCurrentEditorContext(context) && deckErrorBelongsToCurrentAccount(error)) notice.value = error && typeof error === 'object' && 'serverConfirmed' in error && error.serverConfirmed === true
        ? mutationError(error, '请稍后重试') : `牌库另存失败：${mutationError(error, '请稍后重试')}`
  } finally {
    deckMutationBusy.value = false
  }
}

async function publishCurrentDeck() {
  if (!platformState.account) { notice.value = '请先登录账号，再公开牌库'; return }
  if (validation.value) { notice.value = validation.value; return }
  if (deckMutationBusy.value || deletingDeck.value || !canSaveCurrentDeck()) return
  deckMutationBusy.value = true
  const requestedRevision = editorContentRevision.value
  const publishedId = publicationId.value
  const context = editorContext()
  try {
    const deck = currentDeck()
    const saved = await saveDeck(deck)
    if (!isCurrentEditorContext(context)) return
    savedDecks.value = loadSavedDecks()
    const result = await publicDeckApi.publish(saved, publishedId || undefined)
    if (!isCurrentEditorContext(context)) return
    const published = await saveDeck({ ...saved, publicationId: result.deck.publicationId,
      publicationVersion: result.deck.publicationVersion })
    if (!isCurrentEditorContext(context)) return
    savedDecks.value = loadSavedDecks()
    refreshSavedDirectoryAfterMutation()
    activeDeckName.value = published.name
    activeDeckId.value = published.id ?? null
    activeDeckRevision.value = published.revision ?? null
    if (editorContentRevision.value === requestedRevision) {
      deckName.value = saved.name
      publicationId.value = result.id
      publicationCode.value = publicDeckRouteReference(result)
      publicationVersion.value = result.deck.publicationVersion ?? null
      await router.replace({ query: { ...route.query, deck: saved.name,
        deckId: published.id, published: publicationCode.value } })
      await clearCurrentDraftAfterServerSave()
      notice.value = publishedId ? `已更新公开牌库〈${saved.name}〉` : `已公开〈${saved.name}〉，后续可从此处更新公开版本`
    }
  } catch (error) {
    if (isCurrentEditorContext(context) && deckErrorBelongsToCurrentAccount(error)) notice.value = error instanceof Error ? error.message : '公开牌库失败'
  } finally {
    deckMutationBusy.value = false
  }
}

function loadDeck(deck: SavedL12Deck, preservePublication = false) {
  notice.value = ''
  draftConflict.value = false
  editorDocumentEpoch++
  if (!preservePublication || deck.publicationId) publicationId.value = deck.publicationId || ''
  publicationCode.value = ''
  publicationVersion.value = deck.publicationVersion ?? null
  activeDeckName.value = deck.name
  activeDeckId.value = deck.id ?? null
  activeDeckRevision.value = deck.revision ?? null
  deckName.value = deck.name
  masterId.value = deck.masterId
  const next: Record<string, number> = {}
  deck.cardIds.forEach(id => next[id] = (next[id] || 0) + 1)
  counts.value = next
  representativeCardIds.value = [...(deck.representativeCardIds ?? [])].filter(id => Object.keys(next).some(main => main.toLowerCase() === id.toLowerCase()))
  const nextBench: Record<string, number> = {}
  ;(deck.benchIds ?? []).forEach(id => nextBench[id] = (nextBench[id] ?? 0) + 1)
  benchCounts.value = nextBench
  specialIds.value = [...(deck.specialIds ?? [])]
  const nextSelections = { ...(deck.alternateArtSelections ?? {}) }
  const nextCopies = Object.fromEntries(Object.entries(deck.alternateArtCopies ?? {}).map(([id, values]) => [id, [...values]]))
  Object.entries(nextSelections).forEach(([cardId, artId]) => {
    const card = byId.value.get(cardId)
    if (!card || !MAIN_DECK_TYPES.has(card.cardType) || nextCopies[cardId]) return
    nextCopies[cardId] = Array(next[cardId] || 0).fill(artId)
    delete nextSelections[cardId]
  })
  Object.entries(next).forEach(([cardId, count]) => {
    if (!nextCopies[cardId]) return
    nextCopies[cardId] = nextCopies[cardId].slice(0, count)
    while (nextCopies[cardId].length < count) nextCopies[cardId].push('')
  })
  alternateArtSelections.value = nextSelections
  alternateArtCopies.value = nextCopies
  openingHandIds.value = []
  persistedContentRevision.value = editorContentRevision.value
  restoredLocalDraft.value = false
  if (publicationId.value) void resolvePublishedDeck()
}

function selectAlternateArt(cardId: string, artId: string) {
  const next = { ...alternateArtSelections.value }
  if (artId) next[cardId] = artId
  else delete next[cardId]
  alternateArtSelections.value = next
}

function requestDelete(target?: EditorSavedDeck) {
  if (deckReadBusy.value || deckMutationBusy.value || deletingDeck.value) return
  const deck = target ?? Object.values(savedDecks.value).find(item => item.id && item.id === activeDeckId.value)
    ?? (activeDeckName.value ? savedDecks.value[activeDeckName.value] : undefined)
  if (!deck) { notice.value = '当前不是已保存牌库'; return }
  pendingDeleteDeck.value = deck
  pendingDeleteName.value = deck.name
}

function closePendingDelete() {
  pendingDeleteName.value = ''
  pendingDeleteDeck.value = null
}

async function confirmDelete() {
  const deck = pendingDeleteDeck.value
  if (!deck || deletingDeck.value || deckMutationBusy.value) return
  const deletingActiveDeck = deck.id ? activeDeckId.value === deck.id : activeDeckName.value === deck.name
  const context = editorContext()
  const contentRevision = editorContentRevision.value
  if (deletingActiveDeck && !confirmDiscardChanges()) return
  deletingDeck.value = true
  try {
    const current = () => isCurrentEditorContext(context) && editorContentRevision.value === contentRevision
      && pendingDeleteDeck.value === deck && Boolean(pendingDeleteName.value)
    const body = authenticatedEditor.value
      ? await loadPrivateDeckBody({ id: deck.id ?? '', revision: deck.revision ?? 0 }, current)
      : 'counts' in deck ? null : deck
    if (!body || !current()) return
    await deleteDeck(body)
    if (!isCurrentEditorContext(context)) return
    savedDecks.value = loadSavedDecks()
    refreshSavedDirectoryAfterMutation()
    const preservedChanges = deletingActiveDeck && editorContentRevision.value !== contentRevision
    if (deletingActiveDeck && !preservedChanges) newDeck()
    notice.value = preservedChanges
      ? `已删除〈${deck.name}〉；当前修改仍保留，可暂存草稿或另存为牌库` : `已删除〈${deck.name}〉`
    closePendingDelete()
  } catch (error) {
    if (isCurrentEditorContext(context) && deckErrorBelongsToCurrentAccount(error)) notice.value = error && typeof error === 'object' && 'serverConfirmed' in error && error.serverConfirmed === true
        ? mutationError(error, '请稍后重试') : `删除〈${deck.name}〉失败：${mutationError(error, '请稍后重试')}`
  } finally {
    deletingDeck.value = false
  }
}

function resetFilters() {
  query.value = ''
  typeFilter.value = factionFilter.value = costFilter.value = troopsFilter.value = disasterFilter.value = legalityFilter.value = 'all'
  productFilters.value = []
  sortMode.value = 'number'
}

function toggleProductFilter(product: string) {
  productFilters.value = productFilters.value.includes(product)
    ? productFilters.value.filter(value => value !== product)
    : [...productFilters.value, product]
}

function closeDeckImage() {
  imageSession.close()
  generatingDeckImage.value = false
}

async function generateDeckImage() {
  if (validation.value) { notice.value = validation.value; return }
  generatingDeckImage.value = true
  const context = editorContext(), revision = editorContentRevision.value
  const request = imageSession.begin(() => isCurrentEditorContext(context) && revision === editorContentRevision.value)
  try {
    const deck = currentDeck()
    const publicUrl = await verifiedPublicDeckUrl()
    if (!request.current()) return
    const presentationDeck = publicUrl
      ? { ...deck, alternateArtSelections: {}, alternateArtCopies: {} }
      : deck
    const imageBlob = await createDeckImageBlob(presentationDeck, catalog.value, {
      publicUrl,
      alternateArts: publicUrl ? [] : ownedAlternateArts.value,
    })
    request.publish(deck, imageBlob)
  } catch (error) {
    if (request.current() && deckErrorBelongsToCurrentAccount(error)) notice.value = error instanceof Error ? error.message : '牌库图生成失败'
  } finally {
    if (request.latest()) generatingDeckImage.value = false
  }
}

async function saveGeneratedDeckImage() {
  const preview = imagePreview.value
  if (!preview) return
  await downloadDeckImage(preview.deck, catalog.value, preview.blob)
}

onBeforeUnmount(() => {
  editorAlive = false
  directoryReadSequence++
  deckReadSequence++
  editorAccountEpoch++
  ownedArtRequest++
  window.removeEventListener('l12-resource-alternateArtNotifications', onAlternateArtResource)
  window.removeEventListener('keydown', closeEditorDialogOnEscape)
  window.removeEventListener('beforeunload', warnBeforeUnload)
  window.removeEventListener('l12-deck-cache-changed', refreshEditorCacheView)
  closeDeckImage()
})
onMounted(() => window.addEventListener('beforeunload', warnBeforeUnload))
onMounted(() => window.addEventListener('l12-deck-cache-changed', refreshEditorCacheView))
// 首次渲染常常早于本机牌库打开：这里补一次就绪重读，界面不必先报错再自愈。
onMounted(() => { void whenDeckCacheReady().then((ready) => { if (ready) refreshEditorCacheView() }) })
function refreshEditorCacheView() {
  const cache = loadSavedDecksState()
  if (cache.status !== 'unavailable') savedDecks.value = cache.decks
  legacySources.value = loadLegacyDeckImports()
  if (!legacySources.value.some(item => item.id === legacySourceId.value)) legacySourceId.value = legacySources.value[0]?.id ?? ''
}
async function recoverPendingAccountDrafts() {
  if (recoveringAccountDrafts) return
  recoveringAccountDrafts = true
  try {
    for (const [key, item] of pendingAccountDrafts) {
      try {
        const scope = item.scope ?? (item.scope = draftScopeFor(item.accountId))
        await writeTransactionalDeckDraft(scope, item.deck, item.name, item.id, item.revision, null, true)
        pendingAccountDrafts.delete(key)
        pendingDraftCount.value = pendingAccountDrafts.size
      } catch { notice.value = '原账号修改仍保留在当前页面，尚未完成本机暂存；请勿关闭页面，允许存储后重试' }
    }
  } finally { recoveringAccountDrafts = false }
}
async function loadLegacyCandidate(deck: SavedL12Deck) {
  if (!confirmDiscardChanges() || !window.confirm(`旧资料的环境归属无法确认。确定将它作为新构筑载入当前${deploymentBasePath === '/' ? '正式' : '测试'}环境？原资料和已有牌库均不会覆盖。`)) return
  const context = editorContext(), contentRevision = editorContentRevision.value
  try {
    const name = await uniqueDeckCopyName(`${deck.name.slice(0, 18)} 旧资料`)
    if (!isCurrentEditorContext(context) || editorContentRevision.value !== contentRevision) return
    loadDeck({ ...deck, name, id: undefined, revision: undefined, publicationId: undefined, publicationVersion: undefined }, true)
    // This explicit import is a new construction, not an unproven revision of
    // an existing draft. Keep its visible name but clear the entire save base.
    activeDeckName.value = null
    activeDeckId.value = null
    activeDeckRevision.value = null
    persistedContentRevision.value = -1
    notice.value = '旧资料已作为独立新构筑载入；请保存牌库。原牌库、旧草稿均未改动。'
  } catch (error) { if (isCurrentEditorContext(context)) notice.value = mutationError(error, '旧资料暂不可载入') }
}

// Complete the local document/draft switch synchronously before starting new reads.
function applyEditorAccountChange(previous: string | undefined) {
  let preserveError = ''
  if (hasUnsavedChanges.value) {
    try {
      pendingAccountDrafts.set(crypto.randomUUID(), { accountId: previous, deck: JSON.parse(JSON.stringify(currentDeck())), name: activeDeckName.value,
        id: activeDeckId.value, revision: activeDeckRevision.value })
      pendingDraftCount.value = pendingAccountDrafts.size
      void recoverPendingAccountDrafts()
    } catch (error) { preserveError = mutationError(error, '浏览器存储不可用') }
  }
  checkOpen.value = compareOpen.value = false
  detailEntry.value = null
  mobileDetailOpen.value = mobileSavedDecksOpen.value = false
  closePendingDelete()
  closeDeckImage()
  newDeck()
  draftEntries.value = []; localDraft.value = null; legacySources.value = []
  representativesEnabled.value = false
  const cache = loadSavedDecksState()
  savedDecks.value = cache.status === 'unavailable' ? {} : cache.decks
  savedDirectorySearch.value = savedDirectoryKeyword.value = ''
  refreshLocalDraft()
  notice.value = preserveError ? `账号已切换；原账号修改仍在当前页面待暂存：${preserveError}`
    : pendingAccountDrafts.size ? '账号已切换；原账号修改正在暂存到原账号，不会进入当前账号'
      : '账号已切换；当前仅显示此账号的牌库和草稿'
  if (cache.status === 'unavailable') {
    if (deckCacheReady()) notice.value += '；当前账号的本机事务牌库尚未就绪'
    else void whenDeckCacheReady().then((ready) => {
      if (ready) refreshEditorCacheView()
      else notice.value += '；当前账号的本机事务牌库尚未就绪'
    })
  }
}

async function refreshEditorAccountReads(context: ReturnType<typeof editorContext>) {
  if (!isCurrentEditorContext(context)) return
  try {
    const enabled = await enableRepresentativeCards()
    if (isCurrentEditorContext(context)) { representativesEnabled.value = enabled; savedDecks.value = loadSavedDecks(); await refreshLocalDraft(); await recoverPendingAccountDrafts() }
  } catch (error) { if (isCurrentEditorContext(context)) notice.value = `代表卡暂不可用：${mutationError(error, '请检查本机存储')}` }
  if (!isCurrentEditorContext(context)) return
  await Promise.all([loadSavedDirectory(1), refreshOwnedAlternateArts()])
}

watch(() => [platformState.account?.id, platformState.token] as const, ([current, token], [previous, previousToken]) => {
  if (current === previous && token === previousToken) return
  draftConflict.value = false
  editorAccountEpoch++
  directoryReadSequence++
  deckReadSequence++
  deckReadBusy.value = savedDirectoryLoading.value = false
  savedDirectory.value = null
  savedDirectoryError.value = ''
  // Token refresh invalidates pending reads but keeps this account's working draft.
  if (current !== previous) applyEditorAccountChange(previous)
  loading.value = false
  void refreshEditorAccountReads(editorContext())
}, { flush: 'sync' })
// One Vue update groups a master change, its removals and appearance edits together.
// Only editable fields travel through history. Server identities and CAS revisions stay live.
function editorSnapshot() {
  return JSON.stringify({
    name: deckName.value, master: masterId.value, main: counts.value, bench: benchCounts.value,
    trials: specialIds.value, cover: representativeCardIds.value,
    arts: alternateArtSelections.value, copies: alternateArtCopies.value,
  } satisfies DeckSnapshot)
}
const openedVersion = ref(editorSnapshot())
const savedVersion = ref('')
const markedVersion = ref('')
const history = ref([openedVersion.value])
const cursor = ref(0)
const currentVersion = computed(() => history.value[cursor.value]!)
const historyBusy = computed(() => loading.value || deckMutationBusy.value || deckReadBusy.value || deletingDeck.value || draftBusy.value)
const corrections = computed(() => deckCorrections({
  name: deckName.value, hasMaster: !!selectedMaster.value, counted: totalCards.value,
  trialCount: specialIds.value.length, trialCapacity: trialCapacity.value,
  validation: validation.value,
  entryErrors: entries.value.flatMap(({ card, count }) => {
    const issue = entryIssue(card, count)
    return issue ? [card.nameZh + ' · ' + issue] : []
  }),
}))
const openedName = computed(() => (JSON.parse(openedVersion.value) as DeckSnapshot).name)
const checkLabel = computed(() => corrections.value.length ? `待修正 ${corrections.value.length} 项` : '构筑合规')
async function correctDeck(target: CorrectionTarget) {
  checkOpen.value = false
  await nextTick()
  if (target === 'name') {
    const field = document.querySelector<HTMLInputElement>('.deck-builder-topbar input[aria-label="牌库名称"]')
    field?.focus()
    field?.select()
    return
  }
  if (target === 'deck') {
    setMobilePane('deck')
    collapsedSections.value.main = false
    collapsedSections.value.extra = false
  } else {
    poolSelectorOpen.value = false
    setWorkspace('gallery')
    catalogTab.value = target
    if (target === 'main' && !filtered.value.length) resetFilters()
  }
  await nextTick()
  const root = editorScrollContainer.value
  if (!root) return
  const destination = root.querySelector<HTMLElement>(target === 'deck' ? '.deck-sections' : '.deck-card-grid')
  if (poolScrollRoot() === root) root.scrollTop = 0
  if (destination) destination.scrollTop = 0
  const first = destination?.querySelector<HTMLElement>(target === 'deck'
    ? '.deck-zone button' : '.card-image')
  first?.focus({ preventScroll:true })
  if (first && !first.getClientRects().length) return
  if (first && first.getBoundingClientRect().top > root.getBoundingClientRect().bottom - 50)
    first.scrollIntoView({ block:'start', behavior:'instant' })
}
function showDeckCheck() {
  secondaryActionsOpen.value = false
  poolSelectorOpen.value = false
  checkOpen.value = true
}
function showComparison() {
  checkOpen.value = false
  compareOpen.value = true
  void nextTick(() => document.querySelector<HTMLElement>('.builder-modal-mask button:not(:disabled)')?.focus({ preventScroll:true }))
}
let cleanVersion = openedVersion.value
let historyEpoch = editorDocumentEpoch

watch([editorContentRevision, () => route.fullPath, () => platformState.account?.id, () => platformState.token],
  closeDeckImage, { flush: 'sync' })
watch(editorContentRevision, () => {
  const snapshot = editorSnapshot()
  if (historyEpoch !== editorDocumentEpoch) {
    historyEpoch = editorDocumentEpoch
    history.value = [snapshot]
    cursor.value = 0
    openedVersion.value = snapshot
    markedVersion.value = ''
    compareOpen.value = false
    cleanVersion = hasUnsavedChanges.value ? '' : snapshot
    savedVersion.value = activeDeckName.value && !restoredLocalDraft.value ? cleanVersion : ''
    return
  }
  if (snapshot !== currentVersion.value) {
    history.value.splice(cursor.value + 1, Infinity, snapshot)
    if (history.value.length > 81) history.value.shift()
    cursor.value = history.value.length - 1
  }
  if (snapshot === cleanVersion) persistedContentRevision.value = editorContentRevision.value
})
watch(persistedContentRevision, () => {
  if (!hasUnsavedChanges.value) cleanVersion = editorSnapshot()
})

// A save can complete after further editing. Remember precisely what was submitted.
let pendingSaveVersion = ''
watch(deckMutationBusy, busy => {
  pendingSaveVersion = busy ? editorSnapshot() : ''
}, { flush: 'sync' })
watch([activeDeckId, activeDeckRevision], () => {
  if (pendingSaveVersion && historyEpoch === editorDocumentEpoch && activeDeckName.value) {
    const submitted: DeckSnapshot = JSON.parse(pendingSaveVersion)
    savedVersion.value = JSON.stringify({ ...submitted, name: activeDeckName.value })
    cleanVersion = savedVersion.value
  }
}, { flush: 'sync' })

function applyVersion(snapshot: string) {
  const version: DeckSnapshot = JSON.parse(snapshot)
  deckName.value = version.name
  masterId.value = version.master
  counts.value = version.main
  benchCounts.value = version.bench
  specialIds.value = version.trials
  representativeCardIds.value = version.cover
  alternateArtSelections.value = version.arts
  alternateArtCopies.value = version.copies
  openingHandIds.value = []
  selected.value = selectedMaster.value ?? mainCards.value[0] ?? null
  compareOpen.value = false
  notice.value = ''
}
function moveHistory(delta: number) {
  const next = cursor.value + delta
  const version = history.value[next]
  if (historyBusy.value || !version || historyEpoch !== editorDocumentEpoch) return
  cursor.value = next
  applyVersion(version)
}
function historyShortcut(event: KeyboardEvent) {
  if (!(event.ctrlKey || event.metaKey) || event.altKey || event.isComposing || event.defaultPrevented
    || editorModalOpen.value || historyBusy.value || workspace.value === 'content'
    || document.querySelector('[role="dialog"][aria-modal="true"]')
    || (event.target instanceof HTMLElement && (event.target.isContentEditable || event.target.closest('input,textarea,select')))) return
  const key = event.key.toLowerCase()
  if (key !== 'z' && key !== 'y') return
  event.preventDefault()
  moveHistory(key === 'y' || event.shiftKey ? 1 : -1)
}
onMounted(() => window.addEventListener('keydown', historyShortcut))
onBeforeUnmount(() => window.removeEventListener('keydown', historyShortcut))
</script>

<template>
  <div class="deck-builder-shell" :class="{ 'portrait-editor': deckEditorPortrait, 'editor-modal-open': editorModalOpen }">
    <header class="deck-builder-topbar">
      <button class="back-button" @click="router.push(returnTo)" aria-label="返回上一级">← 返回<span>上一级</span></button>
      <div><small>DECK EDITOR</small><h1>牌库编辑器</h1></div>
      <label><input v-model="deckName" placeholder="牌库名称" aria-label="牌库名称" maxlength="24"/></label>
      <div class="deck-total" :class="{ valid: !validation }"><b>{{ countSummary.label }}</b><span>/ 40–50</span></div>
      <div v-horizontal-scroll-arrows="'牌库操作'" class="deck-file-actions" @focusout="closeFileMenuOnExit">
        <button class="primary" aria-describedby="deck-feedback" :aria-busy="deckMutationBusy" :disabled="!!validation || deckMutationBusy || deletingDeck" @click="onSave">{{ deckMutationBusy ? '保存中…' : '保存牌库' }}</button>
        <button class="more-actions-trigger" :aria-expanded="secondaryActionsOpen" @click="secondaryActionsOpen = !secondaryActionsOpen">更多操作</button>
        <div class="secondary-actions" :class="{ open: secondaryActionsOpen }">
          <button type="button" @click="openEditorSettings">设置</button>
          <button @click="requestNewDeck">新建牌库</button>
          <button :disabled="draftBusy" @click="saveLocalDraft()">{{ draftBusy ? '暂存中…' : '暂存草稿' }}</button>
          <button v-if="localDraft" :disabled="draftBusy" @click="restoreLocalDraft">恢复草稿</button>
          <select v-if="draftEntries.length > 1" v-model="selectedDraftSlot" aria-label="选择待恢复草稿"><option v-for="item in draftEntries" :key="item.slot" :value="item.slot">{{ item.draft.deck.name }} · {{ item.draft.savedAt }}</option></select>
          <button :disabled="!!validation || deckMutationBusy || deletingDeck" @click="onSaveAs">另存为牌库</button>
          <button :disabled="!!validation || generatingDeckImage" @click="generateDeckImage">{{ generatingDeckImage ? '生成中…' : '生成牌库图' }}</button>
          <button :disabled="!!validation || deckMutationBusy || deletingDeck" @click="publishCurrentDeck">{{ publicationId ? '更新公开牌库' : '公开牌库' }}</button>
          <button class="delete-deck" :disabled="!activeDeckName || deckMutationBusy || deletingDeck" @click="requestDelete()">删除牌库</button>
        </div>
      </div>
    </header>

    <div class="editor-feedback" id="deck-feedback" role="status">
      <b :class="{ pending: hasUnsavedChanges || restoredLocalDraft }">{{ editorSaveState }}</b>
      <span v-if="uncountedCards">括号内 {{ uncountedCards }} 张不计构筑</span>
      <span v-if="!loading && validation" class="issue">{{ validation }}</span>
      <span v-else-if="!loading && seasonAdvisory" data-season-advisory
        :class="{ advisory: !operationsPolicyLoaded || seasonValidation }">{{ seasonAdvisory }}</span>
      <span v-if="notice && !deckMutationBusy" class="operation">{{ notice }}</span>
      <button v-if="!loading" class="check-desktop" aria-haspopup="dialog" @click="showDeckCheck">构筑检查</button>
    </div>
    <button v-if="draftConflict" :disabled="draftBusy" type="button" @click="saveLocalDraft(true)">另存为恢复草稿（保留原草稿）</button>
    <button v-if="pendingDraftCount" type="button" @click="recoverPendingAccountDrafts().then(refreshLocalDraft)">重试暂存原账号修改（{{ pendingDraftCount }}）</button>
    <p v-if="legacyDeckImportWarning()" class="deck-operation-notice">{{ legacyDeckImportWarning() }}</p>
    <div v-if="authenticatedEditor && (ownedArtLoading || ownedArtError)" class="alternate-art-status" role="status" :aria-busy="ownedArtLoading">
      <span>{{ ownedArtError || '正在更新已拥有的异画…' }}</span>
      <button v-if="ownedArtError" type="button" :disabled="ownedArtLoading" @click="refreshOwnedAlternateArts()">重试读取异画</button>
    </div>
    <nav class="deck-mobile-nav" aria-label="移动端牌库编辑工作区">
      <button :class="{ active: mobilePane === 'pool' }" @click="setMobilePane('pool')">牌库</button>
      <button :class="{ active: mobilePane === 'deck' }" @click="setMobilePane('deck')">牌表 · {{ totalCards }}</button>
      <button :class="{ active: mobilePane === 'insights' && workspace !== 'content' }" @click="setMobilePane('insights')">统计 / 起手</button>
      <button v-if="publicationCode" :class="{ active: workspace === 'content' }" @click="setWorkspace('content')">公开内容</button>
      <button class="mobile-saved-decks-nav-trigger" aria-haspopup="dialog" aria-controls="mobile-saved-decks-dialog" @click="mobileSavedDecksOpen = true">已保存 · {{ savedDirectoryTotal }}</button>
    </nav>

    <main v-if="loading" class="deck-loading">正在载入卡牌数据…</main>
    <main v-else ref="editorScrollContainer" class="deck-builder-grid" @scroll.passive="onPoolScroll" :class="{ 'detail-collapsed': detailCollapsed }" :data-mobile-pane="mobilePane">
      <div class="deck-side-column">
      <aside class="deck-detail-panel grand-panel" :class="{ collapsed: detailCollapsed }">
        <header class="detail-panel-heading"><div><p class="kicker">{{ detailContext }}</p><h2>卡牌详情</h2></div><div class="detail-panel-actions"><button class="mobile-saved-decks-side-trigger" aria-haspopup="dialog" aria-controls="mobile-saved-decks-dialog" @click="mobileSavedDecksOpen = true">选择牌库</button><button @click="detailCollapsed = !detailCollapsed">{{ detailCollapsed ? '展开' : '收起' }}</button></div></header>
        <section v-if="selected && !detailCollapsed" class="builder-card-detail archive-detail" ref="detailBody">
          <CardDetailContent :card="selected" :show-catalog-only="false"/>
          <div v-if="selectedAlternateArts.length && !MAIN_DECK_TYPES.has(selected.cardType)" class="alternate-art-selector">
            <CardChoiceField :key="selected.id" label="对局卡图" placeholder="使用原始卡图" required :items="artChoices"
              :model-value="alternateArtSelections[selected.id] ?? ''" @update:model-value="selectAlternateArt(selected!.id, $event)"/>
            <small>已选择的异画只改变本人的对局显示，不改变卡牌规则。</small>
          </div>
        </section>
        <p v-else-if="!detailCollapsed" class="empty-detail">{{ visiblePoolCards.length ? '选择卡牌后在此查看详情。' : '当前分类没有符合条件的卡牌。' }}</p>
      </aside>
      <button class="saved-deck-entry grand-panel" type="button" aria-haspopup="dialog" aria-controls="mobile-saved-decks-dialog" @click="mobileSavedDecksOpen = true">
        <span class="kicker">已保存牌库</span>
        <strong>选择牌库</strong>
        <small>{{ activeDeckName || '尚未载入牌库' }} · {{ savedDirectoryTotal }} 个</small>
      </button>
      </div>

      <div class="deck-center-column">
      <nav class="workspace-tabs" aria-label="牌库编辑器工作区">
        <button :class="{ active: workspace === 'gallery' }" @click="setWorkspace('gallery')">牌库</button>
        <button :class="{ active: workspace === 'stats' }" @click="setWorkspace('stats')">统计/代表</button>
        <button :class="{ active: workspace === 'hand' }" @click="setWorkspace('hand')">起手</button>
        <button v-if="publicationCode" :class="{ active: workspace === 'content' }" @click="setWorkspace('content')">公开内容</button>
      </nav>
      <section v-show="workspace === 'gallery'" class="deck-catalog grand-panel" ref="poolScroller" @scroll.passive="onPoolScroll">
        <div class="pool-navigation">
          <nav class="catalog-tabs" aria-label="牌库构筑卡池分类">
            <button :class="{ active: catalogTab === 'master' }" @click="catalogTab = 'master'">主宰</button>
            <button :class="{ active: catalogTab === 'main' }" @click="catalogTab = 'main'">主牌库</button>
            <button :class="{ active: catalogTab === 'extra' }" @click="catalogTab = 'extra'">额外卡牌</button>
          </nav>
          <span aria-live="polite">{{ catalogTab === 'master' ? masterAppearances.length : catalogTab === 'main' ? filtered.length : availableTrials.length + automaticExtraCards.length + derivedExtraCards.length }} 张结果</span>
        </div>
        <section v-if="catalogTab === 'main'" class="catalog-filter-bar" ref="poolFilters" :data-recalled="recallFilters || poolSelectorOpen || undefined" aria-label="主牌库筛选">
          <label class="filter-search"><span>搜索</span><input v-model="query" aria-label="搜索卡名、编号、效果" placeholder="卡名、编号、效果"/></label>
          <label>类型<select v-model="typeFilter"><option value="all">全部主牌</option><option v-for="(label,key) in typeLabels" :key="key" :value="key">{{ label }}</option></select></label>
          <div class="product-filter-control"><span>卡池</span><button type="button" class="pool-selector-trigger" :aria-expanded="poolSelectorOpen" @click="poolSelectorOpen ? finishPoolSelection() : poolSelectorOpen = true">{{ productFilters.length ? `已选 ${productFilters.length} 个` : '全部卡池' }}</button>
            <fieldset v-if="poolSelectorOpen" class="product-filter" aria-label="卡池" @keydown.esc.stop="finishPoolSelection">
              <legend>选择卡池</legend>
              <div class="pool-options"><button type="button" :class="{ active: !productFilters.length }" @click="productFilters = []">全部</button><button v-for="value in productOptions" :key="value" type="button" :class="{ active: productFilters.includes(value) }" :aria-pressed="productFilters.includes(value)" @click="toggleProductFilter(value)">{{ value }}</button></div>
              <button type="button" class="pool-selector-close" @click="finishPoolSelection">完成</button>
            </fieldset>
          </div>
          <label>阵营<select v-model="factionFilter"><option value="all">全部阵营</option><option v-for="(label,key) in factionLabels" :key="key" :value="key">{{ label }}</option></select></label>
          <label>费用<select v-model="costFilter"><option value="all">全部费用</option><option v-for="value in ['0','1','2','3','4','5','6','7','7+','8+']" :key="value" :value="value">{{ value }}</option><option value="printed-zero">仅印刷 0 费</option><option value="unknown">未标明</option></select></label>
          <label>兵力<select v-model="troopsFilter"><option value="all">全部兵力</option><option value="0-999">0–999</option><option value="1000-1999">1000–1999</option><option value="2000-2999">2000–2999</option><option value="3000+">3000+</option></select></label>
          <label>天灾等级<select v-model="disasterFilter"><option value="all">全部</option><option value="none">无</option><option v-for="value in [1,2,3,4,5,6,7,8]" :key="value" :value="String(value)">{{ value }}</option></select></label>
          <label>本赛季排位<select v-model="legalityFilter"><option value="all">全部</option><option value="allowed">可用</option><option value="restricted">受限</option><option value="banned">禁用</option></select></label>
          <label>排序<select v-model="sortMode"><option value="number">编号</option><option value="cost">费用</option><option value="troops">兵力</option><option value="name">名称</option></select></label>
          <button class="filter-reset" @click="resetFilters">清除筛选</button>
        </section>
        <div v-if="catalogTab === 'master'" class="deck-card-grid">
          <article v-for="entry in masterAppearances" :key="entry.key" class="deck-card" :data-card-id="entry.card.id" :data-appearance-id="entry.art?.id || 'original'" :class="{ chosen: entry.card.id === masterId && (alternateArtSelections[entry.card.id] || '') === (entry.art?.id || ''), 'alternate-art-card': entry.art }" @click="selectCard(entry.card)">
            <button class="card-image" @focus="previewFocusedCard($event, entry.card)"><CardImage :card-id="entry.art?.cardImageId || entry.card.id" :legacy-url="entry.art ? (entry.art.builtIn ? undefined : entry.art.thumbnailUrl || entry.art.imageUrl) : entry.card.imageUrl" :alt="entry.card.nameZh" intent="thumb" :fit="deckEditorPortrait ? 'contain' : 'cover'"/></button>
            <div><b>{{ entry.card.nameZh }}<em v-if="entry.art">异画</em></b><small>{{ entry.art?.artCode || entry.card.number }} · {{ factionLabels[entry.card.faction] }}</small></div>
            <button class="choose-special" @click.stop="chooseMasterAppearance(entry)">{{ entry.card.id === masterId && (alternateArtSelections[entry.card.id] || '') === (entry.art?.id || '') ? '已选择' : entry.art ? '使用异画' : '选择主宰' }}</button>
          </article>
        </div>
        <div v-else-if="catalogTab === 'main'" class="deck-card-grid" data-main-pool @focusin="recallFilters = false">
          <article v-for="entry in filtered" :key="entry.key" class="deck-card" :data-card-id="entry.card.id" :data-appearance-id="entry.art?.id || 'original'" :class="{ chosen: appearanceCount(entry), 'alternate-art-card': entry.art, 'landscape-thumbnail': isHorizontalCardType(entry.card.cardType), inspecting: selected?.id === entry.card.id, invalid: entryIssue(entry.card, counts[entry.card.id] || 0) }" @click="inspectAppearance(entry)">
            <button class="card-image" @focus="previewFocusedCard($event, entry.card)">
              <CardImage :card-id="entry.art ? (entry.art.cardImageId || entry.art.id) : entry.card.id" :legacy-url="entry.art && !entry.art.builtIn ? (entry.art.thumbnailUrl || entry.art.imageUrl) : entry.card.imageUrl" :alt="entry.art?.displayName || entry.card.nameZh" intent="thumb" :fit="deckEditorPortrait || isHorizontalCardType(entry.card.cardType) ? 'contain' : 'cover'"/>
              <b v-if="appearanceCount(entry)" class="copy-count">×{{ appearanceCount(entry) }}</b>
            </button>
            <div><b>{{ entry.card.nameZh }}<em v-if="entry.art">异画</em></b><small>{{ entry.art?.artCode || entry.card.number }} · {{ cardTypeLabel(entry.card.cardType, entry.card.isCounterTactic) }}</small><span v-if="entryIssue(entry.card, counts[entry.card.id] || 0) || seasonEntryIssue(entry.card)" class="entry-issue">{{ entryIssue(entry.card, counts[entry.card.id] || 0) || seasonEntryIssue(entry.card) }}</span></div>
            <div class="pool-count-controls" role="group" :aria-label="entry.card.nameZh + ' 数量'">
              <button :disabled="!appearanceCount(entry)" aria-label="减少一张" @click.stop="removeAppearance(entry)">−</button>
              <strong :class="{ full: (counts[entry.card.id] || 0) >= allowedCopies(entry.card) }"
                :title="'此卡图 ' + appearanceCount(entry) + ' 张，原画与异画合计 ' + (counts[entry.card.id] || 0) + ' / ' + allowedCopies(entry.card)">
                {{ counts[entry.card.id] || 0 }}<small> / {{ allowedCopies(entry.card) }}</small>
              </strong>
              <button :disabled="!masterId || (counts[entry.card.id] || 0) >= allowedCopies(entry.card) || (!doesNotCountTowardMainDeck(entry.card) && totalCards >= 50)" aria-label="增加一张" @click.stop="addAppearance(entry)">＋</button>
            </div>
            <button class="add-to-bench" :disabled="!masterId || (benchCounts[entry.card.id] || 0) >= effectiveDeckLimit(entry.card, masterId)" @click.stop="addToBench(entry.card)">加入备选区</button>
          </article>
        </div>
        <div v-else class="deck-card-grid">
          <article v-for="trial in availableTrials" :key="trial.id" class="deck-card landscape-thumbnail" :class="{ chosen: specialIds.includes(trial.id) }" @click="selectCard(trial)">
            <button class="card-image" @focus="previewFocusedCard($event, trial)"><CardImage :card-id="trial.id" :legacy-url="trial.imageUrl" :alt="trial.nameZh" intent="thumb"/></button>
            <div><b>{{ trial.nameZh }}</b><small>{{ trial.number }} · 试炼</small></div>
            <button class="choose-special" @click.stop="toggleTrial(trial)">{{ specialIds.includes(trial.id) ? '移出额外区' : '加入额外区' }}</button>
          </article>
          <article v-for="card in automaticExtraCards" :key="card.id" class="deck-card chosen" @click="selectCard(card)">
            <button class="card-image" @focus="previewFocusedCard($event, card)"><CardImage :card-id="extraCardPresentation(card).cardImageId" :legacy-url="extraCardPresentation(card).legacyUrl" :alt="card.nameZh" intent="thumb" :fit="deckEditorPortrait ? 'contain' : 'cover'"/></button>
            <div><b>{{ card.nameZh }}<em v-if="extraCardPresentation(card).art">异画</em></b><small>{{ card.number }} · 主宰专属</small></div><button class="choose-special" disabled>自动配置</button>
          </article>
          <article v-for="card in derivedExtraCards" :key="card.id" class="deck-card chosen" @click="selectCard(card)">
            <button class="card-image" @focus="previewFocusedCard($event, card)"><CardImage :card-id="extraCardPresentation(card).cardImageId" :legacy-url="extraCardPresentation(card).legacyUrl" :alt="card.nameZh" intent="thumb" :fit="deckEditorPortrait ? 'contain' : 'cover'"/></button>
            <div><b>{{ card.nameZh }}<em v-if="extraCardPresentation(card).art">异画</em></b><small>{{ card.number }} · 效果衍生</small></div><button class="choose-special" disabled>效果生成</button>
          </article>
          <p v-if="!availableTrials.length && !automaticExtraCards.length && !derivedExtraCards.length" class="empty-extra">当前主宰没有可配置的额外卡牌。</p>
        </div>
      </section>
      <section v-show="workspace === 'stats'" class="deck-insight-panel grand-panel" data-editor-workspace="stats">
        <header><div><p class="kicker">构筑统计</p><h2>当前构筑统计</h2></div><strong :class="{ valid: !validation }">{{ validation || '构筑合法' }}</strong></header>
        <section class="stats-overview" aria-label="牌库数量概览"><h3>牌库数量</h3><div class="stats-summary">
          <article><small>计入构筑的主牌</small><b>{{ totalCards }}</b><span v-if="uncountedCards">另有 {{ uncountedCards }} 张不计构筑</span></article>
          <article><small>士气</small><b>{{ moraleIds.length }}</b><span>{{ selectedMaster ? factionLabels[selectedMaster.faction] : '未选择主宰' }}</span></article>
          <article><small>额外区</small><b>{{ selectedTrials.length + automaticExtraCards.length + derivedExtraCards.length }}</b><span>试炼 {{ selectedTrials.length }} · 自动 {{ automaticExtraCards.length }} · 衍生 {{ derivedExtraCards.length }}</span></article>
          <article><small>备选区</small><b>{{ benchTotal }}</b><span>不计入合法性</span></article>
        </div>
        </section>
        <section class="stats-block"><h3>费用曲线</h3><p class="stats-note">按主牌实际张数统计，包含不计构筑数量的卡牌；不含士气、额外区和备选区。</p><p class="stats-note">点击费用、类型或阵营筛选卡池，保留其他筛选条件。再次点击可取消。</p>
          <DeckCostCurve :values="curve" expanded :active="costFilter" @filter="filterPool('cost',$event)"/>
          <button v-if="costStatistics.unknown" class="stat-filter" :aria-pressed="costFilter === 'unknown'" @click="filterPool('cost','unknown')">费用未标明 · {{ costStatistics.unknown }} 张，不计入曲线</button></section>
        <div class="stats-columns"><section class="stats-block"><h3>主牌类型</h3><p class="stats-note">按主牌实际张数统计</p><p v-if="!typeStats.length" class="stats-note">暂无主牌</p><button class="stat-filter" v-for="[key,value] in typeStats" :key="key" :aria-pressed="typeFilter === key" @click="filterPool('type',key)"><span>{{ typeLabels[key] || key }}</span><b>{{ value }}</b></button></section><section class="stats-block"><h3>主牌阵营</h3><p class="stats-note">按主牌实际张数统计</p><p v-if="!factionStats.length" class="stats-note">暂无主牌</p><button class="stat-filter" v-for="[key,value] in factionStats" :key="key" :aria-pressed="factionFilter === key" @click="filterPool('faction',key)"><span>{{ factionLabels[key] || key }}</span><b>{{ value }}</b></button></section></div>
        <section class="stats-block representatives" aria-label="选择代表卡">
          <h3>代表卡 <small>选填，最多 3 张</small></h3>
          <p class="stats-note">从主牌中依次选择。1 是牌库封面最右侧的卡牌，2、3 依次向左；再次点击可取消，未选择时自动展示。</p>
          <p v-if="!representativesEnabled" class="stats-note">本机事务存储尚未就绪，代表卡暂不可选；未保存的编辑内容仍保留。</p>
          <div class="representative-grid">
            <button v-for="entry in entries" :key="entry.card.id" type="button" class="representative-card" :class="{ chosen: representativeNumber(entry.card.id) }" :disabled="!representativesEnabled || (!representativeNumber(entry.card.id) && representativeCardIds.length >= 3)" :aria-pressed="!!representativeNumber(entry.card.id)" @click="toggleRepresentative(entry.card)">
              <span class="representative-image"><CardImage :card-id="entry.card.id" :legacy-url="entry.card.imageUrl" :alt="entry.card.nameZh" intent="thumb" fit="contain"/><b v-if="representativeNumber(entry.card.id)" class="representative-number">{{ representativeNumber(entry.card.id) }}</b><i>×{{ entry.count }}</i></span>
              <strong>{{ entry.card.nameZh }}</strong><small>{{ entry.card.number }}</small>
            </button>
            <p v-if="!entries.length" class="stats-note">主牌为空，加入卡牌后可选择代表卡。</p>
          </div>
        </section>
      </section>
      <section v-show="workspace === 'hand'" class="deck-insight-panel hand-workspace grand-panel" data-editor-workspace="hand">
        <header>
          <div><p class="kicker">标准模式</p><h2>起手试抽</h2></div>
          <button :disabled="!handAvailable" @click="redrawOpeningHand">重新试抽</button>
        </header>
        <div v-if="hasRing || hasHammer" class="practice-options">
          <label v-if="hasRing"><input type="checkbox" v-model="useRing" @change="redrawOpeningHand" />安德华拉诺特置入圣物区，起手 4 张</label>
          <label v-if="hasHammer"><input type="checkbox" v-model="useHammer" @change="redrawOpeningHand" />起手含 1 张雷神之锤</label>
          <small>更改选项会重新试抽。</small>
        </div>
        <p class="practice-note">除指定起始牌外，等概率、不放回抽取。限调度一次，补抽后洗牌。不修改牌库或生成对局记录。</p>
        <div v-if="handDeal && openingHand.length" class="practice-tools">
          <span role="status">手牌 {{ openingHand.length }} 张 · 牌库剩余 {{ handDeal.library.length }} 张{{ handDeal.relic ? ' · 圣物区 1 张' : '' }}</span>
          <strong v-if="handDeal.exchanged">调度结束</strong>
          <button v-else class="practice-confirm" :disabled="exchangeSelection.length > handDeal.library.length" @click="confirmExchange">{{ exchangeSelection.length ? '调度 ' + exchangeSelection.length + ' 张' : '保留起手' }}</button>
        </div>
        <p v-if="handDeal && exchangeSelection.length > handDeal.library.length" class="practice-note">牌库余量不足，请减少调度张数。</p>
        <div class="editor-opening-hand">
          <article v-for="(copy,index) in openingHand" :key="copy.key" :class="{ 'practice-chosen': exchangeSelection.includes(index) }" @click="selectCard(copy.card)">
            <CardImage :card-id="copy.cardImageId" :legacy-url="copy.legacyUrl" :alt="`${copy.card.nameZh} · ${copy.label}`" intent="thumb" fit="contain"/>
            <b>{{ copy.card.nameZh }}</b>
            <small>{{ copy.card.number }} · {{ copy.label }}</small>
            <em>{{ openingHandMeta(copy,index) }}</em>
            <button v-if="!handDeal?.exchanged" :aria-pressed="exchangeSelection.includes(index)" :aria-label="`第 ${index+1} 张 ${copy.card.nameZh}，选入调度`" @click.stop="toggleExchange(index)">{{ exchangeSelection.includes(index) ? '已选 · 取消' : '选入调度' }}</button>
          </article>
          <p v-if="!openingHand.length">{{ handAvailable ? '构筑已变化，请重新试抽。' : '可抽主牌不足，无法抽满 ' + handSize + ' 张起手。' }}</p>
        </div>
        <DeckLab v-if="workspace === 'hand'" :key="openedVersion" :pool="labPool" :copies="labCopies"
          :master="masterId" :busy="historyBusy" :signed-in="authenticatedEditor" :dirty="hasUnsavedChanges"
          @swap="swapLabCopies" @sandbox="sandboxLab"/>
      </section>
      <PublicDeckContentEditor v-if="publicationCode" v-show="workspace === 'content'" :publication-id="publicationCode" :catalog="catalog" @saved="notice = $event" @dialog-change="publicPickerOpen = $event"/>
      </div>

      <aside class="deck-list grand-panel">
        <header class="deck-list-header"><DeckCover variant="compact" :master-id="selectedMaster?.id" :master-name="selectedMaster?.nameZh" :name="deckName || selectedMaster?.nameZh || '未选择主宰'" :catalog="catalog" :cover-card-ids="representativeCardIds.length ? representativeCardIds : undefined" :source-card-ids="mainCardIds" context="当前牌表" :meta="selectedMaster ? `${factionLabels[selectedMaster.faction]} · 士气 ${moraleIds.length} 张` : '先从牌库选择主宰'"/><b>{{ countSummary.label }}</b></header>
        <div class="deck-sections">
          <div class="history-tools" aria-label="编辑历史">
            <button title="撤销 (Ctrl+Z)" :disabled="historyBusy || !cursor" @click="moveHistory(-1)">撤销</button>
            <button title="重做 (Ctrl+Y / Ctrl+Shift+Z)" :disabled="historyBusy || cursor >= history.length - 1" @click="moveHistory(1)">重做</button>
            <button :disabled="historyBusy" @click="compareOpen = true">版本对比</button>
          </div>
          <section class="deck-zone" data-deck-section="master"><header><button @click="toggleSection('master')"><span>主宰</span><b>{{ selectedMaster ? '1/1' : '0/1' }}</b><i>{{ collapsedSections.master ? '展开' : '折叠' }}</i></button></header><div v-if="!collapsedSections.master" class="deck-zone-body"><article v-if="selectedMaster" class="deck-entry-row" @click="selectCard(selectedMaster)"><CardImage class="deck-entry-banner" :card-id="selectedMasterArt?.cardImageId || selectedMaster.id" :legacy-url="selectedMasterArt ? (selectedMasterArt.builtIn ? undefined : selectedMasterArt.thumbnailUrl || selectedMasterArt.imageUrl) : selectedMaster.imageUrl" :alt="selectedMaster.nameZh" intent="thumb" fit="cover" native-orientation/><span>主</span><div><b>{{ selectedMaster.nameZh }}</b><small>{{ factionLabels[selectedMaster.faction] }}{{ selectedMasterArt ? ' · 异画' : '' }}</small></div><strong>×1</strong></article><p v-else>请从卡池选择主宰。</p></div></section>
          <section class="deck-zone" data-deck-section="main"><header><button @click="toggleSection('main')"><span>主牌库</span><b>{{ totalCards }}/40–50</b><i>{{ collapsedSections.main ? '展开' : '折叠' }}</i></button></header><div v-if="!collapsedSections.main" class="deck-zone-body"><template v-for="entry in entries" :key="entry.card.id"><article class="deck-entry-row" @click="selectCard(entry.card)"><CardImage class="deck-entry-banner" :card-id="entry.card.id" :legacy-url="entry.card.imageUrl" :alt="entry.card.nameZh" intent="thumb" fit="cover" native-orientation object-position="center 28%"/><span>{{ entry.card.cost ?? '—' }}</span><div><b>{{ entry.card.nameZh }}</b><small>{{ entry.card.number }}</small></div><strong>×{{ originalAppearanceCount(entry.card,entry.count) }}</strong><button aria-label="增加一张" :disabled="entry.count >= allowedCopies(entry.card) || (!doesNotCountTowardMainDeck(entry.card) && totalCards >= 50)" @click.stop="add(entry.card)">＋</button><button aria-label="减少一张" @click.stop="remove(entry.card.id)">−</button></article><article v-for="group in alternateAppearanceGroups(entry.card,entry.count)" :key="group.presentation.key" class="deck-entry-row alternate-art-banner" @click="selectCard(entry.card)"><CardImage class="deck-entry-banner" :card-id="group.presentation.cardImageId" :legacy-url="group.presentation.legacyUrl" :alt="group.presentation.art?.displayName || entry.card.nameZh" intent="thumb" fit="cover" native-orientation object-position="center 28%"/><span>异</span><div><b>{{ group.presentation.art?.displayName || entry.card.nameZh }}</b><small>{{ group.presentation.art?.artCode || entry.card.number }}</small></div><strong>×{{ group.count }}</strong></article></template><p v-if="!entries.length">从卡池加入卡牌，或从备选区移回主牌。</p></div></section>
          <section class="deck-zone" data-deck-section="morale"><header><button @click="toggleSection('morale')"><span>士气</span><b>{{ moraleIds.length }}/{{ selectedMaster?.faction === 'taiyangcheng' ? 6 : 8 }}</b><i>{{ collapsedSections.morale ? '展开' : '折叠' }}</i></button></header><div v-if="!collapsedSections.morale" class="deck-zone-body"><article v-for="(card,index) in moraleCards" :key="`${card.id}-${index}`" class="deck-entry-row" @click="selectCard(card)"><CardImage class="deck-entry-banner" :card-id="card.id" :legacy-url="card.imageUrl" :alt="card.nameZh" intent="thumb" fit="cover" native-orientation/><span>士</span><div><b>{{ card.nameZh }}</b><small>{{ card.number }}</small></div><strong>×1</strong></article><p v-if="!moraleCards.length">选择主宰后自动配置士气。</p></div></section>
          <section class="deck-zone" data-deck-section="extra"><header><button @click="toggleSection('extra')"><span>额外区</span><b>{{ selectedTrials.length }}/{{ trialCapacity }}<span v-if="automaticExtraCards.length"> + {{ automaticExtraCards.length }} 自动</span><span v-if="derivedExtraCards.length"> + {{ derivedExtraCards.length }} 衍生</span></b><i>{{ collapsedSections.extra ? '展开' : '折叠' }}</i></button></header><div v-if="!collapsedSections.extra" class="deck-zone-body"><article v-for="trial in selectedTrials" :key="trial.id" class="deck-entry-row" @click="selectCard(trial)"><CardImage class="deck-entry-banner" :card-id="trial.id" :legacy-url="trial.imageUrl" :alt="trial.nameZh" intent="thumb" fit="cover" native-orientation/><span>{{ trial.trialValue ?? '试' }}</span><div><b>{{ trial.nameZh }}</b><small>{{ trial.number }} · 试炼</small></div><strong>×1</strong><button aria-label="移出额外区" @click.stop="toggleTrial(trial)">−</button></article><article v-for="card in automaticExtraCards" :key="card.id" class="deck-entry-row" @click="selectCard(card)"><CardImage class="deck-entry-banner" :card-id="extraCardPresentation(card).cardImageId" :legacy-url="extraCardPresentation(card).legacyUrl" :alt="card.nameZh" intent="thumb" fit="cover" native-orientation/><span>专</span><div><b>{{ card.nameZh }}<em v-if="extraCardPresentation(card).art">异画</em></b><small>{{ card.number }} · 自动配置</small></div><strong>×1</strong><button aria-label="主宰自动配置" disabled>锁</button></article><article v-for="card in derivedExtraCards" :key="card.id" class="deck-entry-row" @click="selectCard(card)"><CardImage class="deck-entry-banner" :card-id="extraCardPresentation(card).cardImageId" :legacy-url="extraCardPresentation(card).legacyUrl" :alt="card.nameZh" intent="thumb" fit="cover" native-orientation/><span>衍</span><div><b>{{ card.nameZh }}<em v-if="extraCardPresentation(card).art">异画</em></b><small>{{ card.number }} · 效果生成</small></div><strong>×1</strong><button aria-label="效果生成卡牌" disabled>锁</button></article><p v-if="!selectedTrials.length && !automaticExtraCards.length && !derivedExtraCards.length">当前没有额外区卡牌。</p></div></section>
          <section class="deck-zone" data-deck-section="bench"><header><button @click="toggleSection('bench')"><span>备选区</span><b>{{ benchTotal }} 张</b><i>{{ collapsedSections.bench ? '展开' : '折叠' }}</i></button><small>不计入主牌数量与合法性</small></header><div v-if="!collapsedSections.bench" class="deck-zone-body"><article v-for="entry in benchEntries" :key="entry.card.id" class="deck-entry-row" @click="selectCard(entry.card)"><CardImage class="deck-entry-banner" :card-id="entry.card.id" :legacy-url="entry.card.imageUrl" :alt="entry.card.nameZh" intent="thumb" fit="cover" native-orientation/><span>{{ entry.card.cost ?? '—' }}</span><div><b>{{ entry.card.nameZh }}</b><small>{{ entry.card.number }}</small></div><strong>×{{ entry.count }}</strong><button title="加入主牌库" aria-label="加入主牌库" :disabled="(counts[entry.card.id] || 0) >= allowedCopies(entry.card) || (!doesNotCountTowardMainDeck(entry.card) && totalCards >= 50)" @click.stop="moveBenchToMain(entry.card)">＋主</button><button aria-label="移出备选区" @click.stop="removeFromBench(entry.card.id)">−</button></article><p v-if="!benchEntries.length">从卡池加入暂不采用的卡牌。</p></div></section>
        </div>
        <footer class="deck-summary">
          <span>士气 <b>{{ moraleIds.length }}</b></span>
          <span>额外 <b>{{ selectedTrials.length + automaticExtraCards.length + derivedExtraCards.length }}</b></span>
          <span>备选 <b>{{ benchTotal }}</b></span>
        </footer>
      </aside>
    </main>
    <div v-if="!loading" class="deck-quick-actions" role="group" aria-label="构筑进度">
      <button class="check-trigger" aria-label="构筑检查" aria-haspopup="dialog" @click="showDeckCheck">
        <strong>主牌 {{ totalCards }} 张</strong>
        <span v-if="trialCapacity">试炼 {{ specialIds.length }}/{{ trialCapacity }}</span>
        <b :class="{ ready: !validation }">{{ checkLabel }} ›</b>
      </button>
      <button :disabled="historyBusy || !cursor" @click="moveHistory(-1)">撤销</button>
    </div>
    <div v-if="checkOpen" class="builder-modal-mask checklist-mask" @click.self="checkOpen = false">
      <section class="deck-checklist" role="dialog" aria-modal="true" aria-label="构筑检查">
        <header><strong>构筑检查</strong><button aria-label="关闭构筑检查" @click="checkOpen = false">×</button></header>
        <p class="check-counts">主牌 {{ totalCards }} / 40–50 张<span v-if="uncountedCards">，另有 {{ uncountedCards }} 张不计入构筑</span>
          <span v-if="selectedMaster"> · 士气 {{ moraleIds.length }} 张</span>
          <span v-if="trialCapacity"> · 试炼 {{ specialIds.length }}/{{ trialCapacity }} 张</span></p>
        <button v-for="row in corrections" :key="row.target + row.text" class="correction"
          :disabled="row.target === 'main' && !selectedMaster" @click="correctDeck(row.target)">
          <span>{{ row.text }}</span><b>{{ row.action }} ›</b>
        </button>
        <p v-if="!validation" class="ready">符合基础构筑要求</p>
        <p v-if="seasonAdvisory" :class="{ warning: !operationsPolicyLoaded || seasonValidation }">{{ seasonAdvisory }}</p>
        <div class="check-file">
          <strong>{{ deckName || '未命名牌库' }}<template v-if="editorSaveState !== deckName"> · {{ editorSaveState }}</template></strong>
          <p v-if="authenticatedEditor">私人牌库<span v-if="activeDeckRevision"> · 编辑基于版本 {{ activeDeckRevision }}</span></p>
          <p v-else>访客牌库仅保存在当前浏览器。</p>
          <p v-if="draftConflict" class="warning">本地草稿已有其他修改。可另存为恢复草稿，保留原草稿。</p>
          <p v-if="notice">{{ notice }}</p>
          <button v-if="activeDeckName || restoredLocalDraft || cursor" :disabled="historyBusy" @click="showComparison">对比打开时的《{{ openedName || '未命名牌库' }}》</button>
        </div>
      </section>
    </div>
    <div v-if="mobileDetailOpen && selected" class="builder-modal-mask mobile-card-detail-mask" @click.self="mobileDetailOpen = false">
      <section class="mobile-card-detail" role="dialog" aria-modal="true" aria-label="卡牌详情">
        <header><b>卡牌详情</b><span class="detail-count">{{ detailContext }}</span><button aria-label="关闭卡牌详情" @click="mobileDetailOpen = false">×</button></header>
        <CardDetailContent :card="selected" :show-catalog-only="false"/>
        <div v-if="detailEntry && detailEntry.card.id === selected.id && selectedMaster" class="inspect-actions">
          <button :disabled="!appearanceCount(detailEntry)" @click="removeAppearance(detailEntry)">移出一张</button>
          <button :disabled="(counts[selected.id] || 0) >= allowedCopies(selected) || (!doesNotCountTowardMainDeck(selected) && totalCards >= 50)"
            @click="addAppearance(detailEntry)">{{ detailEntry.art ? '加入异画' : '加入主牌' }}</button>
          <button :disabled="benchTotal >= 200 || (benchCounts[selected.id] || 0) >= allowedCopies(selected)"
            @click="addToBench(selected)">加入备选 {{ benchCounts[selected.id] || 0 }}</button>
        </div>
        <div v-if="selectedAlternateArts.length && !MAIN_DECK_TYPES.has(selected.cardType)" class="alternate-art-selector">
          <CardChoiceField :key="selected.id" label="对局卡图" placeholder="使用原始卡图" required :items="artChoices"
            :model-value="alternateArtSelections[selected.id] ?? ''" @update:model-value="selectAlternateArt(selected!.id, $event)"/>
        </div>
      </section>
    </div>
    <div v-if="compareOpen" class="builder-modal-mask" @click.self="compareOpen = false">
      <DeckVersionCompare :deck-id="authenticatedEditor ? activeDeckId || undefined : undefined" :revision="activeDeckRevision || undefined" :opened="openedVersion" :saved="savedVersion" :marked="markedVersion" :current="currentVersion" :cards="byId" :arts="ownedAlternateArts"
        @close="compareOpen = false" @mark="markedVersion = currentVersion" @restore="applyVersion"/>
    </div>
    <div v-if="settingsOpen" class="builder-modal-mask" @click.self="closeEditorSettings">
      <L12SettingsModal @close="closeEditorSettings" @feedback="openEditorFeedback"/>
    </div>
    <div v-if="mobileSavedDecksOpen" class="builder-modal-mask mobile-saved-decks-mask" @click.self="mobileSavedDecksOpen = false">
      <section id="mobile-saved-decks-dialog" class="mobile-saved-decks-dialog" role="dialog" aria-modal="true" aria-labelledby="mobile-saved-decks-title">
        <header><div><p class="kicker">已保存牌库</p><h2 id="mobile-saved-decks-title">选择牌库</h2></div><button type="button" aria-label="关闭已保存牌库" autofocus @click="mobileSavedDecksOpen = false">×</button></header>
        <p class="mobile-saved-decks-current">当前：<b>{{ activeDeckName || '尚未载入已保存牌库' }}</b><span>{{ savedDirectoryTotal }} 个</span></p>
        <form v-if="authenticatedEditor" class="saved-directory-search" @submit.prevent="searchSavedDirectory"><input v-model="savedDirectorySearch" type="search" maxlength="64" aria-label="搜索已保存牌库" placeholder="搜索牌库"><button type="submit" :disabled="savedDirectoryLoading">搜索</button></form>
        <p v-if="savedDirectoryError" class="saved-directory-error" role="status">{{ savedDirectoryError }} <button type="button" :disabled="savedDirectoryLoading" @click="loadSavedDirectory(savedDirectory?.page ?? 1)">重试</button></p>
        <div class="mobile-saved-decks-list">
          <button v-for="deck in savedDirectoryDecks" :key="deck.id || deck.name" type="button" :disabled="deckReadBusy || deckMutationBusy || deletingDeck" :class="{ active: deck.id ? deck.id === activeDeckId : deck.name === activeDeckName }" :aria-current="(deck.id ? deck.id === activeDeckId : deck.name === activeDeckName) ? 'true' : undefined" @click="chooseMobileSavedDeck(deck)">
            <DeckCover variant="compact" :master-id="deck.masterId" :name="deck.name" :master-name="byId.get(deck.masterId)?.nameZh || deck.masterId" :catalog="catalog" :cover-card-ids="savedDeckCoverIds(deck)" :source-card-ids="savedDeckSourceIds(deck)" context="已保存牌库" :meta="savedDeckCountLabel(deck)" :selected="deck.id ? deck.id === activeDeckId : deck.name === activeDeckName"/>
            <span>{{ deckReadBusy ? '正在载入…' : (deck.id ? deck.id === activeDeckId : deck.name === activeDeckName) ? '当前牌库' : '载入牌库' }}</span>
          </button>
          <p v-if="savedDirectoryLoading" class="mobile-saved-decks-empty">正在读取牌库…</p>
          <p v-else-if="!savedDirectoryDecks.length && !savedDirectoryError" class="mobile-saved-decks-empty">{{ savedDirectoryKeyword ? '没有匹配的牌库' : '尚无已保存牌库。请先完成构筑并保存。' }}</p>
        </div>
        <nav v-if="authenticatedEditor && savedDirectory && savedDirectoryTotal" class="saved-directory-pages" aria-label="已保存牌库分页"><button type="button" :disabled="savedDirectoryLoading || savedDirectory.page <= 1" @click="loadSavedDirectory(savedDirectory.page - 1)">上一页</button><span>{{ savedDirectory.page }} / {{ savedDirectoryPages }}</span><button type="button" :disabled="savedDirectoryLoading || savedDirectory.page >= savedDirectoryPages" @click="loadSavedDirectory(savedDirectory.page + 1)">下一页</button></nav>
      </section>
    </div>
    <div v-if="pendingDeleteName" class="builder-modal-mask" @click.self="deletingDeck ? undefined : closePendingDelete()">
      <section class="delete-confirm-dialog" role="dialog" aria-modal="true" aria-labelledby="delete-deck-title">
        <h2 id="delete-deck-title">删除〈{{ pendingDeleteName }}〉？</h2>
        <p v-if="authenticatedEditor">私人历史版本将一并删除。</p>
        <p>牌库删除后不可找回</p>
        <footer><button class="danger" :disabled="deletingDeck" @click="confirmDelete">{{ deletingDeck ? '删除中…' : '继续删除' }}</button><button data-initial-focus :disabled="deletingDeck" @click="closePendingDelete">取消</button></footer>
      </section>
    </div>
    <div v-if="deckImageUrl" class="builder-modal-mask" @click.self="closeDeckImage">
      <section class="deck-image-dialog" role="dialog" aria-modal="true" aria-labelledby="deck-image-title">
        <header><h2 id="deck-image-title">牌库图预览</h2><button aria-label="关闭" @click="closeDeckImage">×</button></header>
        <img :src="deckImageUrl" :alt="`${deckName}牌库图`"/>
        <footer><button class="primary" @click="saveGeneratedDeckImage">下载牌库图</button><button @click="closeDeckImage">关闭</button></footer>
      </section>
    </div>
  </div>
</template>

<style scoped>
.history-tools{display:grid;grid-template-columns:1fr 1fr 1.4fr;gap:5px;padding:4px 0;background:#0b1215}
.history-tools button{min-height:36px;background:#16272b;color:#cde5e6;border:1px solid #3f565b}
.history-tools button:disabled{opacity:.45}
.history-tools button:enabled:hover{border-color:#74d2cc}
.secondary-actions select{max-width:100%;min-width:0;background:#17211f;color:#e1e7df;border:1px solid #52645d;border-radius:5px;padding:8px}.secondary-actions option{background:#17211f;color:#e1e7df}
.alternate-art-status{display:flex;flex:none;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:6px;margin:0;padding:6px 12px;border-bottom:1px solid #675f59;background:#151c20;color:#e0c875;font-size:13px;line-height:1.5}.alternate-art-status span{min-width:0;flex:1 1 220px;overflow-wrap:anywhere}.alternate-art-status button{flex:none;min-height:44px;padding:6px 10px;border:1px solid #617572;background:#142326;color:#eee;font:inherit;font-weight:700}.alternate-art-status button:focus-visible{outline:2px solid #70d7df;outline-offset:2px}
.deck-builder-shell .mobile-saved-decks-dialog{display:flex;flex-direction:column}
.saved-directory-search{display:flex;flex:none;gap:6px;min-width:0;margin:0 0 8px}.saved-directory-search input{box-sizing:border-box;min-width:0;width:100%;min-height:40px;padding:8px;border:1px solid #52615d;background:#080f11;color:#eee}.saved-directory-search button,.saved-directory-pages button,.saved-directory-error button{flex:none;min-height:40px;padding:6px 10px;border:1px solid #52615d;background:#141e21;color:#eee;font:inherit;font-weight:700}.saved-directory-search input:focus-visible,.saved-directory-search button:focus-visible,.saved-directory-pages button:focus-visible,.saved-directory-error button:focus-visible{outline:2px solid #70d7df;outline-offset:2px}.saved-directory-pages{display:flex;flex:none;align-items:center;justify-content:space-between;gap:4px;margin-top:6px}.saved-directory-pages span{min-width:0;font-size:12px;white-space:nowrap}.saved-directory-error{flex:none;margin:0 0 6px;color:#efadb6;font-size:13px;overflow-wrap:anywhere}.saved-directory-pages button:disabled,.saved-directory-search button:disabled{opacity:.5}.mobile-saved-decks-dialog{display:flex;flex-direction:column}.mobile-saved-decks-dialog>header,.mobile-saved-decks-current{flex:none}.mobile-saved-decks-dialog>.saved-directory-search,.mobile-saved-decks-dialog>.saved-directory-error,.mobile-saved-decks-dialog>.saved-directory-pages{margin:8px 12px}.mobile-saved-decks-list{flex:1}.mobile-saved-decks-dialog .saved-directory-search input,.mobile-saved-decks-dialog .saved-directory-search button,.mobile-saved-decks-dialog .saved-directory-pages button{min-height:44px}
.saved-deck-entry{display:grid;align-content:center;gap:6px;min-width:0;min-height:72px;padding:12px;border:1px solid #354041;background:#0b1112;color:#eee;text-align:left;cursor:pointer}.saved-deck-entry:hover,.saved-deck-entry:focus-visible{border-color:#70d7df;background:#12383b}.saved-deck-entry strong{font-size:18px}.saved-deck-entry small{min-width:0;overflow:hidden;color:#9da8a4;text-overflow:ellipsis;white-space:nowrap}
.selected-extra-cards{grid-template-rows:auto minmax(0,1fr)}
.portrait-guide{position:fixed;z-index:3000;inset:0;display:grid;place-items:center;padding:max(18px,env(safe-area-inset-top)) max(18px,env(safe-area-inset-right)) max(18px,env(safe-area-inset-bottom)) max(18px,env(safe-area-inset-left));background:#020609dd;backdrop-filter:blur(8px)}.portrait-guide section{box-sizing:border-box;width:min(420px,100%);padding:22px;border:1px solid #d2b25c;background:#11191d;box-shadow:0 20px 70px #000;text-align:center}.portrait-guide small{color:#62c7ce;font-size:11px;font-weight:900;letter-spacing:.15em}.portrait-guide h2{margin:8px 0;font-size:22px}.portrait-guide p{color:#9aa5a3;font-size:13px;line-height:1.7}.portrait-guide button{min-width:140px;min-height:44px;margin-top:8px;border:1px solid #d2b25c;background:#d2b25c;color:#101313;font-weight:900}
.selected-extra-cards>header{flex-wrap:wrap;gap:6px}
.deck-entry-row>strong{flex:none;white-space:nowrap}
.deck-entry-row>div>small{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.deck-builder-shell{position:absolute;inset:0;display:flex;flex-direction:column;overflow:hidden;background:radial-gradient(circle at 50% 0,rgba(22,108,120,.2),transparent 38%),linear-gradient(135deg,#080b0d,#160b0d 58%,#071216);color:#eee}
.deck-builder-topbar{height:74px;flex:none;display:flex;align-items:center;gap:18px;padding:10px 20px;border-bottom:1px solid #675f59;background:rgba(8,10,12,.94)}
.deck-builder-topbar .draft-state{color:#d9bb70;font-size:11px;line-height:1.2}
.deck-operation-notice{flex:none;margin:0;padding:8px 20px;color:#e0c875;background:#151c20;border-bottom:1px solid #675f59;overflow-wrap:anywhere}
.deck-builder-topbar>div:nth-child(2){margin-right:auto}.deck-builder-topbar small,.kicker{color:#c7a85d;font-size:14px;font-weight:900;letter-spacing:.18em}.deck-builder-topbar h1{margin:2px 0 0;font-size:23px}.deck-builder-topbar label{display:grid;gap:4px;color:#b6bab6;font-size:14px;font-weight:900}.deck-builder-topbar input{width:260px;min-height:38px;padding:8px 11px;font-size:15px;font-weight:900}.deck-builder-topbar button{padding:9px 14px}.deck-builder-topbar .primary{border-color:#e4dfd0;background:#e4dfd0;color:#111;font-weight:900}.deck-builder-topbar .primary:disabled{opacity:.3}.deck-total{display:flex;align-items:baseline;gap:4px;color:#bc5961}.deck-total.valid{color:#5cc1b8}.deck-total b{font-size:25px}.deck-total span{font-size:14px}
.deck-loading{display:grid;flex:1;place-items:center;color:#b7b9b5}.deck-builder-grid{display:grid;grid-template-columns:260px minmax(480px,1fr) 330px;gap:10px;min-height:0;padding:10px}.deck-builder-grid .grand-panel{min-height:0;padding:13px;border-radius:2px}.deck-builder-grid h2{margin:3px 0 12px;font-size:18px}.deck-side-column{display:grid;grid-template-rows:minmax(0,1fr) auto;gap:10px;min-height:0;overflow:hidden}.deck-detail-panel{display:flex;min-height:0;flex-direction:column;overflow:hidden}.empty-detail{color:#7f8985;font-size:14px;line-height:1.6}
.deck-catalog{display:flex;flex-direction:column;overflow:hidden}.deck-catalog>header,.deck-list>header{display:flex;align-items:center;justify-content:space-between;flex:none}.deck-catalog>header span{color:#7f8985;font-size:14px}.catalog-filter-bar{display:grid;grid-template-columns:minmax(180px,1.6fr) repeat(7,minmax(86px,.75fr)) 72px;gap:7px;align-items:end;margin:0 0 10px;padding:9px;border:1px solid #354041;background:#0b1112}.catalog-filter-bar label{display:grid;gap:4px;min-width:0;color:#959f9b;font-size:14px;font-weight:900}.catalog-filter-bar input,.catalog-filter-bar select{width:100%;min-width:0;height:32px}.catalog-filter-bar .filter-reset{height:32px;min-height:32px}.product-filter{display:flex;min-width:0;flex-wrap:wrap;gap:3px;margin:0;padding:0;border:0}.product-filter legend{width:100%;margin-bottom:1px;color:#959f9b;font-size:14px;font-weight:900}.product-filter button{min-height:32px;padding:3px 7px;border:1px solid #4a5552;background:#141a1b;color:#b8bfbb;font-size:12px;font-weight:900}.product-filter button.active{border-color:#70d7df;background:#174e54;color:#fff}.deck-card-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(118px,1fr));gap:9px;overflow:auto;padding:3px 4px 20px}.deck-card{min-width:0;border:1px solid #303638;background:#101416;box-shadow:3px 3px 0 #050607}.deck-card.chosen{border-color:#c5a456}.deck-card.alternate-art-card{border-color:#5c4d2d;background:#17140e}.card-image{position:relative;display:block;width:100%;aspect-ratio:5/7;overflow:hidden;border:0;background:#171d1f}.card-image>.l12-card-image,.card-image>img{width:100%;height:100%;object-fit:cover}.card-image>span{display:grid;height:100%;place-items:center;font-size:24px}.copy-count{position:absolute;right:4px;top:4px;padding:3px 6px;background:#07181a;color:#71d1d0}.deck-card>div{display:grid;gap:2px;padding:7px}.deck-card>div b{overflow:hidden;font-size:14px;text-overflow:ellipsis;white-space:nowrap}.deck-card>div b em{margin-left:5px;padding:1px 4px;border:1px solid #a9883c;color:#dfc66f;font-size:11px;font-style:normal}.deck-card>div small{color:#757d79;font-size:14px}.add-card{width:100%;padding:6px;border:0;border-top:1px solid #303638;color:#cdbb89;font-size:14px}.add-card:disabled{color:#4d5351}
.deck-card.landscape-thumbnail .card-image>.l12-card-image{width:100%;height:100%;transform:none}
.deck-list{display:flex;flex-direction:column;overflow:hidden}.deck-list-header{gap:8px}.deck-list-header :deep(.deck-cover){min-width:0;flex:1}.deck-list-header>b{flex:none;color:#65c4c3;font-size:27px}.deck-entries{flex:1;overflow:auto;padding:7px 0}.deck-entry-row{display:flex;position:relative;isolation:isolate;align-items:center;gap:7px;margin-bottom:5px;padding:6px;overflow:hidden;border:1px solid #354041;border-left:2px solid #3da4ad;background:#111719}.deck-entry-row.alternate-art-banner{min-height:42px;margin:-3px 0 5px 9px;border-left-color:#d0aa4d}.deck-entry-row.alternate-art-banner>span{color:#e4c66d}.deck-entry-row>span{display:grid;width:27px;height:27px;flex:none;place-items:center;background:#080a0b;color:#eee;font-weight:900}.deck-entry-row>div{display:grid;min-width:0;flex:1}.deck-entry-row>div b{overflow:hidden;font-size:14px;text-overflow:ellipsis;white-space:nowrap}.deck-entry-row small{color:#d0d5d1;font-size:14px}.deck-entry-row strong{color:#f0d98e}.deck-entry-row button{width:32px;height:32px;flex:none;border:1px solid #5c6461;background:#101516;color:#eee;font-size:15px;font-weight:900}.deck-entry-row button:hover:not(:disabled){border-color:#70d7df;background:#1b565b}.deck-entry-row button:disabled{color:#9a8b64;opacity:.78}.deck-entries>p{color:#69716e;font-size:14px;line-height:1.6}.builder-card-detail.archive-detail{display:block;min-height:0;flex:1;margin:0 -1px;padding-top:8px;border-top:1px solid #3d4241;border-left:0;overflow-x:hidden;overflow-y:auto;overscroll-behavior:contain;background:#0b0f10}.builder-card-detail :deep(.card-detail-copy){min-width:0}.builder-card-detail :deep(.archive-tags){flex-wrap:wrap}.builder-card-detail :deep(.archive-effect p){max-height:clamp(96px,24vh,240px);overflow-x:hidden;overflow-y:auto;overscroll-behavior:contain;white-space:pre-line;overflow-wrap:anywhere}.deck-list footer{min-height:32px;padding:8px;border-top:1px solid #315854;color:#72c8bd;font-size:14px}.deck-list footer.error{border-color:#673a3d;color:#d2757b}
@media(max-width:1180px){.deck-builder-grid{grid-template-columns:210px minmax(420px,1fr) 290px}.deck-builder-topbar label{display:none}}
@media(max-width:820px){
  .deck-builder-shell{position:fixed;overflow:auto}.deck-builder-topbar{position:sticky;z-index:20;top:0;height:64px;padding:8px;gap:8px}.deck-builder-topbar>div:nth-child(2) small{display:none}.deck-builder-topbar h1{font-size:18px}.deck-builder-topbar button{padding:7px 9px}.deck-total b{font-size:20px}
  .deck-builder-grid{display:flex;flex-direction:column;overflow:visible;padding:8px}.deck-builder-grid .grand-panel{overflow:visible}.deck-side-column{display:contents}.deck-detail-panel{order:1;min-height:520px}.deck-catalog{order:2;min-height:72vh}.deck-list{order:3;min-height:70vh}.deck-card-grid{grid-template-columns:repeat(3,minmax(92px,1fr));max-height:68vh}.deck-entries{max-height:46vh}.catalog-filter-bar{grid-template-columns:repeat(2,minmax(0,1fr))}.catalog-filter-bar .filter-search{grid-column:1/-1}
}
.deck-builder-topbar button{padding:8px 11px;border:1px solid #69716e;background:#171c1d;color:#f1eee5;font-weight:900}.deck-builder-topbar button:hover:not(:disabled){border-color:#70d7df;background:#1b565b;color:#fff}.deck-builder-topbar .back-button{border-color:#d7d2c4;background:#e8e3d7;color:#101314}.deck-builder-topbar .primary{border-color:#e4dfd0;background:#e4dfd0;color:#111}.deck-builder-topbar .delete-deck{border-color:#8c343c;color:#f1a3aa}.deck-builder-topbar button:disabled{color:#717775;background:#252929;opacity:.45}.deck-file-actions{display:flex;gap:6px}.filter-reset{width:100%;min-height:34px;border:1px solid #5d6865;background:#161c1d;color:#eee;font-weight:900}.filter-reset:hover{border-color:#70d7df;background:#1b565b}
.pool-count-controls{display:grid!important;grid-template-columns:1fr 34px 1fr;gap:0!important;padding:0!important;border-top:1px solid #303638}.pool-count-controls button{min-height:32px;border:0;background:#151a1b;color:#e8e4d9;font-size:17px;font-weight:900}.pool-count-controls button:hover:not(:disabled){background:#1d6167;color:#fff}.pool-count-controls strong{display:grid;place-items:center;border-inline:1px solid #303638;background:#090c0d;color:#d7c483;font-size:14px}
.deck-entry-banner{position:absolute;z-index:-2;inset:0;width:100%;height:100%;object-fit:cover;object-position:center 28%;opacity:.56;filter:saturate(.9) contrast(1.12)}.deck-entry-row::after{content:'';position:absolute;z-index:-1;inset:0;background:linear-gradient(90deg,rgba(5,8,9,.91),rgba(9,13,14,.48) 48%,rgba(5,8,9,.88))}.deck-extra-entries :deep(.deck-entry-banner.landscape-thumbnail-image){left:0;top:0;width:100%;height:100%;transform:none}
@media(max-width:1180px){.deck-file-actions button{padding:7px 8px;font-size:14px}}
@media(max-width:820px){.deck-builder-topbar{height:auto;min-height:64px;flex-wrap:wrap}.deck-file-actions{order:5;width:100%;display:grid;grid-template-columns:repeat(3,1fr)}}
.trial-builder{margin:12px 0;padding:10px;border:1px solid #42605a;background:#0a1212}.trial-builder>header,.selected-trials>header{display:flex;align-items:center;justify-content:space-between}.trial-builder>header span,.selected-trials>header span{color:#78d2be;font-size:14px;font-weight:900}.trial-builder>p{margin:5px 0 9px;color:#84918c;font-size:14px;line-height:1.5}.trial-options{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px}.trial-options button{min-width:0;padding:6px;border:1px solid #384744;background:#101817;color:#e9e5dc;text-align:left}.trial-options button.selected{border-color:#6cd5b4;background:#17332c}.trial-options b,.trial-options small{display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:14px}.trial-options small{margin-top:3px;color:#85908c;font-size:14px}.trial-thumb{display:block;width:100%;aspect-ratio:8/5;margin-bottom:5px;overflow:hidden;background:#080b0b}.trial-thumb img{width:100%;height:100%;object-fit:contain}
.selected-extra-cards{flex:none;display:grid;gap:4px;max-height:150px;padding:8px 0;border-top:1px solid #3d4241}.selected-extra-cards>header{display:flex;align-items:center;justify-content:space-between}.selected-extra-cards>header span{color:#78d2be;font-size:14px;font-weight:900}.deck-extra-entries{overflow-y:auto;overscroll-behavior:contain}
.trial-thumb.upright img{width:100%;height:100%;object-fit:cover;transform:translate(-50%,-50%)}.automatic-extra-builder{border-color:#8a6a3d}
.catalog-tabs{display:grid;grid-template-columns:repeat(3,1fr);gap:5px;margin:0 0 10px}.catalog-tabs button,.choose-special{min-height:32px;border:1px solid #48504e;background:#101617;color:#c8cfcb;font-weight:900}.catalog-tabs button.active,.choose-special:hover:not(:disabled){border-color:#73d4d8;background:#194b50;color:#fff}.choose-special{width:100%;border-width:1px 0 0}.empty-extra{grid-column:1/-1;padding:32px;color:#8b9490;text-align:center}
.builder-modal-mask{position:fixed;z-index:1000;inset:0;display:grid;place-items:center;padding:20px;background:rgba(0,4,7,.82);backdrop-filter:blur(6px)}.delete-confirm-dialog,.deck-image-dialog{width:min(92vw,520px);border:1px solid #8b7650;background:#111719;color:#f4f0e6;box-shadow:0 22px 80px #000;padding:22px}.delete-confirm-dialog h2,.deck-image-dialog h2{margin:0;font-size:20px}.delete-confirm-dialog p{margin:18px 0;color:#d9c9af;font-weight:900}.delete-confirm-dialog footer,.deck-image-dialog footer{display:flex;justify-content:center;gap:10px}.delete-confirm-dialog button,.deck-image-dialog button{min-width:120px;padding:10px 16px;border:1px solid #66716e;background:#171d1f;color:#f4f0e6;font-weight:900}.delete-confirm-dialog .danger{border-color:#a23943;background:#681f28;color:#fff}.deck-image-dialog{width:min(94vw,1100px)}.deck-image-dialog>header{display:flex;align-items:center;justify-content:space-between;margin-bottom:14px}.deck-image-dialog>header button{min-width:42px}.deck-image-dialog>img{display:block;width:100%;max-height:70vh;object-fit:contain;background:#070a0c}.deck-image-dialog footer{margin-top:14px}.deck-image-dialog .primary{border-color:#d9bc72;background:#d9bc72;color:#111}.mobile-saved-decks-dialog{display:grid;box-sizing:border-box;width:min(720px,92vw);height:min(680px,78dvh);max-height:calc(100dvh - 24px);grid-template-rows:auto auto minmax(0,1fr);overflow:hidden;border:1px solid #66736f;background:#0b1112;color:#f2eee5;box-shadow:0 24px 80px #000}.mobile-saved-decks-dialog>header{display:flex;align-items:flex-start;justify-content:space-between;gap:12px;padding:14px 16px;border-bottom:1px solid #374240}.mobile-saved-decks-dialog>header h2{margin:3px 0 0}.mobile-saved-decks-dialog>header button{width:44px;height:44px;flex:none;border:1px solid #63706d;background:#151d1f;color:#fff;font-size:24px}.mobile-saved-decks-current{display:flex;min-width:0;align-items:center;gap:6px;margin:0;padding:10px 16px;border-bottom:1px solid #303a39;color:#8e9995}.mobile-saved-decks-current b{min-width:0;overflow:hidden;color:#f2eee5;text-overflow:ellipsis;white-space:nowrap}.mobile-saved-decks-current span{margin-left:auto;white-space:nowrap}.mobile-saved-decks-list{display:grid;min-height:0;align-content:start;gap:8px;padding:12px 16px max(12px,env(safe-area-inset-bottom));overflow-x:hidden;overflow-y:auto;overscroll-behavior:contain}.mobile-saved-decks-list>button{display:grid;min-width:0;grid-template-columns:minmax(0,1fr) auto;align-items:stretch;padding:0;border:1px solid #3e4a48;background:#101719;color:#eee;text-align:left}.mobile-saved-decks-list>button.active{border-color:#73d4d8;background:#123e42;box-shadow:inset 3px 0 #86e8ee}.mobile-saved-decks-list>button :deep(.deck-profile){min-width:0;border:0;background:transparent}.mobile-saved-decks-list>button>span{display:grid;min-width:84px;place-items:center;padding:8px;border-left:1px solid #3e4a48;color:#d5c382;font-weight:900}.mobile-saved-decks-empty{display:grid;min-height:180px;place-items:center;margin:0;color:#8d9793;text-align:center}.mobile-saved-decks-nav-trigger,.mobile-saved-decks-side-trigger{display:none}
.mobile-saved-decks-list{grid-auto-rows:max-content}.mobile-saved-decks-list>button{overflow:visible;border-radius:0}.mobile-saved-decks-list>button :deep(.deck-cover){min-width:0}
.deck-center-column{display:flex;min-width:0;min-height:0;flex-direction:column;gap:7px}.workspace-tabs{display:grid;grid-template-columns:repeat(3,1fr);gap:5px;flex:none}.workspace-tabs button,.deck-mobile-nav button{min-height:36px;border:1px solid #48504e;background:#101617;color:#c8cfcb;font-weight:900}.workspace-tabs button.active,.deck-mobile-nav button.active{border-color:#73d4d8;background:#194b50;color:#fff}.deck-center-column>.grand-panel{flex:1}.deck-mobile-nav,.mobile-filter-trigger,.mobile-filter-header,.mobile-filter-apply{display:none}.catalog-filter-bar{grid-template-columns:repeat(auto-fit,minmax(92px,1fr))}.catalog-filter-bar .filter-search{grid-column:span 2}.deck-card.invalid,.deck-entry-row.invalid{border-color:#a74a52}.entry-issue,.deck-entry-row em{color:#f09199;font-size:12px;font-style:normal}.add-to-bench{width:100%;min-height:30px;border:0;border-top:1px solid #303638;background:#111719;color:#cdbb89;font-weight:900}.deck-sections{min-height:0;flex:1;overflow:auto;padding:7px 0}.deck-zone{border-bottom:1px solid #343b3c}.deck-zone>header{display:grid;gap:3px;padding:5px 0}.deck-zone>header>button{display:grid;grid-template-columns:1fr auto auto;gap:8px;align-items:center;width:100%;min-height:32px;border:0;background:#0b1112;color:#eee;text-align:left}.deck-zone>header>button b{color:#74ccc8}.deck-zone>header>button i{color:#8d9692;font-size:12px;font-style:normal}.deck-zone>header>small{color:#8d9692;font-size:12px}.deck-zone-body>p{color:#77817d;font-size:13px}.deck-zone .deck-entry-row button[aria-label="加入主牌库"]{width:42px;font-size:12px}.deck-insight-panel{overflow:auto}.deck-insight-panel>header{display:flex;align-items:flex-start;justify-content:space-between;gap:16px}.deck-insight-panel>header>strong{max-width:55%;color:#e07e86;text-align:right}.deck-insight-panel>header>strong.valid{color:#72c8bd}.stats-overview{margin-top:12px}.stats-overview h3{margin:0 0 8px}.stats-note{margin:0 0 8px;color:#a5afab;font-size:12px;line-height:1.5}.deck-cost-curve+.stats-note{margin:8px 0 0}.stats-summary{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:8px}.stats-summary article,.stats-block{padding:12px;border:1px solid #354041;background:#0b1112}.stats-summary article{display:grid;gap:5px}.stats-summary small,.stats-summary span{color:#8f9995}.stats-summary b{font-size:24px}.stats-block{margin-top:10px}.stats-block h3{margin:0 0 10px}.stats-columns{display:grid;grid-template-columns:1fr 1fr;gap:10px}.stat-filter{display:flex;width:100%;justify-content:space-between;padding:10px 6px;background:transparent;color:inherit;border:0;border-bottom:1px solid #2c3434}.stat-filter:hover,.stat-filter[aria-pressed=true]{background:#194b50;color:white}.hand-workspace>header p{margin:4px 0;color:#8f9995}.hand-workspace>header button{min-height:38px}.editor-opening-hand{display:grid;grid-template-columns:repeat(6,minmax(90px,1fr));gap:10px;margin-top:18px}.editor-opening-hand article{display:grid;gap:5px;min-width:0}.editor-opening-hand :deep(.l12-card-image){width:100%;aspect-ratio:5/7;object-fit:cover}.editor-opening-hand b,.editor-opening-hand small{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.editor-opening-hand small{color:#8f9995}.mobile-card-detail{width:min(94vw,620px);max-height:90vh;overflow:auto;padding:14px;border:1px solid #6c7774;background:#0b1112}.mobile-card-detail>header{display:flex;position:sticky;z-index:1;top:-14px;align-items:center;justify-content:space-between;padding:8px;background:#0b1112}.mobile-card-detail>header button{width:40px;height:40px}.mobile-card-detail :deep(.archive-detail){grid-template-columns:1fr}
@media(max-width:820px){
  .deck-builder-shell{overflow:hidden}.deck-builder-topbar{position:relative;z-index:20;max-height:42vh;overflow:auto}.deck-builder-topbar>div:nth-child(2),.deck-total{display:none}.deck-file-actions{flex:none}
  .deck-mobile-nav{display:grid;grid-template-columns:repeat(3,1fr);gap:4px;padding:6px 8px;border-bottom:1px solid #394141;background:#080d0e}.deck-mobile-nav button{min-height:42px}
  .deck-builder-grid{display:block;flex:1;min-height:0;overflow:auto;padding:8px}.deck-side-column{display:none}.deck-center-column{min-height:100%}.deck-center-column>.grand-panel{min-height:0}.deck-list{min-height:100%;overflow:visible}.deck-builder-grid[data-mobile-pane="pool"] .deck-list,.deck-builder-grid[data-mobile-pane="insights"] .deck-list,.deck-builder-grid[data-mobile-pane="deck"] .deck-center-column{display:none}.deck-builder-grid[data-mobile-pane="pool"] .workspace-tabs{display:none}.deck-builder-grid[data-mobile-pane="insights"] .workspace-tabs button:first-child{display:none}.deck-builder-grid[data-mobile-pane="insights"] .workspace-tabs{grid-template-columns:repeat(2,1fr)}
  .deck-catalog{min-height:100%;overflow:visible}.deck-card-grid{grid-template-columns:repeat(2,minmax(0,1fr));max-height:none;overflow:visible}.mobile-filter-trigger{display:flex;align-items:center;justify-content:center;gap:6px;min-height:42px;margin-bottom:8px}.mobile-filter-trigger span{display:grid;width:22px;height:22px;place-items:center;border-radius:50%;background:#194b50}.catalog-filter-bar{display:none;position:fixed;z-index:1200;right:0;bottom:0;left:0;grid-template-columns:repeat(2,minmax(0,1fr));max-height:min(82vh,680px);margin:0;padding:14px max(14px,env(safe-area-inset-right)) max(14px,env(safe-area-inset-bottom)) max(14px,env(safe-area-inset-left));overflow:auto;border:1px solid #6a7773;background:#0b1112;box-shadow:0 -18px 60px #000}.catalog-filter-bar.mobile-open{display:grid}.mobile-filter-header{display:flex;grid-column:1/-1;align-items:center;justify-content:space-between}.mobile-filter-header button{width:40px;height:40px}.catalog-filter-bar .filter-search,.catalog-filter-bar .product-filter-control,.mobile-filter-apply{grid-column:1/-1}.mobile-filter-apply{display:block;min-height:44px}.stats-summary{grid-template-columns:repeat(2,1fr)}.stats-columns{grid-template-columns:1fr}.editor-opening-hand{grid-template-columns:repeat(2,minmax(0,1fr))}.deck-sections{overflow:visible}.deck-entry-row button{width:34px;height:34px}.deck-zone .deck-entry-row button[aria-label="加入主牌库"]{width:48px}.mobile-card-detail-mask{padding:max(10px,env(safe-area-inset-top)) max(10px,env(safe-area-inset-right)) max(10px,env(safe-area-inset-bottom)) max(10px,env(safe-area-inset-left))}
}
@media(min-width:821px) and (max-width:1439px){.deck-builder-grid{grid-template-columns:210px minmax(420px,1fr) 300px}.editor-opening-hand{grid-template-columns:repeat(3,1fr)}.stats-summary{grid-template-columns:repeat(2,1fr)}}
@media(max-height:520px) and (min-width:821px) and (max-width:900px){.deck-builder-topbar{height:auto;min-height:58px;padding:6px 8px;gap:7px}.deck-builder-topbar>div:nth-child(2),.deck-total{display:none}.deck-file-actions{min-width:0;overflow-x:auto}.deck-builder-grid{grid-template-columns:minmax(0,1fr) 280px;padding:6px}.deck-side-column{display:none}.workspace-tabs button{min-height:32px}.deck-card-grid{grid-template-columns:repeat(auto-fill,minmax(94px,1fr))}.catalog-filter-bar{grid-template-columns:repeat(4,minmax(76px,1fr));max-height:118px;overflow:auto}}
.deck-builder-grid{grid-template-columns:calc(var(--l12-card-detail-sidebar-width,274px) - 56px) minmax(480px,1fr) var(--l12-card-detail-sidebar-width,274px)}
.workspace-tabs{grid-template-columns:repeat(auto-fit,minmax(120px,1fr))}
.catalog-filter-bar{position:static;z-index:auto;grid-template-columns:repeat(2,minmax(0,1fr));margin:0;padding:0;border:0;background:transparent}.catalog-filter-bar .filter-search,.catalog-filter-bar .product-filter-control{grid-column:1/-1}.deck-card-grid{grid-template-columns:repeat(auto-fill,minmax(138px,1fr));gap:10px}.deck-card.landscape-thumbnail .card-image{aspect-ratio:8/5}.deck-card.landscape-thumbnail .card-image>.l12-card-image{position:static;width:100%;height:100%;transform:none}.deck-card>div b,.deck-card>div small{display:block;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.trial-thumb img{position:static;width:100%;height:100%;transform:none}.trial-thumb{aspect-ratio:8/5}
@media(max-width:1180px) and (min-width:821px){.deck-builder-grid{grid-template-columns:200px minmax(420px,1fr) 260px}}
@media(max-width:820px){.deck-mobile-nav{grid-template-columns:repeat(auto-fit,minmax(86px,1fr))}.catalog-filter-bar{display:grid;position:static;max-height:none;padding:0;overflow:visible;border:0;box-shadow:none}.deck-card-grid{grid-template-columns:repeat(2,minmax(0,1fr))}.deck-builder-grid[data-mobile-pane="insights"] .deck-center-column{display:flex}.deck-builder-grid[data-mobile-pane="insights"] .deck-catalog{display:none}}
@media(max-height:520px) and (min-width:821px) and (max-width:900px){.deck-builder-grid{grid-template-columns:minmax(0,1fr) 260px}.deck-card-grid{grid-template-columns:repeat(auto-fill,minmax(108px,1fr))}.catalog-tabs button{min-height:38px}.pool-count-controls{grid-template-columns:minmax(38px,1fr) 14px minmax(38px,1fr)}.pool-count-controls button{min-width:38px;min-height:38px}}
.deck-builder-shell button{line-height:1.25;text-align:center;text-wrap:balance;white-space:normal}.deck-builder-topbar{height:auto;min-height:74px}.deck-builder-topbar>div:nth-child(2) small{font-size:clamp(11px,.8vw,14px)}.deck-builder-topbar h1{font-size:clamp(18px,1.35vw,23px)}.deck-builder-topbar button{min-height:42px;min-width:0;padding-inline:clamp(8px,.8vw,14px)}.deck-file-actions{position:relative;align-items:stretch}.more-actions-trigger{display:none}.secondary-actions{display:contents}.deck-side-column{grid-template-rows:minmax(0,1fr) auto}.deck-builder-grid.detail-collapsed .deck-side-column{grid-template-rows:auto auto}.deck-detail-panel.collapsed{padding:6px}.detail-panel-heading{display:flex;align-items:flex-start;justify-content:space-between;gap:8px}.detail-panel-heading>div:first-child{min-width:0}.detail-panel-actions{display:flex;flex:none;gap:5px}.detail-panel-heading h2{margin-bottom:0}.detail-panel-heading button{min-height:34px;padding:5px 8px;border:1px solid #59666e;background:#11191c;color:#eee}.deck-builder-grid.detail-collapsed{grid-template-columns:52px minmax(480px,1fr) var(--l12-card-detail-sidebar-width,274px)}.deck-detail-panel.collapsed .detail-panel-heading>div:first-child{display:none}.deck-detail-panel.collapsed .detail-panel-heading{height:100%;align-items:center;justify-content:center}.deck-detail-panel.collapsed .detail-panel-heading button{writing-mode:vertical-rl}.product-filter-control{display:grid;position:relative;z-index:31;min-width:0;gap:4px;color:#959f9b;font-size:14px;font-weight:900}.pool-selector-trigger{width:100%;min-width:0;min-height:32px;border:1px solid #5d6865;background:#161c1d;color:#eee;font-weight:900}.product-filter-control .product-filter{position:absolute;z-index:30;top:calc(100% + 6px);left:0;display:flex;width:min(430px,72vw);flex-wrap:wrap;gap:6px;margin:0;padding:12px;border:1px solid #63716e;background:#0b1112;box-shadow:0 18px 50px #000}.product-filter-control .product-filter legend{padding:0 5px;color:#c8d0cd;font-weight:900}.product-filter-control .pool-selector-close{margin-left:auto}.catalog-filter-count{align-self:center;color:#8f9b98;font-size:12px;white-space:nowrap}.catalog-filter-bar{display:grid;grid-template-columns:minmax(180px,2fr) repeat(7,minmax(86px,1fr)) auto;gap:7px;margin-bottom:10px}.catalog-filter-bar label{min-width:0}.catalog-filter-bar .filter-search{grid-column:auto}.catalog-filter-bar input,.catalog-filter-bar select{min-width:0;width:100%}.editor-opening-hand{grid-template-columns:repeat(auto-fit,minmax(135px,1fr));align-items:start}.editor-opening-hand article{grid-template-rows:auto auto auto auto}.editor-opening-hand :deep(.l12-card-image){display:block;width:100%;height:auto;aspect-ratio:5/7;object-fit:contain;background:#050708}.editor-opening-hand b{overflow:visible;text-overflow:clip;white-space:normal;overflow-wrap:anywhere}.editor-opening-hand em{color:#7f8b88;font-size:11px;font-style:normal;line-height:1.35;overflow-wrap:anywhere}
@media(max-width:1180px) and (min-width:821px){.deck-builder-grid.detail-collapsed{grid-template-columns:48px minmax(420px,1fr) 260px}.catalog-filter-bar{grid-template-columns:repeat(4,minmax(0,1fr))}.catalog-filter-bar .filter-search{grid-column:span 2}}
@media(max-width:820px){.deck-builder-topbar{align-items:center}.deck-builder-topbar>label{display:grid!important;order:4;width:100%}.deck-builder-topbar>label input{box-sizing:border-box;width:100%}.deck-file-actions{grid-template-columns:repeat(3,minmax(0,1fr))}.more-actions-trigger{display:block}.secondary-actions{display:none}.secondary-actions.open{position:absolute;z-index:80;right:0;top:calc(100% + 5px);display:grid;width:min(250px,86vw);gap:5px;padding:8px;border:1px solid #65716e;background:#0d1416;box-shadow:0 18px 50px #000}.secondary-actions.open button{min-height:44px}.catalog-filter-bar{grid-template-columns:repeat(2,minmax(0,1fr));max-height:none;overflow:visible}.catalog-filter-bar .filter-search{grid-column:1/-1}.editor-opening-hand{grid-template-columns:repeat(2,minmax(0,1fr))}.saved-deck-options{grid-template-columns:1fr}.mobile-saved-decks-nav-trigger{display:block}.mobile-saved-decks-mask{padding:max(10px,env(safe-area-inset-top)) max(10px,env(safe-area-inset-right)) max(10px,env(safe-area-inset-bottom)) max(10px,env(safe-area-inset-left))}.mobile-saved-decks-dialog{width:min(92vw,620px);height:min(78dvh,680px)}.mobile-saved-decks-list{padding-inline:10px}.mobile-saved-decks-list>button{grid-template-columns:minmax(0,1fr)}.mobile-saved-decks-list>button>span{min-height:36px;border-top:1px solid #3e4a48;border-left:0}}
@media(max-height:520px) and (min-width:821px) and (max-width:900px){.catalog-filter-bar{grid-template-columns:repeat(4,minmax(76px,1fr));max-height:none;overflow:visible}.editor-opening-hand{grid-template-columns:repeat(3,minmax(120px,1fr))}}
/* Natural portrait is explicitly editor-only. Legacy logical landscape and
   desktop three-column geometry remain under their existing selectors. */
/* Short/narrow landscape must scroll filters and cards as one owner. Keeping
   a second shrinking card-grid scroller lets the filters consume its viewport. */
@media(max-width:1180px),(max-height:640px){
  .deck-builder-shell:not(.portrait-editor) .deck-center-column>.deck-catalog.grand-panel{min-height:0;overflow-x:hidden;overflow-y:auto;overscroll-behavior:contain}
  .deck-builder-shell:not(.portrait-editor) .deck-center-column>.deck-insight-panel.grand-panel{overflow-y:auto}
  .deck-builder-shell:not(.portrait-editor) .deck-catalog>.catalog-filter-bar{flex:none;max-height:none;overflow:visible}
  .deck-builder-shell:not(.portrait-editor) .deck-catalog>.deck-card-grid{flex:none;max-height:none;overflow:visible}
}
.portrait-editor{position:fixed;inset:auto;top:var(--l12-editor-visible-top,0px);left:var(--l12-editor-visible-left,0px);width:var(--l12-editor-visible-width,100vw);height:var(--l12-editor-visible-height,100dvh);box-sizing:border-box;padding:env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left);overflow:hidden}
.portrait-editor .deck-builder-topbar{display:grid;grid-template-columns:minmax(0,1fr) auto;flex:none;min-height:0;max-height:none;overflow:visible;padding:8px;gap:6px}
.portrait-editor .deck-builder-topbar>div:nth-child(2){display:none}
.portrait-editor .back-button{justify-self:start;min-height:38px;padding:5px 8px}
.portrait-editor .deck-total{display:flex;grid-column:2;grid-row:1;align-items:baseline;gap:4px;min-width:0}
.portrait-editor .deck-total b{font-size:22px}.portrait-editor .deck-total span{font-size:12px}
.portrait-editor .deck-builder-topbar>label{grid-column:1;order:initial;width:auto;font-size:12px;min-width:0}
.portrait-editor .deck-builder-topbar>label input{width:100%;min-width:0;min-height:40px;font-size:16px}
.portrait-editor .deck-file-actions{grid-column:2;grid-row:2;order:initial;display:grid!important;width:auto;grid-template-columns:1fr!important;gap:4px;align-self:end}
.portrait-editor .deck-file-actions>.primary{min-height:40px}.portrait-editor .more-actions-trigger{display:block;min-height:32px;padding:4px 8px}
.portrait-editor .secondary-actions{display:none}.portrait-editor .secondary-actions.open{display:grid;position:absolute;right:0;top:calc(100% + 5px);width:min(250px,calc(100vw - 24px));max-height:calc(var(--l12-editor-visible-height,100dvh) - 145px);overflow:auto;overscroll-behavior:contain;z-index:80}
.portrait-editor .deck-mobile-nav{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));flex:none;padding:4px 8px;gap:4px}.portrait-editor .deck-mobile-nav button{min-height:38px}.portrait-editor .mobile-saved-decks-nav-trigger{display:block}
.portrait-editor .deck-operation-notice{flex:none;max-height:52px;overflow:auto;margin:0;padding:5px 8px;font-size:12px;overflow-wrap:anywhere}
.portrait-editor .deck-builder-grid,.portrait-editor .deck-builder-grid.detail-collapsed{display:block;flex:1;min-height:0;min-width:0;overflow:auto;padding:8px;overscroll-behavior:contain}
.portrait-editor .deck-side-column{display:none}.portrait-editor .deck-center-column{min-height:0}.portrait-editor .deck-catalog,.portrait-editor .deck-list,.portrait-editor .deck-insight-panel,.portrait-editor .deck-sections{min-height:0;max-height:none;overflow:visible}
.portrait-editor .deck-builder-grid[data-mobile-pane="deck"] .deck-center-column,.portrait-editor .deck-builder-grid[data-mobile-pane="pool"] .deck-list,.portrait-editor .deck-builder-grid[data-mobile-pane="insights"] .deck-list{display:none}
.portrait-editor .deck-builder-grid[data-mobile-pane="pool"] .workspace-tabs{display:none}.portrait-editor .deck-builder-grid[data-mobile-pane="insights"] .deck-catalog{display:none}.portrait-editor .deck-builder-grid[data-mobile-pane="insights"] .workspace-tabs{grid-template-columns:repeat(2,minmax(0,1fr))}.portrait-editor .deck-builder-grid[data-mobile-pane="insights"] .workspace-tabs button:first-child{display:none}
.portrait-editor .catalog-tabs button{min-height:38px}.portrait-editor .catalog-filter-bar{display:grid;position:static;grid-template-columns:repeat(2,minmax(0,1fr));max-height:none;padding:8px;margin-bottom:8px;overflow:visible;box-shadow:none}.portrait-editor .catalog-filter-bar .filter-search{grid-column:1/-1}.portrait-editor .catalog-filter-bar input{font-size:16px}
.portrait-editor .catalog-filter-bar .product-filter-control{grid-column:auto}.portrait-editor .product-filter-control .product-filter{width:min(300px,calc(100vw - 52px));box-sizing:border-box}
.portrait-editor .deck-card-grid{grid-template-columns:repeat(2,minmax(0,1fr))!important;max-height:none;overflow:visible;gap:8px;align-items:start}
.portrait-editor .deck-card .card-image{width:100%;height:auto;aspect-ratio:5/7}.portrait-editor .deck-card .card-image :deep(.l12-card-image){width:100%;height:100%;object-fit:contain}
.portrait-editor .pool-count-controls button,.portrait-editor .add-to-bench,.portrait-editor .choose-special{min-height:40px}.portrait-editor .deck-entry-row button{min-width:36px;min-height:40px}
.portrait-editor .stats-summary{grid-template-columns:repeat(2,minmax(0,1fr))}.portrait-editor .stats-columns{grid-template-columns:1fr}.portrait-editor .editor-opening-hand{grid-template-columns:repeat(2,minmax(0,1fr))}
.portrait-editor .builder-modal-mask{box-sizing:border-box;inset:auto;top:var(--l12-editor-visible-top,0px);left:var(--l12-editor-visible-left,0px);width:var(--l12-editor-visible-width,100vw);height:var(--l12-editor-visible-height,100dvh);padding:max(12px,env(safe-area-inset-top)) max(10px,env(safe-area-inset-right)) max(12px,env(safe-area-inset-bottom)) max(10px,env(safe-area-inset-left));overflow:hidden}
.portrait-editor .mobile-card-detail{box-sizing:border-box;width:100%;max-height:100%;overscroll-behavior:contain}.portrait-editor .mobile-saved-decks-dialog{width:100%;height:min(680px,100%);max-height:100%}
.portrait-editor .mobile-saved-decks-list>button{grid-template-columns:minmax(0,1fr)}.portrait-editor .mobile-saved-decks-list>button>span{min-height:36px;border-top:1px solid #3e4a48;border-left:0}
.portrait-editor .delete-confirm-dialog,.portrait-editor .deck-image-dialog{box-sizing:border-box;width:100%;max-height:100%;overflow:auto}.portrait-editor .delete-confirm-dialog footer,.portrait-editor .deck-image-dialog footer{display:grid;grid-template-columns:repeat(2,minmax(0,1fr))}.portrait-editor .delete-confirm-dialog button,.portrait-editor .deck-image-dialog button{min-width:0}
.portrait-editor.editor-modal-open .deck-builder-grid{overflow:hidden;touch-action:none}.portrait-deck-issue{color:#f09199;margin:5px 0;font-size:13px}
@media(min-width:600px){.portrait-editor .deck-mobile-nav{grid-template-columns:repeat(4,minmax(0,1fr))}.portrait-editor .deck-card-grid{grid-template-columns:repeat(3,minmax(0,1fr))!important}.portrait-editor .catalog-filter-bar{grid-template-columns:repeat(4,minmax(0,1fr))}}
@media(min-width:600px){html[data-l12-card-size="small"] .portrait-editor .deck-card-grid{grid-template-columns:repeat(4,minmax(0,1fr))!important}html[data-l12-card-size="large"] .portrait-editor .deck-card-grid{grid-template-columns:repeat(2,minmax(0,1fr))!important}}
:global(html[data-l12-editor-portrait="true"] .single-card-picker-mask){box-sizing:border-box;inset:auto;top:var(--l12-editor-visible-top,0px);left:var(--l12-editor-visible-left,0px);width:var(--l12-editor-visible-width,100vw);height:var(--l12-editor-visible-height,100dvh);padding:max(8px,env(safe-area-inset-top)) max(8px,env(safe-area-inset-right)) max(8px,env(safe-area-inset-bottom)) max(8px,env(safe-area-inset-left))}
:global(html[data-l12-editor-portrait="true"] .single-card-picker){width:100%;height:100%;max-height:100%;min-height:0}
:global(html[data-l12-editor-portrait="true"] .single-card-filters){display:grid!important;grid-template-columns:repeat(2,minmax(0,1fr));gap:5px;padding:6px;overflow-x:visible;min-width:0}
:global(html[data-l12-editor-portrait="true"] .single-card-filters :is(input,select)){box-sizing:border-box;min-width:0!important;width:100%!important;min-height:44px!important;flex:initial!important}
:global(html[data-l12-editor-portrait="true"] .single-card-filters select){height:44px!important}
:global(html[data-l12-editor-portrait="true"] .single-card-filters input){grid-column:1/-1}
.mobile-saved-decks-list>button{transition:transform .3s cubic-bezier(.4,0,.2,1)}
@media(hover:hover) and (pointer:fine){.mobile-saved-decks-list>button:hover,.mobile-saved-decks-list>button:focus-visible{transform:translateY(-4px)}.mobile-saved-decks-list>button:hover :deep(.deck-cover),.mobile-saved-decks-list>button:focus-visible :deep(.deck-cover){transform:none}}

.representative-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(90px,1fr));gap:7px}.representative-card{min-width:0;padding:5px;border:1px solid #354041;background:#0d1315;color:#eee;text-align:left}.representative-card.chosen{border-color:#d8bd6a}.representative-card:disabled{opacity:.55}.representative-card strong,.representative-card small{display:block;overflow:hidden;text-overflow:ellipsis}.representative-card strong{min-height:2.5em}.representative-card small{color:#99a7a6}.representative-image{display:block;position:relative;aspect-ratio:5/7}.representative-image :deep(img){width:100%;height:100%;object-fit:contain}.representative-image i,.representative-number{position:absolute;top:2px;padding:2px 5px;background:#101719;color:#ead27f;font-style:normal}.representative-image i{right:2px}.representative-number{left:2px}.representatives h3 small{font-size:12px;color:#aab6b4}

/* Keep the pool and its selection controls on the same visual plane. */
.deck-builder-shell .deck-builder-topbar {
  gap: 10px;
  padding: 8px 14px;
  min-height: 0;
  border-color: #33444b;
  background: linear-gradient(180deg,#15232a,#0c151a);
}
.deck-builder-topbar > button.back-button {
  background: transparent;
  border-color: transparent;
  color: #9cd5d4;
}
.deck-builder-shell .deck-builder-topbar button {
  white-space: nowrap;
  font-size: 14px;
  padding-inline: 10px;
}
.deck-builder-topbar .deck-total { white-space: nowrap; flex: none; color: #edb77a }
.deck-builder-topbar .deck-total.valid { color: #6edbd0 }
.deck-builder-topbar > label { min-width: 0; flex: 1 1 185px; max-width: 330px }
.deck-builder-topbar > label input,.deck-catalog .catalog-filter-bar input {
  box-sizing: border-box;
  width: 100%;
  min-width: 0;
  color: #eef5f4;
  border-color: #42545d;
  background: #090f15;
}
.deck-builder-topbar > div:nth-child(2) { flex: none; white-space: nowrap }
.deck-builder-topbar .deck-file-actions .secondary-actions button { font-size: 13px }
.deck-builder-topbar .deck-file-actions { flex: 0 1 auto; min-width: 0 }
.deck-builder-topbar .deck-file-actions > .primary:enabled {
  background: linear-gradient(172deg,#f3d98b,#d7b156 75%,#bd9347);
  border-color: #e6c274;
  box-shadow: inset 0 1px #ffedac, inset 0 -2px #967239;
  color: #191507;
}
.deck-builder-topbar .deck-file-actions > .primary:disabled { opacity: .55 }
.deck-builder-grid .grand-panel:is(.deck-catalog,.deck-detail-panel,.deck-list) {
  border-color: transparent;
  background: linear-gradient(175deg,#152129,#0b1319 58%,#0a1015);
  box-shadow: none;
  padding: 8px;
}
.deck-builder-grid .deck-catalog { container: pool / inline-size; min-width: 0 }
.deck-builder-grid .deck-catalog .deck-card:not(.invalid) {
  border-color: transparent;
  background: transparent;
  box-shadow: none;
}
.deck-builder-grid .deck-catalog .deck-card.chosen:not(.invalid) {
  background: linear-gradient(0deg,#173538,transparent 65%);
  box-shadow: inset 0 -2px #67d0ca;
}
.deck-catalog .deck-card > div:not(.pool-count-controls) small { color: #a2b3bb }
.deck-catalog .deck-card :is(.choose-special,.add-to-bench) { border-inline: 0; border-color: #354a50; color: #b3dbdc }
.deck-catalog .deck-card .pool-count-controls { background: #0b161b; border-color: #2e454b }
.deck-catalog .deck-card .pool-count-controls button:enabled { color: #93dfd8 }
.deck-builder-shell :is(.catalog-tabs,.workspace-tabs,.deck-mobile-nav) button {
  margin: 0;
  border: 0;
  border-bottom: 2px solid #293942;
  background: transparent;
  color: #b2bebe;
  box-shadow: none;
}
.deck-builder-shell :is(.catalog-tabs,.workspace-tabs,.deck-mobile-nav) button.active {
  border-bottom-color: #6ad2cf;
  background: linear-gradient(0deg,#1c4147,transparent);
  color: #efffff;
}
.deck-builder-shell :is(button,input,select):focus-visible { outline: 2px solid #ffe0a0; outline-offset: -2px }
.deck-builder-shell .pool-navigation { display: flex; align-items: center; gap: 12px; margin-bottom: 8px }
.deck-builder-shell .pool-navigation .catalog-tabs { flex: 1; margin: 0 }
.pool-navigation > span { font-size: 13px; color: #afc1c6; white-space: nowrap }
.deck-builder-shell .deck-catalog > .catalog-filter-bar {
  display: grid;
  grid-template-columns: minmax(148px,1.55fr) repeat(4,minmax(0,1fr));
  border: 0;
  padding: 0;
  gap: 6px;
  background: transparent;
  margin: 0 0 8px;
  overflow: visible;
  max-height: none;
}
.deck-catalog .catalog-filter-bar :is(.filter-search,.product-filter-control) { grid-column: auto }
.deck-catalog .catalog-filter-bar :is(label,.product-filter-control) { gap: 2px; color: #a6b9bf; font-size: 12px }
.deck-catalog .catalog-filter-bar :is(input,select,button) { font-size: 13px; padding-inline: 6px }
.deck-catalog .catalog-filter-bar .product-filter { left: auto; right: 0; max-height: 200px; overflow-y: auto; min-width: 0; max-width: 54cqw }
.deck-catalog .catalog-filter-bar .filter-reset { color: #a4cecf; background: transparent; border-color: #455960 }
@container pool (max-width: 635px) {
  .deck-builder-shell .deck-catalog > .catalog-filter-bar {
    grid-template-columns: repeat(3,minmax(0,1fr));
    gap: 5px;
  }
  .deck-catalog .catalog-filter-bar .filter-search,
  .deck-catalog .catalog-filter-bar label:last-of-type { grid-column: span 2 }
  .deck-catalog .catalog-filter-bar .filter-search input { font-size: 16px }
  .deck-catalog .catalog-filter-bar .product-filter { left: 0; right: auto; max-width: 96cqw }
  .deck-catalog .catalog-filter-bar :is(input,select,.pool-selector-trigger,.filter-reset) {
    height: 38px;
    min-height: 38px;
    padding-inline: 4px;
  }
  .deck-builder-shell .pool-navigation { gap: 5px }
  .deck-builder-shell .pool-navigation .catalog-tabs button { padding-inline: 3px; font-size: 14px }
  .pool-navigation > span { font-size: 12px }
}
@container pool (min-width: 380px) and (max-width: 635px) {
  .deck-builder-shell .deck-catalog > .catalog-filter-bar { grid-template-columns: repeat(4,minmax(0,1fr)) }
  .deck-catalog .catalog-filter-bar .product-filter { left: auto; right: 0 }
}
@media (min-width: 821px) and (max-width: 1180px) {
  .deck-builder-shell:not(.portrait-editor) .deck-catalog > .deck-card-grid {
    grid-template-columns: repeat(auto-fill,minmax(min(100%,108px),1fr));
  }
  .deck-detail-panel .detail-panel-heading .kicker { display: none }
  .deck-detail-panel .detail-panel-heading h2 { font-size: 15px }
  .deck-detail-panel .detail-panel-actions button { font-size: 13px; padding-inline: 5px }
}
@media (max-width: 820px), (max-width: 900px) and (max-height: 520px), (max-width: 960px) and (max-height: 480px) {
  /* The mobile pane switcher already exposes the list and opens card details on demand. */
  .deck-builder-shell:not(.portrait-editor) .deck-builder-grid[data-mobile-pane] {
    display: block;
    overflow-y: auto;
    min-width: 0;
  }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-grid .deck-side-column { display: none }
  .deck-builder-shell:not(.portrait-editor) .deck-center-column > .deck-catalog.grand-panel {
    height: auto;
    overflow: visible;
  }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-grid[data-mobile-pane="deck"] .deck-center-column,
  .deck-builder-shell:not(.portrait-editor) .deck-builder-grid:not([data-mobile-pane="deck"]) .deck-list { display: none }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar button { padding-inline: 5px; font-size: 13px }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar > label input { width: 100%; min-width: 0 }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar > label { min-width: 58px }
  .deck-builder-shell:not(.portrait-editor) .deck-catalog > .deck-card-grid {
    grid-template-columns: repeat(auto-fill,minmax(106px,1fr));
  }
}
@media (max-width: 1300px), (max-height: 540px) {
  .deck-builder-shell .deck-builder-topbar > div:nth-child(2) { display: none }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar { display: flex; gap: 6px; flex-wrap: nowrap; padding: 6px 8px; overflow: visible; height: auto }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar > label { display: block !important; width: auto; order: initial }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar .deck-total { display: flex }
  .deck-builder-shell:not(.portrait-editor) .deck-file-actions { display: flex !important; overflow: visible; width: auto; margin-left: auto; flex: none }
  .deck-builder-shell .deck-file-actions .more-actions-trigger { display: block }
  .deck-builder-shell .deck-file-actions .secondary-actions:not(.open) { display: none }
  .deck-builder-shell .deck-file-actions .secondary-actions.open {
    position: absolute; z-index: 80; inset: calc(100% + 4px) 0 auto auto;
    box-sizing: border-box; display: grid; width: min(260px,84vw); gap: 5px; padding: 8px;
    border: 1px solid #455960; background: #0d181e;
    max-height: calc(var(--l12-editor-visible-height,100dvh) - 134px); overflow: auto;
  }
  .deck-builder-shell .deck-file-actions .secondary-actions.open button { min-height: 44px }
}
.deck-builder-shell.portrait-editor .deck-builder-topbar { padding: 6px 8px; gap: 4px 8px }
.deck-builder-shell.portrait-editor .deck-builder-topbar > label { max-width: none }
.deck-builder-shell.portrait-editor .deck-file-actions { overflow: visible }
.deck-builder-shell.portrait-editor .deck-mobile-nav { display: flex; flex-wrap: wrap; gap: 2px }
.deck-builder-shell.portrait-editor .deck-mobile-nav button { flex: 1 1 auto; font-size: 13px; padding-inline: 4px; min-height: 42px }
.deck-builder-shell.portrait-editor .deck-catalog { padding: 6px }
.deck-builder-shell.portrait-editor .deck-card-grid { gap: 6px }
@media (max-height: 520px) {
  .deck-builder-shell:not(.portrait-editor) .deck-mobile-nav { padding-block: 2px }
  .deck-builder-shell:not(.portrait-editor) .deck-mobile-nav button { min-height: 36px; font-size: 13px }
  .deck-builder-shell:not(.portrait-editor) .deck-catalog .pool-navigation { margin-bottom: 4px }
  .deck-builder-shell:not(.portrait-editor) .deck-catalog .catalog-filter-bar { gap: 4px; margin-bottom: 4px }
  .deck-builder-shell:not(.portrait-editor) .catalog-filter-bar :is(input,select,.pool-selector-trigger,.filter-reset) {
    min-height: 34px; height: 34px;
  }
  @container pool (min-width: 480px) and (max-width: 635px) {
    .deck-builder-shell:not(.portrait-editor) .deck-catalog > .catalog-filter-bar {
      grid-template-columns: minmax(112px,1.35fr) repeat(4,minmax(0,1fr));
    }
    .deck-builder-shell .deck-catalog .catalog-filter-bar :is(.filter-search,label:last-of-type) { grid-column: auto }
    .deck-catalog .catalog-filter-bar .product-filter { max-width: 55cqw }
  }
}
.deck-catalog .pool-options { display: contents }
.deck-builder-shell :is(.builder-card-detail,.mobile-card-detail) :deep(dl) {
  display: grid;
  grid-template-columns: none;
  grid-auto-flow: column;
  grid-auto-columns: minmax(0,1fr);
  grid-template-rows: auto auto;
  background: transparent;
  gap: 2px 4px;
  margin-block: 10px;
}
.deck-builder-shell :is(.builder-card-detail,.mobile-card-detail) :deep(dl:empty) { display: none }
.deck-builder-shell :is(.builder-card-detail,.mobile-card-detail) :deep(dl > :is(dt,dd)) {
  margin: 0;
  padding: 0;
  border: 0;
  text-align: left;
  overflow-wrap: anywhere;
}
.deck-builder-shell .builder-card-detail :deep(.archive-effect p) { max-height: none; overflow: visible }
/* Sticky positioning leaves the original grid tracks and scroll anchors intact. */
@media (max-width: 820px), (max-width: 900px) and (max-height: 520px), (max-width: 960px) and (max-height: 480px) {
  .deck-catalog .catalog-filter-bar .product-filter-control { position: static }
  .deck-catalog .catalog-filter-bar .product-filter-control .product-filter {
    box-sizing: border-box;
    inset: 0 0 auto;
    width: 100%;
    max-width: none;
    max-height: min(270px,100dvh - 160px);
    padding: 8px;
    flex-flow: column nowrap;
    overflow: hidden;
    background: #102029;
  }
  .deck-catalog .catalog-filter-bar:has(.product-filter) { box-shadow: 0 -9px #11212a, 0 5px #11212a }
  .deck-catalog .product-filter legend { float: left; padding: 0; font-size: 13px }
  .deck-catalog .pool-options {
    display: flex;
    flex-wrap: wrap;
    gap: 5px;
    min-height: 0;
    overflow-y: auto;
    overscroll-behavior: contain;
  }
  .deck-catalog .product-filter .pool-selector-close {
    flex: none;
    min-width: 76px;
    min-height: 36px;
    color: #f0d693;
    border-color: #756642;
  }
  .deck-builder-shell .deck-catalog > .catalog-filter-bar[data-recalled] {
    position: sticky;
    top: 0;
    z-index: 3;
    background: #11212a;
    box-shadow: 0 -5px #11212a, 0 5px #11212a, 0 9px 12px #0007;
  }
}
@media (hover:hover) {
  .deck-builder-shell :is(.catalog-tabs,.workspace-tabs,.deck-mobile-nav) button:hover { color: white; background-color: #1a3036 }
  .deck-builder-grid .deck-catalog .deck-card:not(.invalid):hover { background-color: #192a30 }
}

/* Keep the save state beside construction feedback without displacing the card pool. */
.deck-builder-shell .deck-builder-topbar {
  box-sizing: border-box;
  height: 58px;
  padding-block: 6px;
}
.deck-builder-shell .deck-builder-topbar > label { display: block; margin-left: auto }
.deck-builder-topbar .deck-total b { font-size: 24px; font-variant-numeric: tabular-nums }
.deck-builder-topbar .deck-total > span { font-size: 13px; color: #b4c8cc }
.deck-builder-shell .deck-file-actions .secondary-actions:not(.open) button {
  background: transparent;
  border-color: transparent;
  color: #c0d4d8;
}
.deck-builder-shell .deck-file-actions .secondary-actions:not(.open) .delete-deck { color: #e3a69f }
.deck-builder-shell .deck-file-actions .secondary-actions button:hover:enabled { color:#fff; background:#234049 }
.deck-builder-shell :is(button,input,select):focus-visible { outline: 2px solid #81ddd8; outline-offset: -2px }
.editor-feedback {
  display: flex;
  align-items: baseline;
  flex: none;
  gap: 0 14px;
  padding: 4px 16px;
  flex-wrap: wrap;
  max-height: 18%;
  overflow: auto;
  font-size: 13px;
  line-height: 18px;
  color: #a9c2c6;
  background: #0b161c;
  overflow-wrap: anywhere;
}
.editor-feedback b { color: #87d9cd; white-space: nowrap }
.editor-feedback .pending,.editor-feedback .advisory,.editor-feedback .operation { color: #ebc981 }
.editor-feedback .issue { color: #ffb4a6 }
.deck-list > footer.deck-summary {
  display: flex;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 4px;
  font-size: 12px;
  padding: 8px 0;
  color: #a9c0c6;
}
.deck-summary b { color: #e7edeb; font-size: 14px; font-variant-numeric: tabular-nums }
.deck-builder-grid .deck-list .deck-entry-row { border: none; border-left: 2px solid #4e888e }
.deck-builder-grid .deck-list .deck-entry-row button { border-color: transparent; background: #071017b3 }
.deck-builder-grid .deck-list .deck-entry-row button:enabled:hover { background: #22515a }
.deck-catalog .deck-card.inspecting .card-image { outline: 2px solid #ebce8b; outline-offset: -2px }
.deck-catalog .deck-card .pool-count-controls {
  display: grid;
  grid-template-columns: 1fr minmax(42px,auto) 1fr;
  border: 0;
  background: #0a161b;
}
.deck-catalog .deck-card .pool-count-controls button { width:100%; min-width:0; min-height:36px; border:0; background:transparent }
.deck-catalog .pool-count-controls strong { display:flex;align-items:center;justify-content:center;gap:3px;white-space:nowrap;border:0;background:transparent;font-size:15px; font-variant-numeric:tabular-nums; color:#f1f3ed }
.deck-catalog .pool-count-controls strong.full { color:#85d6cc }
.deck-catalog .pool-count-controls strong small { font-size:12px; display:inline; color:#a9bdc1 }
.deck-catalog .deck-card .add-to-bench { font-size:13px; border:none; background:transparent; color:#a2bfc6 }
.deck-catalog .deck-card :is(.add-to-bench,.pool-count-controls button):enabled:hover { background:#1c3c43; color:white }
.mobile-card-detail :deep(.card-detail-copy h2) { margin:4px 0 8px; font-size:20px }
.mobile-card-detail :deep(.card-detail-copy dt) { color:#adc0c5; font-size:13px }
.mobile-card-detail :deep(.card-detail-copy dd) { color:#f4e9ce; font-weight:700 }
.mobile-card-detail :deep(.archive-effect p) { margin-block:5px; line-height:1.55; max-height:none; overflow:visible }
.mobile-card-detail .detail-count { margin:0 10px 0 auto; flex:none; font-size:13px; color:#92dad4 }
@media (min-width:1181px) {
  @container pool (min-width:600px) and (max-width:940px) {
    .deck-builder-shell .deck-catalog > .deck-card-grid { grid-template-columns: repeat(5,minmax(0,1fr)) }
  }
}
@media (max-width: 820px), (max-width: 900px) and (max-height: 520px), (max-width: 960px) and (max-height: 480px) {
  .editor-feedback { padding: 3px 8px; gap: 0 9px; font-size: 12px; line-height: 17px }
  .deck-builder-shell .deck-mobile-nav { display:flex; gap:4px; flex:none; padding:2px 6px; background:#0a1217 }
  .deck-builder-shell .deck-mobile-nav button { display:block; flex:1; min-height:38px; padding-inline:4px; font-size:13px }
  .deck-builder-shell .deck-builder-grid[data-mobile-pane="pool"] .workspace-tabs { display:none }
  .deck-builder-shell .deck-builder-grid[data-mobile-pane="insights"] .workspace-tabs button:first-child { display:none }
  .deck-builder-shell .deck-builder-grid[data-mobile-pane="insights"] .workspace-tabs { grid-template-columns:repeat(2,minmax(0,1fr)) }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar { height:52px; min-height:52px; max-height:none; overflow:visible; z-index:20 }
  .deck-builder-shell:not(.portrait-editor) .deck-builder-grid[data-mobile-pane] { flex:1; padding:4px }
  .deck-builder-shell:not(.portrait-editor) .deck-center-column { min-height:0; height:auto }
  .deck-builder-shell:not(.portrait-editor) .deck-catalog > .deck-card-grid { max-height:none; overflow:visible; grid-template-columns:repeat(auto-fill,minmax(min(100%,140px),1fr)) }
  .deck-builder-shell .deck-catalog .deck-card .pool-count-controls button { min-height:40px }
}
.deck-builder-shell.portrait-editor .deck-builder-topbar { height:auto; grid-template-columns:minmax(0,1fr) auto; gap:3px 8px; padding:4px 8px }
.deck-builder-shell.portrait-editor .deck-builder-topbar > label { width:100%; margin:0 }
.deck-builder-shell.portrait-editor .deck-file-actions { display:flex!important; gap:4px }
.deck-builder-shell.portrait-editor .deck-file-actions > button { padding-inline:6px; min-height:40px; font-size:13px }
.deck-builder-shell.portrait-editor .deck-total { justify-self:end }
.deck-builder-shell.portrait-editor .deck-total b { font-size:21px }

@media (min-width: 530px) and (max-width: 900px) and (max-height: 520px), (min-width: 901px) and (max-width: 960px) and (max-height: 480px) {
  .deck-builder-shell .mobile-card-detail {
    display:grid;
    grid-template-columns:minmax(0,34%) minmax(0,1fr);
    column-gap:16px;
    align-content:start;
    width:min(740px,95vw);
    padding:10px 14px;
  }
  .deck-builder-shell .mobile-card-detail > header { grid-column:1/-1; top:-10px; padding:0 0 6px }
  .deck-builder-shell .mobile-card-detail :deep(.archive-detail-image) {
    width:100%; max-width:none; height:min(62vh,260px); margin:0;
  }
  .deck-builder-shell .mobile-card-detail :deep(.archive-detail-image img) { object-fit:contain }
  .deck-builder-shell .mobile-card-detail :deep(.card-detail-copy) { min-width:0 }
  .deck-builder-shell .deck-list-header { justify-content:flex-start; gap:clamp(16px,4vw,36px) }
  .deck-builder-shell .deck-list-header > b::before { content:"主牌"; display:block; color:#a9c0c6; font-size:12px; text-align:center }
  .deck-builder-shell .deck-list { display:grid; grid-template-columns:minmax(0,1fr) auto; align-content:start; align-items:center }
  .deck-builder-shell .deck-list .deck-summary { grid-row:1; grid-column:2; gap:clamp(14px,4vw,36px); padding-right:12px; border:0 }
  .deck-builder-shell .deck-list .deck-summary span { display:grid; gap:2px; text-align:center }
  .deck-builder-shell .deck-list .deck-summary b { font-size:18px }
  .deck-builder-shell .deck-list .deck-sections { grid-column:1/-1 }
  .deck-builder-shell .deck-list-header :deep(.deck-cover) { max-width:220px }
  .deck-builder-shell .deck-list,.deck-builder-shell .deck-sections { overflow:visible; height:auto; min-height:0 }
  .deck-builder-shell .deck-list .deck-entry-row button { min-height:40px; min-width:38px }
}

.practice-options,.practice-tools{display:flex;align-items:center;flex-wrap:wrap;gap:6px 12px;margin:8px 0}
.practice-options label{display:flex;align-items:center;gap:6px;min-height:42px;cursor:pointer}
.practice-options input{width:18px;height:18px;flex:none;accent-color:#dfbb70}
.practice-tools{justify-content:space-between;border-block:1px solid #46515a;padding:8px 0}
.practice-tools strong{color:#edcb86}
.practice-note,.practice-options small{color:#bcc7ca;line-height:1.5;font-size:13px;margin:6px 0}
.hand-workspace .editor-opening-hand button,.hand-workspace .practice-confirm{min-height:44px;border:1px solid #56717a;border-radius:0;padding:5px 8px;background:#132831;color:#e8f5fb;cursor:pointer}
.hand-workspace .editor-opening-hand button[aria-pressed=true],.hand-workspace .practice-confirm{background:#eaca82;border-color:#eaca82;color:#121a20;font-weight:700}
.hand-workspace .editor-opening-hand .practice-chosen{outline:2px solid #eaca82;outline-offset:2px}
.hand-workspace .practice-confirm:disabled{opacity:.55;cursor:default}
.hand-workspace>header button{min-height:44px;border-radius:0}
.practice-options small{flex-basis:100%}
@media(max-width:820px){
  .hand-workspace .editor-opening-hand{grid-template-columns:repeat(3,minmax(0,1fr));gap:12px 8px;margin-top:12px}
  .hand-workspace .editor-opening-hand article{grid-template-rows:auto auto auto 1fr auto;height:100%}
  .hand-workspace .editor-opening-hand b{font-size:13px;line-height:1.35}
  .hand-workspace .editor-opening-hand small{white-space:normal;overflow-wrap:anywhere;font-size:11px}
  .hand-workspace .editor-opening-hand button{font-size:13px;padding:4px 2px}
  .practice-options{gap:0;font-size:14px}
  .practice-options label{width:100%}
  .practice-tools{font-size:13px}
  .practice-tools span{min-width:0;flex:1 1 140px}
}
.deck-quick-actions{display:none}
.check-desktop,.deck-quick-actions button,.deck-checklist button,.inspect-actions button{background:#122229;color:#e5ebeb;border:1px solid #42606a;border-radius:0;cursor:pointer;font:inherit;padding:6px 10px}
.check-desktop{margin-left:auto;padding:3px 9px;color:#f1cf86}
.deck-checklist{box-sizing:border-box;display:grid;gap:10px;width:min(460px,100%);max-height:100%;min-height:0;overflow:auto;overscroll-behavior:contain;padding:0 16px 16px;background:#091419;border:1px solid #977644;color:#e5ebeb;line-height:1.5;overflow-wrap:anywhere}
.deck-checklist header,.correction,.inspect-actions,.check-trigger{display:flex;align-items:center;justify-content:space-between;gap:8px}
.deck-checklist header{position:sticky;top:0;background:#091419;border-bottom:1px solid #405055;padding:8px 0;color:#f3d493;font-size:18px;z-index:1}
.deck-checklist p{margin:0;font-size:14px}
.deck-checklist button,.inspect-actions button{min-height:42px;text-align:left}
.deck-checklist header button{font-size:21px;line-height:1;width:42px;text-align:center}
.check-file{display:grid;gap:6px;border-top:1px solid #37464a;padding-top:10px}
.check-file p,.check-counts{color:#c2d1d2}
.deck-checklist .warning,.correction b,.check-trigger b{color:#f2cb83}
.correction b,.check-trigger b{white-space:nowrap;flex:none}
.deck-checklist .ready,.check-trigger .ready{color:#90e4c6}
.deck-checklist button:disabled,.deck-quick-actions button:disabled,.inspect-actions button:disabled{opacity:.55;cursor:default}
.inspect-actions{grid-column:1/-1;gap:6px;padding:6px 0;background:#0a151a}
.inspect-actions button{flex:1;text-align:center;font-size:14px}
@media (max-width:820px),(max-width:900px) and (max-height:520px),(max-width:960px) and (max-height:480px){
  .deck-builder-shell .check-desktop{display:none}
  .deck-builder-shell .deck-quick-actions{display:flex;flex:none;gap:5px;background:#081115;border-top:1px solid #394b50;padding:3px 6px max(3px,env(safe-area-inset-bottom));font-size:13px}
  .deck-quick-actions button{min-height:40px}
  .deck-quick-actions .check-trigger{flex:1;min-width:0;padding-inline:8px;gap:4px}
  .deck-builder-shell .checklist-mask{align-items:end;justify-items:center;justify-content:center;padding:8px 6px max(8px,env(safe-area-inset-bottom));box-sizing:border-box}
  .deck-checklist{max-height:calc(100dvh - 18px - env(safe-area-inset-bottom));padding-inline:12px}
  .deck-builder-shell .editor-feedback .issue{display:none}
  .deck-builder-shell .deck-builder-topbar .back-button{flex:none;padding-inline:4px;min-width:46px}
  .deck-builder-shell .back-button span{display:none}
  .deck-builder-shell:not(.portrait-editor) .deck-builder-topbar .deck-total,.deck-builder-shell.portrait-editor .deck-builder-topbar .deck-total{display:none}
  .deck-builder-shell.portrait-editor .deck-builder-topbar{grid-template-columns:auto minmax(0,1fr) auto;gap:4px}
  .deck-builder-shell.portrait-editor .deck-builder-topbar > label{grid-column:2;grid-row:1}
  .deck-builder-shell.portrait-editor .deck-builder-topbar .deck-file-actions{grid-column:3;grid-row:1;display:flex!important;width:auto}
  .deck-builder-shell .checklist-mask{grid-template-columns:minmax(0,1fr);justify-content:stretch}
  .deck-checklist{width:min(460px,100%);justify-self:center}
  .deck-builder-shell .mobile-card-detail > header button{border-radius:0}
  .deck-builder-shell .mobile-card-detail .inspect-actions{position:sticky;bottom:-2px;z-index:1;border-top:1px solid #42535b;box-shadow:0 14px #0a151a}
  .deck-builder-shell .mobile-card-detail .inspect-actions button{font-size:13px;padding-inline:2px}
}
</style>

<style src="./collection.css"></style>
