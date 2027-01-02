import { watch } from 'vue'
import { persistentLocalStorage as localStorage } from './browserStorage'
import { readDeckCache, requireDeckCache, commitDeckCache, interpretDeckSelection,
  DeckCacheStorageError, type ReadableDeckCache, type DeckSelectionAliases } from './deckCacheStorage'
import { encodeDeckCache, decodeDeckCache } from './deckCacheCodec'
import { deckCacheDatabase, deckDatabaseScope, fingerprintLegacyDeckRaw, type DeckDatabaseState, type LegacyDeckImport } from './deckCacheDatabase'
import { deckDraftSessionId } from './site/deckEditorDraft'

import { normalizeLookupCardType } from './cardPresentation'
import { factionLabel, isOfficialFaction, normalizeFactionKey } from './factionPresentation'
import { validateOptionalDeckCoverCardIds } from './deckCover'
import { getDeckCoverRequestHeaders, getRepresentativeDeckRequestHeaders, getEffectiveOperationsPolicy, platformRequest, platformState, type OperationsCardRestriction } from './platform'
import { deploymentPath, deploymentBasePath } from './deploymentBase'
import moraleIdentityData from '../../../服务端WebSocket/TwelveLegions/Data/morale-identities.json'
import thirdSeason from '../../../服务端WebSocket/TwelveLegions/Data/cards.s3.json'
import ex02 from '../../../服务端WebSocket/TwelveLegions/Data/cards.ex02.json'
import cardProductInclusionsData from '../../../服务端WebSocket/TwelveLegions/Data/card-product-inclusions.json'
import cardArchiveAssetsData from '../../../服务端WebSocket/TwelveLegions/Data/card-archive-assets.json'
import seasonTwoRulesData from '../../../服务端WebSocket/TwelveLegions/Data/cards.s2.json'
import {
  NORMAL_OPENING_HAND_CARD_TYPES,
  bypassesNormalDrawDeck,
  isDerivedDeckSpecialCard,
  isNormalOpeningHandCard,
  normalOpeningHandCopies,
} from './openingHandEligibility'

export { isNormalOpeningHandCard, normalOpeningHandCopies }

export interface DeckCard {
  id: string
  number: string
  nameZh: string
  cardType: string
  isCounterTactic?: boolean
  product: string
  faction: string
  imageUrl?: string
  thumbnailUrl?: string
  cost?: number
  hp?: number
  troops?: number
  disasterLevel?: number
  trialValue?: number
  rarity?: string
  deckLimit?: number
  traits?: string[]
  profession?: string
  effect?: string
  canonicalMoraleId?: string
  archiveBaseCardId?: string
  products?: string[]
  collaboration?: string
}

export interface MoraleIdentity {
  faction: string
  displayName: string
  canonicalCardId: string
  versionCardIds: string[]
  godPowerCardId?: string
  godPowerDisplayName?: string
  godPowerDisplayNumber?: string
  godPowerEffectText?: string
}

export interface SavedL12Deck {
  /** Only account-owned decks have a server-issued identity and revision. */
  id?: string
  revision?: number
  publicationId?: string | null
  publicationVersion?: number | null
  name: string
  masterId: string
  cardIds: string[]
  moraleIds: string[]
  specialIds: string[]
  benchIds?: string[]
  alternateArtSelections?: Record<string, string>
  alternateArtCopies?: Record<string, string[]>
  representativeCardIds?: string[]
  updatedAt: string
}

export interface PrivateDeckSummaryCounts {
  main: number
  uncountedMain: number
  morale: number
  special: number
  bench: number
}

export interface PrivateDeckSummary {
  id: string
  revision: number
  name: string
  masterId: string
  updatedAt: string
  publicationId: string | null
  publicationVersion: number | null
  counts: PrivateDeckSummaryCounts
  /** Older summary servers omit this field; new summaries provide at most three main-card IDs. */
  coverCardIds?: string[]
  legal: boolean
  legalityReason: string | null
}

export interface PrivateDeckSummaryPage {
  items: PrivateDeckSummary[]
  total: number
  page: number
  pageSize: number
  generation: number
  permissionVersion: number
  catalogVersion: string
  policyVersion: number
  facets: {
    masters: Array<{ masterId: string; count: number }>
    legal: number
    illegal: number
  }
}

export interface PrivateDeckSummaryQuery {
  page?: number
  pageSize?: number
  keyword?: string
  masterId?: string
  legal?: boolean
  sort?: 'latest' | 'name'
  exactName?: string
  publicationId?: string
}

export interface OfficialL12PresetDeck {
  name: string
  masterId: string
  cardIds: string[]
  moraleIds: string[]
  specialIds?: string[]
}

interface LookupCard {
  cardNo: string
  name: string
  type: string
  faction: string
  cost?: number | null
  attack?: number | null
  health?: number | null
  disasterLevel?: number | null
  trialValue?: number | null
  deckLimit?: number | null
  rarity?: string | null
  image?: string
  effectText?: string
  tags?: string[]
  subType?: string
}

const STORAGE_KEY = 'l12-custom-decks-v1'
const STORAGE_KEY_V2 = 'l12-custom-decks-v2'
export const SELECTED_DECK_KEY = 'l12-selected-custom-deck'
export const L12_DECK_SELECTION_SCOPES = [
  'ranked', 'casual', 'friendly', 'sandbox-player', 'sandbox-opponent',
] as const
export type L12DeckSelectionScope = typeof L12_DECK_SELECTION_SCOPES[number]
// Tournament check-in reuses the shared selector without persisting over a
// matchmaking, room, or sandbox preference.
export type L12DeckPickerScope = L12DeckSelectionScope | 'tournament'
export const MAIN_DECK_TYPES = NORMAL_OPENING_HAND_CARD_TYPES

/** 费用筛选按规则费用维度处理；没有印刷费用的非主宰卡归入0费，但仍不伪造卡面数字。 */
export function filterableCardCost(card: Pick<DeckCard, 'cardType' | 'cost'>): number | null {
  return card.cardType === 'master' ? null : (card.cost ?? 0)
}
const AUTOMATIC_EXTRA_CARD_IDS: Readonly<Record<string, readonly string[]>> = {
  'S01-02M1': ['S01-02M2'],
}
// These cards are created by a master effect during a match. They are shown
// in the same extra-card area so their owned alternate art can be selected in
// the existing card detail panel without adding a second editor flow.
const DERIVED_EXTRA_CARD_IDS: Readonly<Record<string, readonly string[]>> = {
  'S02-01M1': ['S02-01S1'],
  'S03-01M1': ['S03-01S1', 'S03-01S2', 'S03-01S3'],
  'S02-06M1': ['S02-06S2'],
}

interface CardProductInclusion {
  cardId: string
  cardPool: string
  products: string[]
}

interface CardArchiveAsset {
  id: string
  baseCardId: string
  number?: string
  nameZh?: string
  effect?: string
  product: string
  products: string[]
  rarity: string
  sourceArchiveName: string
}
const seasonTwoIdentityById = new Map((seasonTwoRulesData as Array<{
  id: string; cardType: string; isCounterTactic?: boolean; deckLimit?: number
}>).map(card => [card.id, card]))

const lookupFactionMap: Record<string, string> = {
  通用: 'universal', 天廷: 'tianting', 高天原: 'gaotianyuan', 阿斯加德: 'asgard',
  太阳城: 'taiyangcheng', 奥林匹斯: 'olympus', 彼界: 'otherworld', 天灾: 'disaster',
}

export const moraleIdentities = moraleIdentityData as MoraleIdentity[]
export const cardArchiveProducts = cardProductInclusionsData.products as string[]
const productInclusions = cardProductInclusionsData.cards as CardProductInclusion[]
const productInclusionsByCardId = new Map(productInclusions.map(entry => [entry.cardId, entry]))
const productInclusionsByNormalizedCardId = new Map(productInclusions.map(entry => [entry.cardId.toLocaleLowerCase(), entry]))
const cardArchiveAssets = cardArchiveAssetsData.cards as CardArchiveAsset[]
const productLabelsByBaseCardId = new Map<string, Set<string>>()
function addProductLabels(cardId: string, products: readonly string[]) {
  const labels = productLabelsByBaseCardId.get(cardId) ?? new Set<string>()
  for (const product of products) if (product.trim()) labels.add(product)
  productLabelsByBaseCardId.set(cardId, labels)
}
for (const entry of productInclusions) {
  addProductLabels(entry.cardId, entry.products)
  const archiveBaseId = cardArchiveAssets.find(asset => asset.id === entry.cardId)?.baseCardId
  if (archiveBaseId) addProductLabels(archiveBaseId, entry.products)
}
for (const asset of cardArchiveAssets) addProductLabels(asset.baseCardId, asset.products)
const moraleIdentityByFaction = new Map(moraleIdentities.map(identity => [identity.faction, identity]))
const moraleIdentityByVersion = new Map(moraleIdentities.flatMap(identity =>
  identity.versionCardIds.map(cardId => [cardId, identity] as const)))
const moraleIdentityByGodPower = new Map(moraleIdentities.filter(identity => identity.godPowerCardId)
  .map(identity => [identity.godPowerCardId!, identity] as const))

export function canonicalMoraleCardId(cardId: string) {
  return (moraleIdentityByVersion.get(cardId) ?? moraleIdentityByGodPower.get(cardId))?.canonicalCardId ?? cardId
}

export function displayCardNumber(card: Pick<DeckCard, 'id' | 'number'>) {
  return card.number
}

export function cardProductsForIds(cardIds: readonly string[]) {
  const included = new Set(cardIds.flatMap(cardId => productInclusionsByNormalizedCardId.get(cardId.toLocaleLowerCase())?.products ?? []))
  return [
    ...cardArchiveProducts.filter(product => included.delete(product)),
    ...[...included].sort((left, right) => left.localeCompare(right, 'zh-CN', { numeric: true })),
  ]
}

