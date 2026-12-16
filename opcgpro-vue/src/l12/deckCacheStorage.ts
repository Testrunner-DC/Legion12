import type { SavedL12Deck } from './decks'
import { decodeDeckCache, encodeDeckCache, type EncodedDeckCache } from './deckCacheCodec'
import { crc32 } from './deckCodeCodec'

export type DeckSelectionAliases = Record<string, { raw: string; resolved: string }>
export interface ReadableDeckCache {
  status: 'missing' | 'legacy' | 'ready'
  raw: string | null
  owner: string
  generation: string | null
  decks: Record<string, SavedL12Deck>
  aliases: DeckSelectionAliases
  legacyRaw?: string | null
}
export interface UnavailableDeckCache {
  status: 'unavailable'
  raw: string | null
  owner: string
  decks: null
  error: DeckCacheStorageError
}
export type DeckCacheSnapshot = ReadableDeckCache | UnavailableDeckCache
export class DeckCacheStorageError extends Error {
  constructor(message: string, readonly kind: 'unavailable' | 'conflict' | 'persistence') { super(message) }
}

interface CacheBody {
  format: 'l12-deck-cache'
  schema: 1
  owner: string
  generation: string
  entries: Record<string, EncodedDeckCache>
  aliases: DeckSelectionAliases
  legacyRaw?: string | null
}
const encoder = new TextEncoder()
const owns = (value: object, key: PropertyKey) => Object.prototype.hasOwnProperty.call(value, key)
function object(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value)
    && Object.getPrototypeOf(value) === Object.prototype
}
function fail(message: string, kind: DeckCacheStorageError['kind'] = 'unavailable'): never {
  throw new DeckCacheStorageError(message, kind)
}
function checksum(body: CacheBody) { return crc32(encoder.encode(JSON.stringify(body))).toString(16).padStart(8, '0') }
function same(left: unknown, right: unknown): boolean {
  if (Object.is(left, right)) return true
  if (!left || !right || typeof left !== 'object' || typeof right !== 'object') return false
  if (Array.isArray(left) !== Array.isArray(right)) return false
  const keys = Reflect.ownKeys(left)
  return keys.length === Reflect.ownKeys(right).length
    && keys.every(key => owns(right, key) && same(Reflect.get(left, key), Reflect.get(right, key)))
}
function checkedDecks(decks: unknown): Record<string, SavedL12Deck> {
  if (!object(decks)) fail('牌库缓存列表格式损坏；原数据已保留')
  return Object.fromEntries(Object.entries(decks).map(([key, value]) => {
    const restored = decodeDeckCache(encodeDeckCache(value as SavedL12Deck))
    if (!same(value, restored)) fail('牌库缓存不能无损转换；原数据已保留')
    return [key, restored]
  }))
}
function checkedAliases(value: unknown): DeckSelectionAliases {
  if (!object(value) || Reflect.ownKeys(value).length > 6) fail('牌库选择解释计划无效')
  for (const alias of Object.values(value)) {
    if (!object(alias) || Reflect.ownKeys(alias).length !== 2 || typeof alias.raw !== 'string'
      || typeof alias.resolved !== 'string' || !alias.resolved) fail('牌库选择解释计划无效')
  }
  return value as DeckSelectionAliases
}
function parse(raw: string | null, owner: string): ReadableDeckCache {
  if (raw === null) return { status: 'missing', raw, owner, generation: null, decks: {}, aliases: {} }
  let value: unknown
  try { value = JSON.parse(raw) } catch { fail('牌库缓存格式损坏；原数据已保留') }
  if (!object(value)) fail('牌库缓存列表格式损坏；原数据已保留')
  // A deck named "schema" or "format" is still a legacy map entry, not an envelope.
  if (typeof value.format !== 'string' && typeof value.schema !== 'number') {
    return { status: 'legacy', raw, owner, generation: null, decks: checkedDecks(value), aliases: {} }
  }
  if (value.format !== 'l12-deck-cache' || value.schema !== 1) fail('牌库缓存版本不受支持；原数据已保留')
  const fields = ['format', 'schema', 'owner', 'generation', 'entries', 'aliases', 'checksum']
  if (owns(value, 'legacyRaw')) fields.push('legacyRaw')
  if (Reflect.ownKeys(value).length !== fields.length || fields.some(key => !owns(value, key))
    || value.owner !== owner || typeof value.generation !== 'string' || !value.generation
    || typeof value.checksum !== 'string' || !object(value.entries)
    || owns(value, 'legacyRaw') && value.legacyRaw !== null && typeof value.legacyRaw !== 'string') fail('牌库缓存字段或归属不正确；原数据已保留')
  const aliases = checkedAliases(value.aliases)
  const body: CacheBody = { format: 'l12-deck-cache', schema: 1, owner, generation: value.generation,
    entries: value.entries as Record<string, EncodedDeckCache>, aliases,
    ...(owns(value, 'legacyRaw') ? { legacyRaw: value.legacyRaw as string | null } : {}) }
  if (checksum(body) !== value.checksum) fail('牌库缓存整体校验失败；原数据已保留')
  const decks = Object.fromEntries(Object.entries(body.entries).map(([key, entry]) => [key, decodeDeckCache(entry)]))
  return { status: 'ready', raw, owner, generation: body.generation, decks, aliases,
    ...(owns(body, 'legacyRaw') ? { legacyRaw: body.legacyRaw } : {}) }
}