function withProductInclusions(card: DeckCard): DeckCard {
  const inclusion = typeof productInclusionsByCardId === 'undefined' || typeof productInclusionsByCardId.get !== 'function'
    ? undefined : productInclusionsByCardId.get(card.id)
  const normalizedInclusion = typeof productInclusionsByNormalizedCardId === 'undefined'
    || typeof productInclusionsByNormalizedCardId.get !== 'function'
    ? undefined : productInclusionsByNormalizedCardId.get(card.id.toLocaleLowerCase())
  // Some lightweight catalog-contract fixtures compile this helper in
  // isolation; keep that contract valid while the real catalog uses the
  // merged base-card map above.
  const labels = new Set(typeof productLabelsByBaseCardId === 'undefined'
    ? [] : productLabelsByBaseCardId.get(card.id) ?? [])
  for (const product of [...(inclusion?.products ?? []), ...(normalizedInclusion?.products ?? [])]) labels.add(product)
  return labels.size ? { ...card, products: [...labels] } : card
}

/**
 * A playable card can be present in several products. Keep the base product as
 * a fallback for older cards, but expose every catalogued inclusion to callers
 * that build product filters.
 */
export function cardProductLabels(card: Pick<DeckCard, 'product' | 'products'>) {
  const labels = (card.products ?? []).filter((value): value is string => Boolean(value && value.trim()))
  return labels.length ? [...new Set(labels)] : card.product ? [card.product] : []
}

export function deckProductOptions(cards: readonly Pick<DeckCard, 'product' | 'products'>[]) {
  const available = new Set(cards.flatMap(cardProductLabels))
  return [
    ...cardArchiveProducts.filter(product => available.delete(product)),
    ...[...available].sort((left, right) => left.localeCompare(right, 'zh-CN', { numeric: true })),
  ]
}

export function automaticExtraCardIdsForMaster(masterId: string | null | undefined) {
  return [...(masterId ? AUTOMATIC_EXTRA_CARD_IDS[masterId] ?? [] : [])]
}

export function derivedExtraCardIdsForMaster(masterId: string | null | undefined) {
  return [...(masterId ? DERIVED_EXTRA_CARD_IDS[masterId] ?? [] : [])]
}

function normalizeMoraleCatalogCard(card: DeckCard): DeckCard {
  const identity = moraleIdentityByVersion.get(card.id)
  if (identity) return { ...card, nameZh: identity.displayName, canonicalMoraleId: identity.canonicalCardId }
  const powerIdentity = moraleIdentityByGodPower.get(card.id)
  return powerIdentity
    ? { ...card, nameZh: powerIdentity.godPowerDisplayName ?? '神力·奥林匹斯', canonicalMoraleId: powerIdentity.canonicalCardId }
    : card
}

function normalizeCardDimensions(card: DeckCard): DeckCard {
  if (card.cardType === 'gallery-card') return card
  if (card.cardType === 'master') return { ...card, cost: undefined, troops: undefined }
  const hasCost = ['legion', 'artifact', 'tactic', 'divinity'].includes(card.cardType)
  const hasTroops = ['legion', 'token'].includes(card.cardType)
  const hasHp = ['master', 'divinity'].includes(card.cardType)
  return {
    ...card,
    cost: hasCost ? card.cost : undefined,
    troops: hasTroops ? card.troops : undefined,
    hp: hasHp ? card.hp : undefined,
  }
}

export function normalizeCardPresentation(card: DeckCard): DeckCard {
  const normalizedFaction = normalizeFactionKey(card.faction)
  const faction = isOfficialFaction(normalizedFaction) ? normalizedFaction : ''
  const traits = (card.traits ?? []).map(value => value.trim()).filter(Boolean)
    .filter(value => !(isOfficialFaction(value) && normalizeFactionKey(value) === faction))
  const extendedCard = card as DeckCard & { galleryStandalone?: boolean }
  const requiredTraits = [
    factionLabel(faction),
    extendedCard.galleryStandalone || card.collaboration?.trim() ? '联动' : '',
  ].filter(Boolean)
  return normalizeCardDimensions({
    ...card,
    faction,
    traits: [...new Set([...requiredTraits, ...traits])],
  })
}

function normalizeLookupRarity(value: string | null | undefined) {
  const rarity = value?.trim().toUpperCase()
  return rarity && ['C', 'U', 'UC', 'R', 'SR', 'L', 'SEC', 'P'].includes(rarity) ? rarity : undefined
}

function lookupDeckCard(card: LookupCard): DeckCard {
  const authoritative = seasonTwoIdentityById.get(card.cardNo)
  const cardType = isDerivedDeckSpecialCard({ id: card.cardNo, cardType: authoritative?.cardType ?? '' })
    ? 'token'
    : authoritative?.cardType ?? normalizeLookupCardType(card.type, card.name)
  return normalizeCardPresentation(normalizeMoraleCatalogCard({
    id: card.cardNo,
    number: card.cardNo,
    nameZh: card.name,
    cardType,
    isCounterTactic: authoritative?.isCounterTactic === true,
    product: card.cardNo.split('-')[0] || 'UNKNOWN',
    faction: lookupFactionMap[card.faction] ?? card.faction,
    imageUrl: card.image ? `https://twelve-legions-card-lookup.pages.dev${card.image}` : undefined,
    cost: card.cost ?? undefined,
    troops: card.attack ?? undefined,
    hp: card.health ?? undefined,
    disasterLevel: card.disasterLevel ?? undefined,
    trialValue: card.trialValue ?? undefined,
    deckLimit: authoritative?.deckLimit ?? card.deckLimit ?? undefined,
    rarity: normalizeLookupRarity(card.rarity),
    traits: card.tags ?? [],
    profession: card.subType || undefined,
    effect: card.effectText ?? undefined,
  }))
}

let catalogPromise: Promise<DeckCard[]> | null = null
let lookupCatalogRequest: Promise<LookupCard[]> | null = null
let officialPresetDecksPromise: Promise<OfficialL12PresetDeck[]> | null = null

type PrivateDeckSummaryCacheEntry = {
  value?: PrivateDeckSummaryPage
  expiresAt: number
  staleUntil: number
  request?: Promise<PrivateDeckSummaryPage>
}

// The directory is an authenticated read, so it cannot use the shared public
// cache. Keep a short account-scoped memory cache instead: navigation and
// component remounts can render the last known directory immediately while a
// single background request refreshes it. This prevents a slow backend read
// from turning into a user-driven refresh/request storm.
const privateDeckSummaryCache = new Map<string, PrivateDeckSummaryCacheEntry>()
const PRIVATE_DECK_SUMMARY_TTL_MS = 15_000
const PRIVATE_DECK_SUMMARY_STALE_MS = 5 * 60_000

function privateDeckSummaryCacheKey(accountId: string, query: PrivateDeckSummaryQuery, epoch = 0) {
  // A session/account transition must not reuse a page captured by the
  // previous identity generation. The account id alone is insufficient for
  // A-B-A transitions with a refreshed token, so keep the monotonic epoch in
  // the in-memory key while retaining the account-scoped invalidation prefix.
  return `${accountId}:${epoch}:${privateDeckSummaryRequestPath(query)}`
}

export function invalidatePrivateDeckSummaryCache(accountId = platformState.account?.id) {
  if (!accountId) return
  const prefix = `${accountId}:`
  for (const key of privateDeckSummaryCache.keys()) if (key.startsWith(prefix)) privateDeckSummaryCache.delete(key)
}

function legacyStorageKey(accountId = platformState.account?.id) {
  return accountId ? `${STORAGE_KEY}:${accountId}` : STORAGE_KEY
}
function newStorageKey(accountId = platformState.account?.id) {
  return accountId ? `${STORAGE_KEY_V2}:${accountId}` : STORAGE_KEY_V2
}
function accountStorageKey(accountId = platformState.account?.id) {
  return deckCacheOwner(accountId)
}
function checkedSnapshot(storageKey: string, accountId = platformState.account?.id) {
  const owner = deckCacheOwner(accountId)
  const state = deckCacheDatabase.snapshot(deckDatabaseScope(deploymentBasePath, owner))
  if (!state) return { status: 'unavailable' as const, raw: null, owner, decks: null,
    error: new DeckCacheStorageError('本机事务牌库尚未就绪；未改动旧数据，请稍后重试', 'unavailable') }
  return readDeckCache({ getItem: () => state.cacheRaw }, storageKey, owner)
}


function selectedDeckStorageKey(accountId = platformState.account?.id) {
  return accountId ? `${SELECTED_DECK_KEY}:${accountId}` : SELECTED_DECK_KEY
}

function scopedSelectedDeckStorageKey(scope: L12DeckSelectionScope, accountId = platformState.account?.id) {
  return `${selectedDeckStorageKey(accountId)}:${scope}`
}

export function loadSelectedDeckName(scope: L12DeckSelectionScope,
    decks: Readonly<Record<string, SavedL12Deck>>) {
  const snapshot = checkedSnapshot(accountStorageKey())
  if (snapshot.status === 'unavailable') return ''
  const keys = [scopedSelectedDeckStorageKey(scope), selectedDeckStorageKey()]
  for (const key of keys) {
    const raw = deckCacheDatabase.snapshot(deckDatabaseScope(deploymentBasePath, deckCacheOwner(platformState.account?.id)))?.selections[key]
    if (!raw) continue
    const value = interpretDeckSelection(snapshot, key, raw)
    if (value.startsWith('unresolved:')) return ''
    const selected = Object.values(decks).find(deck => deck.id && deck.id === value)
    if (selected) return selected.name
    return Object.hasOwn(decks, value) && !decks[value].id ? value : ''
  }
  return Object.keys(decks)[0] ?? ''
}

export async function saveSelectedDeckName(scope: L12DeckSelectionScope, name: string) {
  const context = captureDeckStorageContext()
  await ensureDeckDatabase(context)
  await withGuestDeckMutation(context, () => {
    const decks = currentDeckSnapshot(context).decks
    const deck = Object.hasOwn(decks, name) ? decks[name] : undefined
    if (!deck) throw new Error('当前模式牌库尚未同步，系统会自动重试加载')
    stateForContext(context).selections[scopedSelectedDeckStorageKey(scope, context.accountId)] = deck.id || name
  })
}
export function hasSavedDeckSelection(scope: L12DeckSelectionScope) {
  const selections = deckCacheDatabase.snapshot(deckDatabaseScope(deploymentBasePath, deckCacheOwner(platformState.account?.id)))?.selections
  return Boolean(selections?.[scopedSelectedDeckStorageKey(scope)] || selections?.[selectedDeckStorageKey()])
}

function deckCacheOwner(accountId?: string) {
  return accountId ? `account:${accountId}` : 'guest'
}
const OPTIONAL_DECK_KEYS = ['id', 'revision', 'publicationId', 'publicationVersion', 'benchIds',
  'representativeCardIds', 'alternateArtSelections', 'alternateArtCopies'] as const
function normalizeSavedDeck(source: SavedL12Deck): SavedL12Deck {
  // Server deck views spell "not persisted" as null while the cache format only knows
  // absent or present, so every nullable section is dropped here — the single funnel for
  // remote, list and copy payloads. Storage validation still retains original metadata,
  // IDs and every copy's position.
  const cleaned: Record<string, unknown> = { ...source }
  for (const key of OPTIONAL_DECK_KEYS) if (cleaned[key] === null) delete cleaned[key]
  const deck = cleaned as unknown as SavedL12Deck
  return decodeDeckCache(encodeDeckCache(deck))
}
function readSavedDecks(storageKey: string): Record<string, SavedL12Deck> {
  const accountId = storageKey.replace(/^account:/, '')
  return requireDeckCache(checkedSnapshot(storageKey, accountId === 'guest' ? undefined : accountId)).decks
}

function sameDeckName(first: string, second: string) {
  return first.toLocaleLowerCase('zh-CN') === second.toLocaleLowerCase('zh-CN')
}

function upsertCachedDeck(decks: Record<string, SavedL12Deck>, deck: SavedL12Deck) {
  Object.keys(decks).filter(name => sameDeckName(name, deck.name)
    || Boolean(deck.id && decks[name]?.id === deck.id)).forEach(name => delete decks[name])
  Object.defineProperty(decks, deck.name, { value: deck, enumerable: true, writable: true, configurable: true })
}

function deckIdentityContent(deck: SavedL12Deck) {
  return JSON.stringify([deck.masterId, deck.cardIds, deck.moraleIds, deck.specialIds, deck.benchIds ?? []])
}

function migrateDeckSelectionReferences(context: ReturnType<typeof captureDeckStorageContext>,
  previous: ReadableDeckCache, authoritative: Readonly<Record<string, SavedL12Deck>>): DeckSelectionAliases {
  const currentById = new Map(Object.values(authoritative).filter(deck => deck.id).map(deck => [deck.id!, deck]))
  const aliases: DeckSelectionAliases = {}
  const keys = [context.selectedKey, ...L12_DECK_SELECTION_SCOPES.map(scope =>
    scopedSelectedDeckStorageKey(scope, context.accountId))]
  for (const key of keys) {
    const raw = stateForContext(context).selections[key]
    if (!raw) continue
    const effective = interpretDeckSelection(previous, key, raw)
    if (effective.startsWith('unresolved:')) { aliases[key] = { raw, resolved: effective }; continue }
    const cached = Object.values(previous.decks).find(deck => deck.id === effective) ?? (Object.hasOwn(previous.decks, raw) ? previous.decks[raw] : undefined)
    const legacy = !cached?.id && cached && authoritative[raw]
      && deckIdentityContent(cached) === deckIdentityContent(authoritative[raw]) ? authoritative[raw] : null
    const matched = currentById.get(effective) || (cached?.id && currentById.get(cached.id)) || legacy
    const resolved = matched?.id || `unresolved:${raw}`
    if (resolved !== raw) aliases[key] = { raw, resolved }
  }
  return aliases
}

let deckAccountEpoch = 0
watch(() => [platformState.account?.id, platformState.token], (current, previous) => {
  if (!previous || current[0] !== previous[0] || current[1] !== previous[1]) deckAccountEpoch++
}, { flush: 'sync' })

export function captureDeckAccountGuard() {
  const context = captureDeckStorageContext()
  return () => isCurrentDeckStorageContext(context)
}

function captureDeckStorageContext() {
  const accountId = platformState.account?.id
  return {
    accountId,
    epoch: deckAccountEpoch,
    token: platformState.token,
    storageKey: accountStorageKey(accountId),
    scope: deckDatabaseScope(deploymentBasePath, deckCacheOwner(accountId)),
    selectedKey: selectedDeckStorageKey(accountId),
  }
}

function assertCompleteDeckAccount(context: ReturnType<typeof captureDeckStorageContext>) {
  if (!!context.accountId === !!context.token) return
  throw new Error('账号登录状态正在变更，请稍后重试')
}

const transactionStates = new WeakMap<ReturnType<typeof captureDeckStorageContext>, DeckDatabaseState>()
function stateForContext(context: ReturnType<typeof captureDeckStorageContext>) {
  const state = transactionStates.get(context) ?? deckCacheDatabase.snapshot(context.scope)
  if (!state) throw new DeckCacheStorageError('本机事务牌库尚未就绪', 'unavailable')
  return state
}
async function ensureDeckDatabase(context: ReturnType<typeof captureDeckStorageContext>) {
  const state = await deckCacheDatabase.read(context.scope)
  if (!isCurrentDeckStorageContext(context)) throw new Error('账号已切换，请重新打开牌库')
  return state
}
async function withGuestDeckMutation<T>(context: ReturnType<typeof captureDeckStorageContext>, mutate: () => T): Promise<T> {
  const result = await deckCacheDatabase.update(context.scope, null, state => {
    transactionStates.set(context, state)
    try { return mutate() } finally { transactionStates.delete(context) }
  }, () => { if (!isCurrentDeckStorageContext(context)) throw new Error('账号已切换，请重新打开牌库') })
  if (!isCurrentDeckStorageContext(context)) throw new Error('账号已切换，已忽略旧操作的本机结果')
  announceDeckCacheChange(context)
  return result.result
}

function markDeckCacheActivity(context: ReturnType<typeof captureDeckStorageContext>) {
  const stamp = globalThis.crypto?.randomUUID?.() ?? `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`
  const state = transactionStates.get(context)
  if (!state) throw new Error('活动标记必须在牌库事务内写入')
  state.activity = stamp
  return stamp
}

function deckCacheActivity(context: ReturnType<typeof captureDeckStorageContext>) {
  return stateForContext(context).activity
}
async function beginDeckActivity(context: ReturnType<typeof captureDeckStorageContext>) {
  return withGuestDeckMutation(context, () => markDeckCacheActivity(context))
}

function isCurrentDeckStorageContext(context: ReturnType<typeof captureDeckStorageContext>) {
  return deckAccountEpoch === context.epoch && platformState.account?.id === context.accountId && platformState.token === context.token
}

function visibleDecksAfterAsyncWork(context: ReturnType<typeof captureDeckStorageContext>) {
  return isCurrentDeckStorageContext(context) ? readSavedDecks(context.storageKey) : loadSavedDecks()
}

const deckErrorContexts = new WeakMap<object, ReturnType<typeof captureDeckStorageContext>>()
export function deckErrorBelongsToCurrentAccount(error: unknown) {
  const context = error && typeof error === 'object' ? deckErrorContexts.get(error) : undefined
  return !context || isCurrentDeckStorageContext(context)
}
function operationError(error: unknown, context: ReturnType<typeof captureDeckStorageContext>, confirmed = false): Error {
  const original = error instanceof Error ? error : new Error(String(error))
  const result = confirmed ? new Error(`服务器已确认本次操作；${original.message}。本机缓存未更新，请刷新后同步`) : original
  Object.assign(result, { serverConfirmed: confirmed })
  deckErrorContexts.set(result, context)
  return result
}
function requireCurrentOperation(context: ReturnType<typeof captureDeckStorageContext>, activity: string) {
  if (!isCurrentDeckStorageContext(context)) throw new Error('账号已切换，已忽略旧操作的本机结果')
  if (deckCacheActivity(context) !== activity) throw new Error('牌库已被更新，已忽略迟到的本机结果')
}
function currentDeckSnapshot(context: ReturnType<typeof captureDeckStorageContext>) {
  return requireDeckCache(readDeckCache({ getItem: () => stateForContext(context).cacheRaw }, context.storageKey, deckCacheOwner(context.accountId)))
}
function commitSavedDecks(context: ReturnType<typeof captureDeckStorageContext>, previous: ReadableDeckCache,
  decks: Record<string, SavedL12Deck>, activity: string) {
  const aliases = migrateDeckSelectionReferences(context, previous, decks)
  const state = transactionStates.get(context)
  if (!state) throw new Error('牌库提交必须在同一事务内完成')
  return commitDeckCache({ getItem: () => state.cacheRaw, setItem: (_key, raw) => { state.cacheRaw = raw } }, context.storageKey, previous, decks, activity, aliases,
    () => requireCurrentOperation(context, activity)).decks
}