// Bind validation to the exact immutable input, never the mutable deck objects.
// Weak keys keep this local to the lifetime of each returned snapshot.
const verifiedReads = new WeakMap<ReadableDeckCache, { key: string; owner: string; raw: string | null }>()

/** Read errors are explicit states. No read performs a migration, repair or write. */
export function readDeckCache(storage: Pick<Storage, 'getItem'>, key: string, owner: string): DeckCacheSnapshot {
  let raw: string | null = null
  try {
    raw = storage.getItem(key)
    const snapshot = parse(raw, owner)
    verifiedReads.set(snapshot, { key, owner, raw })
    return snapshot
  }
  catch (error) {
    return { status: 'unavailable', raw, owner, decks: null,
      error: error instanceof DeckCacheStorageError ? error
        : new DeckCacheStorageError(`牌库缓存无法读取：${error instanceof Error ? error.message : '存储不可用'}；原数据已保留`, 'unavailable') }
  }
}
export function requireDeckCache(snapshot: DeckCacheSnapshot): ReadableDeckCache {
  if (snapshot.status === 'unavailable') throw snapshot.error
  return snapshot
}

/** One key is the transaction boundary, including the interpretation of old selection references. */
export function commitDeckCache(storage: Pick<Storage, 'getItem' | 'setItem'>, key: string,
  previous: ReadableDeckCache, decks: Record<string, SavedL12Deck>, generation: string,
  aliases: DeckSelectionAliases = previous.aliases, guard: () => void = () => {}) : ReadableDeckCache {
  guard()
  const proof = verifiedReads.get(previous)
  let currentRaw: string | null
  if (proof && proof.key === key && proof.owner === previous.owner && proof.raw === previous.raw) {
    try { currentRaw = storage.getItem(key) }
    catch { fail('牌库缓存无法读取；原数据已保留') }
    // Keep damaged or foreign data distinct from a valid newer revision.
    if (currentRaw !== proof.raw) requireDeckCache(readDeckCache({ getItem: () => currentRaw }, key, previous.owner))
  } else {
    currentRaw = requireDeckCache(readDeckCache(storage, key, previous.owner)).raw
  }
  if (currentRaw !== previous.raw) fail('牌库缓存已由其他操作更新，未覆盖当前内容；本地编辑已保留，可继续编辑后提交', 'conflict')
  // The final parse below already decodes every entry and verifies all
  // fields against the input. Avoid a second encode/decode before that.
  if (!object(decks)) fail('牌库缓存列表格式损坏；原数据已保留')
  const plan = checkedAliases(aliases)
  const body: CacheBody = { format: 'l12-deck-cache', schema: 1, owner: previous.owner, generation,
    entries: Object.fromEntries(Object.entries(decks).map(([name, deck]) => [name, encodeDeckCache(deck)])), aliases: plan,
    ...(owns(previous, 'legacyRaw') ? { legacyRaw: previous.legacyRaw } : {}) }
  const raw = JSON.stringify({ ...body, checksum: checksum(body) })
  const result = parse(raw, previous.owner)
  if (!same(decks, result.decks) || !same(plan, result.aliases)) fail('牌库缓存写入前核验失败；原数据已保留')
  guard()
  // Production callers provide the current IDB transaction's private record.
  // This pure codec/CAS helper never makes Web Storage a write authority.
  if (storage.getItem(key) !== previous.raw) fail('牌库缓存已由其他操作更新，未覆盖当前内容；本地编辑已保留，可继续编辑后提交', 'conflict')
  try { storage.setItem(key, raw) }
  catch (error) { fail(`本机牌库缓存写入失败：${error instanceof Error ? error.message : '存储不可用'}；原数据已保留`, 'persistence') }
  return result
}

export function interpretDeckSelection(snapshot: ReadableDeckCache, key: string, raw: string): string {
  const alias = snapshot.aliases[key]
  return alias?.raw === raw ? alias.resolved : raw
}