function privateDeckObject(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value)
    && Object.getPrototypeOf(value) === Object.prototype
}
function privateDeckExactFields(value: Record<string, unknown>, fields: readonly string[]) {
  const keys = Reflect.ownKeys(value)
  return keys.length === fields.length && fields.every(field => Object.hasOwn(value, field))
}
function privateDeckInteger(value: unknown, minimum = 0): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value >= minimum
}
function privateDeckText(value: unknown, allowEmpty = false): value is string {
  return typeof value === 'string' && (allowEmpty || Boolean(value.trim()))
}
function privateDeckContractError(message: string): never {
  throw new Error(`牌库目录响应无效：${message}`)
}
function normalizePrivateDeckSummaryQuery(query: PrivateDeckSummaryQuery = {}) {
  const page = query.page ?? 1, pageSize = query.pageSize ?? 30, sort = query.sort ?? 'latest'
  if (!privateDeckInteger(page, 1) || !privateDeckInteger(pageSize, 1) || pageSize > 100)
    throw new Error('牌库目录页码或每页数量无效')
  if (sort !== 'latest' && sort !== 'name') throw new Error('牌库目录排序无效')
  if (query.legal !== undefined && typeof query.legal !== 'boolean') throw new Error('牌库目录合法性筛选无效')
  if (query.keyword !== undefined && typeof query.keyword !== 'string') throw new Error('牌库目录搜索词无效')
  if (query.masterId !== undefined && typeof query.masterId !== 'string') throw new Error('牌库目录主宰筛选无效')
  if (query.exactName !== undefined && (!privateDeckText(query.exactName) || query.exactName.trim().length > 24))
    throw new Error('牌库名称筛选无效')
  if (query.publicationId !== undefined && (!privateDeckText(query.publicationId) || query.publicationId.trim().length > 128))
    throw new Error('牌库来源筛选无效')
  return { page, pageSize, sort, keyword: query.keyword?.trim() || undefined,
    masterId: query.masterId?.trim() || undefined, legal: query.legal,
    exactName: query.exactName?.trim(), publicationId: query.publicationId?.trim() }
}

export function privateDeckSummaryRequestPath(query: PrivateDeckSummaryQuery = {}) {
  const normalized = normalizePrivateDeckSummaryQuery(query)
  const values = new URLSearchParams({ page: String(normalized.page), pageSize: String(normalized.pageSize), sort: normalized.sort })
  if (normalized.keyword) values.set('keyword', normalized.keyword)
  if (normalized.masterId) values.set('masterId', normalized.masterId)
  if (normalized.legal !== undefined) values.set('legal', String(normalized.legal))
  if (normalized.exactName !== undefined) values.set('exactName', normalized.exactName)
  if (normalized.publicationId !== undefined) values.set('publicationId', normalized.publicationId)
  return `/api/decks/summaries?${values}`
}

export function validatePrivateDeckSummaryPage(value: unknown, query: PrivateDeckSummaryQuery = {}): PrivateDeckSummaryPage {
  const normalized = normalizePrivateDeckSummaryQuery(query)
  const pageFields = ['items', 'total', 'page', 'pageSize', 'generation', 'permissionVersion', 'catalogVersion', 'policyVersion', 'facets'] as const
  if (!privateDeckObject(value) || !privateDeckExactFields(value, pageFields)) privateDeckContractError('分页字段不完整')
  if (!Array.isArray(value.items) || !privateDeckInteger(value.total) || value.page !== normalized.page
    || value.pageSize !== normalized.pageSize || !privateDeckInteger(value.generation)
    || !privateDeckInteger(value.permissionVersion) || !privateDeckInteger(value.policyVersion)
    || typeof value.catalogVersion !== 'string' || !/^[0-9A-F]{64}$/.test(value.catalogVersion))
    privateDeckContractError('分页身份或版本字段无效')
  if (value.items.length > normalized.pageSize || value.items.length > value.total) privateDeckContractError('分页数量无效')
  const itemFields = ['id', 'revision', 'name', 'masterId', 'updatedAt', 'publicationId', 'publicationVersion', 'counts', 'legal', 'legalityReason'] as const
  const countFields = ['main', 'uncountedMain', 'morale', 'special', 'bench'] as const
  const identities = new Set<string>()
  const items = value.items.map((entry, index) => {
    if (!privateDeckObject(entry)) privateDeckContractError(`第${index + 1}项字段无效`)
    const entryFields = Object.hasOwn(entry, 'coverCardIds') ? [...itemFields, 'coverCardIds'] : itemFields
    if (!privateDeckExactFields(entry, entryFields)) privateDeckContractError(`第${index + 1}项字段无效`)
    if (!privateDeckText(entry.id) || identities.has(entry.id as string) || !privateDeckInteger(entry.revision, 1)
      || !privateDeckText(entry.name) || !privateDeckText(entry.masterId) || !privateDeckText(entry.updatedAt)
      || !Number.isFinite(Date.parse(entry.updatedAt as string)) || typeof entry.legal !== 'boolean')
      privateDeckContractError(`第${index + 1}项身份或正文元数据无效`)
    identities.add(entry.id as string)
    if (normalized.exactName !== undefined && String(entry.name).trim().toUpperCase() !== normalized.exactName.toUpperCase())
      privateDeckContractError(`第${index + 1}项名称筛选不一致`)
    if (normalized.publicationId !== undefined && entry.publicationId !== normalized.publicationId)
      privateDeckContractError(`第${index + 1}项公开来源筛选不一致`)
    const hasPublication = entry.publicationId !== null
    if (hasPublication !== (entry.publicationVersion !== null)
      || hasPublication && (!privateDeckText(entry.publicationId) || !privateDeckInteger(entry.publicationVersion, 1)))
      privateDeckContractError(`第${index + 1}项公开来源无效`)
    const counts = entry.counts
    if (!privateDeckObject(counts) || !privateDeckExactFields(counts, countFields)
      || countFields.some(field => !privateDeckInteger(counts[field]))) privateDeckContractError(`第${index + 1}项计数无效`)
    if (!validateOptionalDeckCoverCardIds(entry))
      privateDeckContractError(`第${index + 1}项封面卡牌无效`)
    if (entry.legal ? entry.legalityReason !== null
      : !privateDeckText(entry.legalityReason)) privateDeckContractError(`第${index + 1}项合法性原因无效`)
    if (normalized.masterId && (entry.masterId as string).toLocaleLowerCase() !== normalized.masterId.toLocaleLowerCase())
      privateDeckContractError(`第${index + 1}项不符合主宰筛选`)
    if (normalized.legal !== undefined && entry.legal !== normalized.legal) privateDeckContractError(`第${index + 1}项不符合合法性筛选`)
    return entry as unknown as PrivateDeckSummary
  })
  if (!privateDeckObject(value.facets) || !privateDeckExactFields(value.facets, ['masters', 'legal', 'illegal'])
    || !Array.isArray(value.facets.masters) || !privateDeckInteger(value.facets.legal) || !privateDeckInteger(value.facets.illegal))
    privateDeckContractError('聚合字段无效')
  const masters = new Set<string>()
  for (const facet of value.facets.masters) {
    if (!privateDeckObject(facet) || !privateDeckExactFields(facet, ['masterId', 'count'])
      || !privateDeckText(facet.masterId) || !privateDeckInteger(facet.count, 1)
      || masters.has((facet.masterId as string).toLocaleLowerCase())) privateDeckContractError('主宰聚合无效')
    masters.add((facet.masterId as string).toLocaleLowerCase())
  }
  if (value.facets.legal + value.facets.illegal !== value.total
    || value.facets.masters.reduce((total, facet) => total + Number((facet as Record<string, unknown>).count), 0) !== value.total)
    privateDeckContractError('聚合总数无效')
  return { ...(value as unknown as PrivateDeckSummaryPage), items }
}

export async function loadPrivateDeckSummaryPage(query: PrivateDeckSummaryQuery = {}): Promise<PrivateDeckSummaryPage> {
  const context = captureDeckStorageContext()
  try {
    assertCompleteDeckAccount(context)
    if (!context.accountId || !context.token) throw new Error('请先登录账号再读取牌库目录')
    // Exact-name/publication lookups are read-after-write probes and must stay
    // fresh. Only the normal directory pages use the short-lived cache.
    const cacheable = !query.exactName && !query.publicationId
    if (!cacheable) {
      // 保持 no-store：exactName/publicationId 查询是写后回读探针，必须拿到服务端最新目录。
      const response = await platformRequest<unknown>(privateDeckSummaryRequestPath(query), {
        cache: 'no-store', headers: getRepresentativeDeckRequestHeaders(),
      })
      if (!isCurrentDeckStorageContext(context)) throw new Error('账号已切换，已忽略旧牌库目录')
      return validatePrivateDeckSummaryPage(response, query)
    }

    const key = privateDeckSummaryCacheKey(context.accountId, query, context.epoch)
    const now = Date.now()
    const entry = privateDeckSummaryCache.get(key) ?? { expiresAt: 0, staleUntil: 0 }
    if (entry.value && entry.expiresAt > now) {
      // Fresh data is authoritative for the short TTL. Do not refresh on
      // every remount during that window; the stale branch below performs
      // one background revalidation after the TTL expires.
      return entry.value
    }
    if (entry.request) return await entry.request
    if (entry.value && entry.staleUntil > now) {
      void refreshPrivateDeckSummary(entry, key, context, query).catch(() => undefined)
      privateDeckSummaryCache.set(key, entry)
      return entry.value
    }
    return await refreshPrivateDeckSummary(entry, key, context, query)
  } catch (error) { throw operationError(error, context) }
}

async function refreshPrivateDeckSummary(
  entry: PrivateDeckSummaryCacheEntry,
  key: string,
  context: ReturnType<typeof captureDeckStorageContext>,
  query: PrivateDeckSummaryQuery,
) {
  // 保持 no-store：带账号身份的私人牌库目录，服务端只允许匿名投影走浏览器缓存，本人视图不得命中本地副本。
  const request = platformRequest<unknown>(privateDeckSummaryRequestPath(query), {
    cache: 'no-store', headers: getRepresentativeDeckRequestHeaders(),
  }).then(response => {
    if (!isCurrentDeckStorageContext(context)) throw new Error('账号已切换，已忽略旧牌库目录')
    const value = validatePrivateDeckSummaryPage(response, query)
    entry.value = value
    entry.expiresAt = Date.now() + PRIVATE_DECK_SUMMARY_TTL_MS
    entry.staleUntil = Date.now() + PRIVATE_DECK_SUMMARY_STALE_MS
    return value
  }).finally(() => {
    if (entry.request === request) entry.request = undefined
  })
  entry.request = request
  privateDeckSummaryCache.set(key, entry)
  return request
}

async function readPrivateDeckCollision(collision: SavedL12Deck, name: string, current: () => boolean) {
  if (!privateDeckText(collision.id) || !privateDeckInteger(collision.revision, 1))
    throw new Error('本机已有另一副同名牌库，无法确认旧缓存身份；未覆盖任何缓存')
  // At most two extra reads, with one shared monotonic budget. Never hold the cache lock over HTTP.
  const deadline = performance.now() + 5_000
  let revision = collision.revision
  for (let attempt = 0; attempt < 2; attempt++) {
    if (!current()) throw new Error('账号或页面已切换，已忽略旧牌库正文')
    const remaining = Math.floor(deadline - performance.now())
    if (remaining < 1) throw new Error('同名牌库核对超时，未覆盖任何缓存')
    let response: unknown
    // 保持 no-store：带 expectedRevision 的重名核对读是写入前的修订证据，不能来自缓存。
    try {
      response = await platformRequest<unknown>(
        `/api/decks/by-id/${encodeURIComponent(collision.id)}?expectedRevision=${revision}`,
        { cache: 'no-store', headers: getRepresentativeDeckRequestHeaders(), signal: new AbortController().signal,
          reliability: { maxAttempts: 1, timeoutMs: remaining } })
    } catch (error) {
      if (!current()) throw new Error('账号或页面已切换，已忽略旧牌库正文')
      if (error && typeof error === 'object' && 'status' in error) {
        if (error.status === 404) return null
        if (attempt === 0 && error.status === 409 && 'code' in error && error.code === 'deck_revision_conflict'
          && 'currentRevision' in error && privateDeckInteger(error.currentRevision, 1)
          && error.currentRevision > revision) {
          revision = error.currentRevision
          continue
        }
      }
      throw error
    }
    if (!current()) throw new Error('账号或页面已切换，已忽略旧牌库正文')
    const confirmed = normalizeSavedDeck(response as SavedL12Deck)
    if (confirmed.id !== collision.id || confirmed.revision !== revision)
      throw new Error('同名牌库核对的身份或修订结果不一致，未覆盖任何缓存')
    if (sameDeckName(confirmed.name, name)) throw new Error('本机已有另一副同名牌库，未覆盖任何缓存')
    if (attempt === 0) throw new Error('同名牌库改名未能证明新修订，未覆盖任何缓存')
    return confirmed
  }
  throw new Error('同名牌库已再次变化，未覆盖任何缓存；本地编辑已保留，可继续编辑后提交')
}

export interface PrivateVersionSummary { revision: number; name: string; updatedAt: string }
export async function readDeckHistory(id: string, before?: number) {
  const path = '/api/decks/by-id/' + encodeURIComponent(id) + '/history'
  return platformRequest<PrivateVersionSummary[]>(path + (before ? '?before=' + before : ''), { cache: 'no-store' })
}
export async function readDeckVersion(id: string, revision: number) {
  const path = '/api/decks/by-id/' + encodeURIComponent(id) + '/history/' + revision
  const deck = normalizeSavedDeck(await platformRequest<SavedL12Deck>(path,
    { cache: 'no-store', headers: getRepresentativeDeckRequestHeaders() }))
  if (deck.id !== id || deck.revision !== revision) throw new Error('历史版本与选择的牌库不符')
  return deck
}

export async function loadPrivateDeckBody(target: Pick<PrivateDeckSummary, 'id' | 'revision'>,
    current: () => boolean = () => true, cacheAfter?: Promise<unknown>): Promise<SavedL12Deck> {
  const context = captureDeckStorageContext()
  try {
    assertCompleteDeckAccount(context)
    await ensureDeckDatabase(context)
    if (!context.accountId || !context.token) throw new Error('请先登录账号再读取牌库正文')
    if (!privateDeckText(target.id) || !privateDeckInteger(target.revision, 1)) throw new Error('牌库身份或修订无效')
    if (!current()) throw new Error('页面已切换，已取消牌库正文读取')
    // 保持 no-store：带 expectedRevision 的正文读必须与服务端当前修订严格一致，命中旧缓存会导致覆盖错误。
    const response = await platformRequest<unknown>(
      `/api/decks/by-id/${encodeURIComponent(target.id)}?expectedRevision=${target.revision}`, { cache: 'no-store', headers: getRepresentativeDeckRequestHeaders() })
    // Overlap only the GET. Take the cache snapshot and check name collisions
    // after the preceding selection commits, outside any storage transaction.
    if (cacheAfter) await cacheAfter
    if (!isCurrentDeckStorageContext(context) || !current()) throw new Error('账号或页面已切换，已忽略旧牌库正文')
    const saved = normalizeSavedDeck(response as SavedL12Deck)
    if (saved.id !== target.id || saved.revision !== target.revision)
      throw new Error('服务器牌库身份或修订结果不一致')
    const initial = currentDeckSnapshot(context)
    const collisions = Object.values(initial.decks).filter(deck => deck.id !== saved.id && sameDeckName(deck.name, saved.name))
    if (collisions.length > 1) throw new Error('本机存在多副同名牌库，请先检查缓存；未覆盖任何缓存')
    const collision = collisions[0]
    if (collision && Object.values(initial.decks).filter(deck => deck.id === collision.id).length !== 1)
      throw new Error('旧牌库身份存在重复缓存，未覆盖任何缓存')
    const corrected = collision ? await readPrivateDeckCollision(collision, saved.name,
      () => isCurrentDeckStorageContext(context) && current()) : undefined
    return await withGuestDeckMutation(context, () => {
      if (!isCurrentDeckStorageContext(context) || !current()) throw new Error('账号或页面已切换，已忽略旧牌库正文')
      // Only reuse this request's private decoded snapshot. A concurrent edit
      // must be read from the active transaction before checking revisions.
      const previous = initial.owner === context.scope.owner
        && stateForContext(context).cacheRaw === initial.raw ? initial : currentDeckSnapshot(context)
      if (collision && previous.raw !== initial.raw) throw new Error('核对期间牌库缓存已更新，未覆盖任何缓存；本地编辑已保留，可继续编辑后提交')
      if (Object.values(previous.decks).some(deck => deck.id === saved.id && deck.revision && deck.revision > saved.revision!))
        throw new Error('本机已有更新修订，请刷新目录后重试')
      const decks = { ...previous.decks }
      if (collision) {
        Object.keys(decks).filter(key => decks[key].id === collision.id).forEach(key => delete decks[key])
        if (corrected) {
          if (Object.values(decks).some(deck => deck.id !== corrected.id && deck.id !== saved.id && sameDeckName(deck.name, corrected.name)))
            throw new Error('核对后的名称仍与其他缓存冲突，未覆盖任何缓存')
          upsertCachedDeck(decks, corrected)
        }
      }
      if (Object.values(decks).some(deck => deck.id !== saved.id && sameDeckName(deck.name, saved.name)))
        throw new Error('本机已有另一副同名牌库，未覆盖任何缓存')
      upsertCachedDeck(decks, saved)
      const activity = markDeckCacheActivity(context)
      const committed = commitSavedDecks(context, previous, decks, activity)
      const result = Object.values(committed).find(deck => deck.id === saved.id)
      if (!result || result.revision !== saved.revision) throw new Error('牌库正文缓存提交结果不一致')
      return result
    })
  } catch (error) { throw operationError(error, context) }
}

export async function uniqueDeckCopyName(base: string, current: () => boolean = () => true): Promise<string> {
  const context = captureDeckStorageContext()
  try {
    assertCompleteDeckAccount(context)
    await ensureDeckDatabase(context)
    const stem = base.trim().slice(0, 24)
    if (!stem) throw new Error('请填写牌库名称')
    const valid = () => isCurrentDeckStorageContext(context) && current()
    if (!valid()) throw new Error('页面已切换，已取消复制')
    if (!context.accountId) {
      const cached = Object.values(currentDeckSnapshot(context).decks)
      for (let number = 1; ; number++) {
        const ending = number === 1 ? '' : ` ${number}`
        const name = `${stem.slice(0, 24 - ending.length)}${ending}`
        if (!cached.some(deck => sameDeckName(deck.name, name))) return name
      }
    }
    for (let number = 1; number <= 32; number++) {
      if (!valid()) throw new Error('页面已切换，已取消复制')
      const ending = number === 1 ? '' : ` ${number}`
      const name = `${stem.slice(0, 24 - ending.length)}${ending}`
      const result = await loadPrivateDeckSummaryPage({ exactName: name, page: 1, pageSize: 1 })
      if (!valid()) throw new Error('账号或页面已切换，已取消复制')
      if (result.total > 1) throw new Error('存在多副同名牌库，请先检查我的牌库')
      if (result.total === 0) return name
    }
    throw new Error('同名牌库较多，请先调整牌库名称')
  } catch (error) { throw operationError(error, context) }
}

export async function loadPrivatePublicationSource(publicationId: string,
    current: () => boolean = () => true): Promise<SavedL12Deck | null> {
  const context = captureDeckStorageContext()
  try {
    assertCompleteDeckAccount(context)
    if (!context.accountId || !context.token) throw new Error('请先登录账号')
    const valid = () => isCurrentDeckStorageContext(context) && current()
    if (!valid()) throw new Error('页面已切换，已取消读取')
    const result = await loadPrivateDeckSummaryPage({ publicationId, page: 1, pageSize: 2 })
    if (!valid()) throw new Error('账号或页面已切换，已忽略旧结果')
    if (result.total > 1) throw new Error('多副牌库关联此公开版本，请从我的牌库选择要编辑的牌库')
    if (result.total === 0) return null
    const target = result.items[0]
    if (!target) throw new Error('牌库来源暂不可读取，系统会自动重试加载')
    return await loadPrivateDeckBody(target, valid)
  } catch (error) { throw operationError(error, context) }
}

// Retry just the affected public file, including a stalled response body. Private
// deck reads and writes retain their separate identity and revision checks.
async function fetchCatalogRows<T>(read: (signal: AbortSignal) => Promise<Response>, failure: string): Promise<T[]> {
  for (let attempt = 0; ; attempt++) {
    const controller = new AbortController()
    const deadline = setTimeout(() => controller.abort(), 8_000)
    try {
      const response = await read(controller.signal)
      if (response.ok) {
        const rows: unknown = await response.json()
        if (!Array.isArray(rows)) throw new Error(failure)
        return rows
      }
      if (response.status !== 408 && !(response.status >= 500 && response.status < 600)) throw new Error(failure)
    } catch (error) {
      if (!controller.signal.aborted && !(error instanceof TypeError) && !(error instanceof SyntaxError)) throw error
    } finally {
      clearTimeout(deadline)
    }
    if (attempt >= 2) throw new Error(failure)
    await new Promise(resolve => setTimeout(resolve, attempt === 0 ? 300 : 900))
  }
}

function loadLookupCatalog(): Promise<LookupCard[]> {
  if (lookupCatalogRequest) return lookupCatalogRequest
  // The lookup is deploy-owned public data. Let the browser reuse its bounded
  // HTTP cache; the server publishes this file with ETag/max-age and a new
  // release changes the response body. We still clear the in-flight promise so
  // a failed read can recover and a later archive visit can revalidate.
  const request = fetchCatalogRows<LookupCard>(
    signal => fetch(deploymentPath('/data/l12/cards.lookup.json'), { cache: 'default', signal }), '卡牌版本数据加载失败')
    .finally(() => {
      if (lookupCatalogRequest === request) lookupCatalogRequest = null
    })
  lookupCatalogRequest = request
  return request
}

export function loadDeckCatalog(): Promise<DeckCard[]> {
  if (catalogPromise) return catalogPromise
  const request = Promise.all([
    fetchCatalogRows<DeckCard>(
      signal => fetch(deploymentPath('/data/l12/cards.s1.json'), { cache: 'default', signal }), '卡牌数据加载失败'),
    loadLookupCatalog(),
    fetchCatalogRows<DeckCard>(
      signal => fetch(deploymentPath('/data/l12/cards.st.json'), { cache: 'default', signal }), '卡牌数据加载失败'),
  ]).then(([seasonOne, lookup, starterProducts]) => {
    const seasonTwo = lookup.filter(card => card.cardNo?.startsWith('S02-')).map(lookupDeckCard)
    return [...seasonOne, ...seasonTwo, ...starterProducts, ...thirdSeason as DeckCard[], ...ex02 as DeckCard[]]
      .map(normalizeMoraleCatalogCard)
      .map(normalizeCardPresentation)
      .map(withProductInclusions)
  })
  catalogPromise = request
  void request.catch(() => {
    if (catalogPromise === request) catalogPromise = null
  })
  return request
}

const legacyImportWarnings = new Map<string, string>()
let deckChangeChannel: BroadcastChannel | null = null
function announceDeckCacheChange(context: ReturnType<typeof captureDeckStorageContext>, broadcast = true) {
  if (typeof window === 'undefined') return
  if (isCurrentDeckStorageContext(context)) window.dispatchEvent(new CustomEvent('l12-deck-cache-changed'))
  if (broadcast) deckChangeChannel?.postMessage(context.scope)
}
/** Register observed versions without claiming they are current or belong to this deployment. */
async function registerLegacyDeckSources(context: ReturnType<typeof captureDeckStorageContext>) {
  const observations: LegacyDeckImport[] = []
  const sources: Array<{ storage: () => Pick<Storage, 'getItem'>; key: string; source: 'cache' | 'draft' }> = [
    ...[legacyStorageKey(context.accountId), newStorageKey(context.accountId)].map(key => ({ storage: () => localStorage, key, source: 'cache' as const })),
    ...[1, 2].map(version => ({ storage: () => context.accountId ? localStorage : globalThis.sessionStorage,
      key: `l12:deck-editor-draft:v${version}:${encodeURIComponent(context.accountId ? `account:${context.accountId}` : 'guest:session')}`, source: 'draft' as const })),
  ]
  for (const item of sources) {
    try {
      const raw = item.storage().getItem(item.key)
      if (raw === null) continue
      const fingerprint = await fingerprintLegacyDeckRaw(raw)
      const session = item.source === 'draft' && !context.accountId ? deckDraftSessionId() : undefined
      observations.push({ id: `${item.source}:${item.key}:${session ?? ''}:${fingerprint}`, source: item.source,
        sourceKey: item.key, raw, fingerprint, provenance: 'unknown', ...(session ? { session } : {}) })
    } catch { legacyImportWarnings.set(context.scope.owner, '部分旧本机资料无法读取；原数据未改动，可允许存储后重新检查') }
  }
  if (!isCurrentDeckStorageContext(context)) return
  const snapshot = deckCacheDatabase.snapshot(context.scope)
  if (observations.every(item => snapshot?.imports.some(previous => previous.id === item.id))) return
  await deckCacheDatabase.update(context.scope, null, state => {
    for (const item of observations) if (!state.imports.some(previous => previous.id === item.id)) state.imports.push(item)
  }, () => { if (!isCurrentDeckStorageContext(context)) throw new Error('账号已切换，未导入旧资料') })
}
export function legacyDeckImportWarning() { return legacyImportWarnings.get(deckCacheOwner(platformState.account?.id)) ?? '' }
export function loadLegacyDeckImports(): LegacyDeckImport[] {
  const imports = deckCacheDatabase.snapshot(deckDatabaseScope(deploymentBasePath, deckCacheOwner(platformState.account?.id)))?.imports ?? []
  let session: string | null = null
  try { session = deckDraftSessionId() } catch { /* Never expose another guest session when session storage is denied. */ }
  return imports.filter(item => !item.session || item.session === session)
}
export async function initializeDeckCache() {
  const context = captureDeckStorageContext()
  await ensureDeckDatabase(context)
  await registerLegacyDeckSources(context)
  return currentDeckSnapshot(context)
}

// 同步读只认内存快照，而快照要等该作用域第一次 IndexedDB 事务完成才存在：
// 登录后、账号切换后的首批渲染因此会把「还在打开」当成「不可用」报给用户。
// 这两个入口让界面能区分「正在打开」与「确实不可用」。
const deckCacheWarmups = new Map<string, Promise<boolean>>()
function deckCacheWarmKey() {
  const scope = deckDatabaseScope(deploymentBasePath, deckCacheOwner(platformState.account?.id))
  return `${scope.environment}|${scope.owner}`
}
export function deckCacheReady(): boolean {
  return deckCacheDatabase.ready(deckDatabaseScope(deploymentBasePath, deckCacheOwner(platformState.account?.id)))
}
export async function whenDeckCacheReady(): Promise<boolean> {
  const key = deckCacheWarmKey()
  if (deckCacheReady()) return true
  const pending = deckCacheWarmups.get(key)
  if (pending) return pending
  const warm = initializeDeckCache().then(() => deckCacheReady()).catch(() => false)
    .finally(() => { deckCacheWarmups.delete(key) })
  deckCacheWarmups.set(key, warm)
  return warm
}
export function legacyDeckCacheCandidates(item: LegacyDeckImport): SavedL12Deck[] {
  if (item.source !== 'cache') return []
  return Object.values(requireDeckCache(readDeckCache({ getItem: () => item.raw }, item.sourceKey, deckCacheOwner(platformState.account?.id))).decks)
}
if (typeof window !== 'undefined') {
  const refresh = () => {
    const context = captureDeckStorageContext()
    void initializeDeckCache().then(() => announceDeckCacheChange(context, false)).catch(() => {})
  }
  window.addEventListener('focus', refresh)
  window.addEventListener('storage', event => {
    if (event.key?.startsWith('l12-custom-decks-') || event.key?.startsWith('l12:deck-editor-draft:')) refresh()
  })
  try {
    deckChangeChannel = new BroadcastChannel('l12-deck-transactions')
    deckChangeChannel.onmessage = event => {
      const context = captureDeckStorageContext(), scope = event.data
      if (scope?.environment === context.scope.environment && scope?.owner === context.scope.owner) refresh()
    }
  } catch { /* Notifications are hints only; transactions still decide every mutation. */ }
}

/** IDB readiness, not old-tab visibility or Web Locks, gates new persistent editing. */
export async function enableRepresentativeCards(): Promise<boolean> {
  assertCompleteDeckAccount(captureDeckStorageContext())
  await initializeDeckCache()
  return Boolean(getDeckCoverRequestHeaders()['X-L12-Deck-Cover'])
}

export function loadSavedDecksState() {
  return checkedSnapshot(accountStorageKey())
}
export function loadSavedDecks(): Record<string, SavedL12Deck> {
  return requireDeckCache(loadSavedDecksState()).decks
}

export async function syncSavedDecksFromAccount(): Promise<Record<string, SavedL12Deck>> {
  const context = captureDeckStorageContext()
  try {
    await ensureDeckDatabase(context)
    const previous = currentDeckSnapshot(context)
    if (!context.accountId || !context.token) return previous.decks
    const activity = await beginDeckActivity(context)
    let remote: SavedL12Deck[]
    try { remote = await platformRequest<SavedL12Deck[]>('/api/decks', { headers: getRepresentativeDeckRequestHeaders() }) }
    catch { return visibleDecksAfterAsyncWork(context) }
    if (!isCurrentDeckStorageContext(context)) return visibleDecksAfterAsyncWork(context)
    await ensureDeckDatabase(context)
    if (deckCacheActivity(context) !== activity) return visibleDecksAfterAsyncWork(context)
    const authoritative = Object.fromEntries(remote.map(deck => [deck.name, normalizeSavedDeck(deck)]))
    return await withGuestDeckMutation(context, () => {
      if (!isCurrentDeckStorageContext(context) || deckCacheActivity(context) !== activity) return visibleDecksAfterAsyncWork(context)
      try { return commitSavedDecks(context, previous, authoritative, activity) }
      catch (error) {
        if (error instanceof DeckCacheStorageError && error.kind === 'conflict') return visibleDecksAfterAsyncWork(context)
        throw error
      }
    })
  } catch (error) { throw operationError(error, context) }
}

export async function loadOfficialPresetDecks(): Promise<OfficialL12PresetDeck[]> {
  if (officialPresetDecksPromise) return officialPresetDecksPromise
  // Preset decks are deploy-owned public data. Share concurrent requests
  // across lobby, archive and editor routes; once the request settles, let the
  // browser HTTP cache own reuse/revalidation so a new deployment is visible
  // without pinning an old fulfilled payload in the module forever.
  const request = Promise.all([
    fetch(deploymentPath('/data/l12/preset-decks.s1.json'), { cache: 'default' }),
    fetch(deploymentPath('/data/l12/preset-decks.s2.json'), { cache: 'default' }),
  ]).then(async responses => {
    if (responses.some(response => !response.ok)) throw new Error('官方预组加载失败')
    const seasons = await Promise.all(responses.map(response => response.json() as Promise<OfficialL12PresetDeck[]>))
    return seasons.flat().map(deck => ({
      ...deck,
      moraleIds: deck.moraleIds.map(canonicalMoraleCardId),
      specialIds: deck.specialIds ?? [],
    }))
  })
  officialPresetDecksPromise = request
  void request.then(
    () => { if (officialPresetDecksPromise === request) officialPresetDecksPromise = null },
    () => { if (officialPresetDecksPromise === request) officialPresetDecksPromise = null },
  )
  return request
}

export async function ensureOfficialPrebuiltDecks(loadPolicy = getEffectiveOperationsPolicy) {
  const context = captureDeckStorageContext()
  try {
    let decks = await syncSavedDecksFromAccount()
    if (!isCurrentDeckStorageContext(context)) return loadSavedDecks()
    if (context.accountId || context.token) return decks
    await withGuestDeckMutation(context, () => {
      const previous = currentDeckSnapshot(context)
      const current = structuredClone(previous.decks)
      let changed = previous.status === 'legacy'
      for (const deck of Object.values(current)) {
        if (deck.id && deck.revision) continue
        deck.id ||= globalThis.crypto?.randomUUID?.() || `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`
        deck.revision ||= 1
        changed = true
      }
      if (changed) commitSavedDecks(context, previous, current, markDeckCacheActivity(context))
    })
    decks = readSavedDecks(context.storageKey)
    if (stateForContext(context).seeded) return decks
    if (Object.keys(decks).length > 0) {
      await withGuestDeckMutation(context, () => { stateForContext(context).seeded = true })
      return decks
    }
    const presets = await loadOfficialPresetDecks()
    if (!isCurrentDeckStorageContext(context)) return loadSavedDecks()
    const configuredMasterIds = await loadPolicy().then(policy => new Set(policy.defaultPresetDeckIds)).catch(() => null)
    if (!isCurrentDeckStorageContext(context)) return loadSavedDecks()
    const defaults = configuredMasterIds?.size ? presets.filter(preset => configuredMasterIds.has(preset.masterId)) : presets
    return await withGuestDeckMutation(context, () => {
      const previous = currentDeckSnapshot(context)
      if (stateForContext(context).seeded || Object.keys(previous.decks).length > 0) return previous.decks
      const current = Object.fromEntries(defaults.map(preset => [preset.name, { ...preset,
        id: globalThis.crypto?.randomUUID?.() || `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`,
        revision: 1, cardIds: [...preset.cardIds], moraleIds: [...preset.moraleIds],
        specialIds: [...(preset.specialIds ?? [])], updatedAt: new Date().toISOString() }]))
      const result = commitSavedDecks(context, previous, current, markDeckCacheActivity(context))
      // Seeding is idempotent even if this optional marker cannot be persisted.
      stateForContext(context).seeded = true
      return result
    })
  } catch (error) { throw operationError(error, context) }
}

export async function saveDeck(deck: SavedL12Deck): Promise<SavedL12Deck> {
  const context = captureDeckStorageContext()
  let confirmed = false
  try {
    assertCompleteDeckAccount(context)
    await ensureDeckDatabase(context)
    const normalized = normalizeSavedDeck(deck)
    if (!context.accountId) return await withGuestDeckMutation(context, () => {
      const previous = currentDeckSnapshot(context)
      const entries = Object.values(previous.decks)
      const current = entries.find(value => normalized.id ? value.id === normalized.id : sameDeckName(value.name, normalized.name))
      if (normalized.id && (!current || current.revision !== normalized.revision) || !normalized.id && current?.id)
        throw new Error('牌库已被其他操作更新或删除，请重新打开；当前修改可另存为牌库')
      if (entries.some(value => sameDeckName(value.name, normalized.name)
        && (normalized.id ? value.id !== normalized.id : Boolean(value.id)))) throw new Error('已有同名牌库，请使用其他名称')
      const saved = { ...normalized, id: normalized.id || globalThis.crypto?.randomUUID?.()
        || `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`, revision: (normalized.revision ?? 0) + 1 }
      const currentDecks = { ...previous.decks }
      upsertCachedDeck(currentDecks, saved)
      commitSavedDecks(context, previous, currentDecks, markDeckCacheActivity(context))
      return saved
    })
    const previous = currentDeckSnapshot(context)
    const activity = await beginDeckActivity(context)
    const response = await (normalized.id
      ? platformRequest<SavedL12Deck>(`/api/decks/by-id/${encodeURIComponent(normalized.id)}`, {
        method: 'PUT', headers: getRepresentativeDeckRequestHeaders(), body: JSON.stringify({ deck: normalized, expectedRevision: normalized.revision }),
      }) : platformRequest<SavedL12Deck>('/api/decks', { method: 'POST', headers: getRepresentativeDeckRequestHeaders(), body: JSON.stringify(normalized) }))
    confirmed = true
    const saved = normalizeSavedDeck(response)
    // Older servers ignore this optional field. Never claim the selected cover was saved
    // unless the confirmed response actually echoes every selected ID in order.
    if (normalized.representativeCardIds?.length &&
      JSON.stringify(normalized.representativeCardIds.map(id => id.toLowerCase())) !==
      JSON.stringify((saved.representativeCardIds ?? []).map(id => id.toLowerCase())))
      throw new Error('服务器未确认代表卡；当前选择仍保留在编辑器中，请稍后重试')
    if (!saved.id || !saved.revision || normalized.id && saved.id !== normalized.id)
      throw new Error('服务器牌库身份或修订结果不一致')
    invalidatePrivateDeckSummaryCache(context.accountId)
    return await withGuestDeckMutation(context, () => {
      requireCurrentOperation(context, activity)
      const latest = currentDeckSnapshot(context)
      const existing = Object.values(latest.decks).find(value => value.id === saved.id)
      if (existing?.revision && existing.revision > saved.revision!) throw new Error('迟到的低修订结果不能覆盖当前牌库')
      const current = { ...previous.decks }
      upsertCachedDeck(current, saved)
      commitSavedDecks(context, previous, current, activity)
      return saved
    })
  } catch (error) { throw operationError(error, context, confirmed) }
}

export async function deleteDeck(target: string | SavedL12Deck): Promise<void> {
  const context = captureDeckStorageContext()
  let confirmed = false
  try {
    assertCompleteDeckAccount(context)
    await ensureDeckDatabase(context)
    const identify = () => {
      const previous = currentDeckSnapshot(context)
      const name = typeof target === 'string' ? target : target.name
      const id = typeof target === 'string' ? undefined : target.id
      if (context.accountId && typeof target !== 'string' && !id) throw new Error('牌库身份尚未同步，系统会自动重试加载')
      const current = id ? Object.values(previous.decks).find(deck => deck.id === id) : (Object.hasOwn(previous.decks, name) ? previous.decks[name] : undefined)
      if (!current) throw new Error('牌库已变化，未覆盖当前内容；本地编辑已保留，可继续编辑后提交')
      if (typeof target !== 'string' && target.revision !== current.revision) throw new Error('牌库已被其他操作更新，未覆盖当前内容；本地编辑已保留，可继续编辑后提交')
      return { previous, current }
    }
    const selected = identify()
    const activity = context.accountId ? await beginDeckActivity(context) : ''
    if (context.accountId) {
        const current = selected.current
        if (!current.id || !current.revision) throw new Error('牌库身份尚未同步，系统会自动重试加载')
        try { await platformRequest(`/api/decks/by-id/${encodeURIComponent(current.id)}?expectedRevision=${current.revision}`, { method: 'DELETE' }) }
        catch (error) {
          if (!error || typeof error !== 'object' || !('status' in error) || error.status !== 404) throw error
        }
        confirmed = true
        invalidatePrivateDeckSummaryCache(context.accountId)
    }
    await withGuestDeckMutation(context, () => {
        const { previous, current } = context.accountId ? selected : identify()
        const stamp = context.accountId ? activity : markDeckCacheActivity(context)
        requireCurrentOperation(context, stamp)
        const decks = { ...previous.decks }
        Object.keys(decks).filter(deckName => current.id ? decks[deckName]?.id === current.id : sameDeckName(deckName, current.name))
          .forEach(deckName => delete decks[deckName])
        commitSavedDecks(context, previous, decks, stamp)
    })
  } catch (error) { throw operationError(error, context, confirmed) }
}
export function validateDeck(deck: Pick<SavedL12Deck, 'name' | 'masterId' | 'cardIds' | 'moraleIds'> & { specialIds?: string[] }, catalog: DeckCard[], restrictions: readonly OperationsCardRestriction[] = [], withCity = false) {
  const byId = new Map(catalog.map(card => [card.id, card]))
  const master = byId.get(deck.masterId)
  const normalizedMoraleIds = deck.moraleIds.map(canonicalMoraleCardId)
  if (!deck.name.trim() || deck.name.trim().length > 24) return '牌库名称须为 1–24 个字符'
  if (!master || master.cardType !== 'master') return '请选择主宰'
  if (master.id === 'S01-02M2') return '复苏的奥西里斯不能被选择为主宰；请选择伊西斯'
  const countedMainDeckSize = deckCountSummary(deck.cardIds, byId).counted
  const cities = withCity ? catalog.filter(c => c.cardType === 'divinity' && c.faction === master.faction) : []
  const armor = cities[0]?.cost ?? cities[0]?.hp ?? 0
  if (withCity && (cities.length !== 1 || armor <= 0)) return '未找到该主宰阵营唯一的主城'
  const limit = 50 + armor
  if (countedMainDeckSize < 40 || countedMainDeckSize > limit) return `主牌库须为 40–${limit} 张（规则标明不计入构筑的卡牌除外，当前 ${countedMainDeckSize} 张）`
  const counts = new Map<string, number>()
  const resolveRestriction = (cardId: string) => resolveDeckRestriction(cardId, deck.masterId, restrictions)
  const seasonalCounts = [deck.masterId, ...deck.cardIds, ...normalizedMoraleIds, ...(deck.specialIds ?? [])]
    .reduce((map, id) => map.set(id, (map.get(id) ?? 0) + 1), new Map<string, number>())
  for (const [id, count] of seasonalCounts) {
    const rule = resolveRestriction(id)
    if (!rule || count <= rule.maxCopies) continue
    const name = byId.get(id)?.nameZh ?? id
    return rule.maxCopies === 0
      ? `${name} 当前被禁用${rule.reason ? `：${rule.reason}` : ''}`
      : `${name} 当前最多可投入 ${rule.maxCopies} 张${rule.reason ? `：${rule.reason}` : ''}`
  }
  for (const id of deck.cardIds) {
    const card = byId.get(id)
    if (isDerivedSpecialCard(card)) return `${card?.nameZh ?? id}为 Limit ${card?.deckLimit ?? 1} 的衍生卡，不能放入主牌库`
    if (!card || !MAIN_DECK_TYPES.has(card.cardType)) return `无效主牌：${id}`
    if (card.faction !== 'universal' && card.faction !== master.faction) return `${card.nameZh} 与主宰阵营不符`
    const count = (counts.get(id) || 0) + 1
    const seasonal = resolveRestriction(id)
    const limit = Math.min(card.deckLimit ?? 3, seasonal?.maxCopies ?? Number.MAX_SAFE_INTEGER)
    if (count > limit) return `${card.nameZh} 同编号最多 ${limit} 张`
    counts.set(id, count)
  }
  const moraleCount = master.faction === 'taiyangcheng' ? 6 : 8
  if (normalizedMoraleIds.length !== moraleCount) return `士气牌库须为 ${moraleCount} 张`
  if (normalizedMoraleIds.some(id => {
    const card = byId.get(id)
    return !card || card.cardType !== 'rune' || card.faction !== master.faction
      || moraleIdentityByFaction.get(master.faction)?.canonicalCardId !== id
  })) return '士气卡与主宰阵营不符'
  const trialCapacity = trialCapacityForMaster(master)
  if ((deck.specialIds ?? []).length !== trialCapacity) return trialCapacity
    ? `试炼区须为 ${trialCapacity} 张（当前 ${(deck.specialIds ?? []).length} 张）`
    : `${master.nameZh} 不能携带试炼`
  if (new Set(deck.specialIds ?? []).size !== (deck.specialIds ?? []).length) return '试炼区不能放入重复卡牌'
  if ((deck.specialIds ?? []).some(id => {
    const card = byId.get(id)
    return !card || card.cardType !== 'trial' || card.faction !== master.faction
  })) return '特殊区卡牌与主宰阵营不符'
  return ''
}

/**
 * The playable catalog intentionally excludes presentation-only alternate card
 * numbers. The archive filters by the authoritative product directory and adds
 * only approved presentation assets without changing deck building, sandbox,
 * or server card identities.
 */
export async function loadCardArchiveCatalog(): Promise<DeckCard[]> {
  const [catalog, lookup] = await Promise.all([
    loadDeckCatalog(),
    loadLookupCatalog(),
  ])
  const catalogById = new Map(catalog.map(card => [card.id, card]))
  const byId = new Map(catalog
    .filter(card => productInclusionsByCardId.has(card.id))
    .map(card => [card.id, withProductInclusions(card)]))
  lookup.filter(card => productInclusionsByCardId.has(card.cardNo)).map(lookupDeckCard).forEach(card => {
    if (byId.has(card.id)) return
    const base = card.id.endsWith('A') ? byId.get(card.id.slice(0, -1)) : undefined
    const archiveVersion = base && base.nameZh.trim() === card.nameZh.trim()
      ? {
          ...base,
          id: card.id,
          number: card.number,
          product: card.product,
          imageUrl: card.imageUrl,
          rarity: card.rarity ?? base.rarity,
        }
      : card
    byId.set(archiveVersion.id, withProductInclusions(normalizeCardPresentation(normalizeMoraleCatalogCard(archiveVersion))))
  })
  cardArchiveAssets.forEach(asset => {
    const base = byId.get(asset.baseCardId) ?? catalogById.get(asset.baseCardId)
    const existing = byId.get(asset.id)
    if (existing) {
      byId.set(asset.id, {
        ...existing,
        products: [...asset.products],
        rarity: asset.rarity || existing.rarity,
        archiveBaseCardId: asset.baseCardId,
      })
      return
    }
    if (!base) return
    byId.set(asset.id, normalizeCardPresentation({
      ...base,
      id: asset.id,
      number: asset.number ?? asset.id,
      nameZh: asset.nameZh ?? base.nameZh,
      effect: asset.effect ?? base.effect,
      product: asset.product,
      products: [...asset.products],
      rarity: asset.rarity,
      imageUrl: undefined,
      archiveBaseCardId: asset.baseCardId,
    }))
  })
  return [...byId.values()]
}

export function resolveDeckRestriction(cardId: string, masterId: string, restrictions: readonly OperationsCardRestriction[]) {
  const specific = masterId && restrictions.find(rule => rule.cardId === cardId && rule.masterId === masterId)
  return specific || restrictions.find(rule => rule.cardId === cardId && !rule.masterId
    && !rule.excludedMasterIds?.includes(masterId))
}

export function effectiveDeckLimit(card: DeckCard, masterId: string, restrictions: readonly OperationsCardRestriction[] = []) {
  const configured = resolveDeckRestriction(card.id, masterId, restrictions)?.maxCopies
    ?? Number.MAX_SAFE_INTEGER
  return Math.min(card.deckLimit ?? 3, configured)
}

export function doesNotCountTowardMainDeck(card: DeckCard | undefined) {
  return bypassesNormalDrawDeck(card)
}

export function isDerivedSpecialCard(card: DeckCard | undefined) {
  return isDerivedDeckSpecialCard(card)
}

export function deckCountSummary(cardIds: readonly string[], cards: ReadonlyMap<string, DeckCard>) {
  const uncounted = cardIds.reduce((sum, id) => sum + (doesNotCountTowardMainDeck(cards.get(id)) ? 1 : 0), 0)
  const counted = cardIds.length - uncounted
  return { counted, uncounted, label: `${counted}${uncounted ? `(${uncounted})` : ''}` }
}

export function trialCapacityForMaster(master: DeckCard | undefined) {
  if (!master || master.faction !== 'otherworld') return 0
  const effect = master.effect ?? ''
  let capacity = 1
  const carried = effect.match(/可携带\s*(\d+)\s*张[^。；\n]*试炼/)
  if (carried) capacity = Math.max(capacity, Number(carried[1]) || 0)
  for (const match of effect.matchAll(/可完成的试炼数量增加\s*(\d+)\s*张/g)) capacity += Number(match[1]) || 0
  return capacity
}

export function buildMoraleDeck(master: DeckCard | undefined, catalog: DeckCard[]) {
  if (!master) return []
  const identity = moraleIdentityByFaction.get(master.faction)
  if (!identity || !catalog.some(card => card.id === identity.canonicalCardId)) return []
  return Array(master.faction === 'taiyangcheng' ? 6 : 8).fill(identity.canonicalCardId)
}
