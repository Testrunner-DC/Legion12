import type { SeasonDefinitionView } from '../platform'

export type ArticleTextBlockType = 'paragraph' | 'h2' | 'h3' | 'bulletList' | 'orderedList' | 'quote'
export type ArticleBlockType = ArticleTextBlockType | 'image' | 'divider' | 'card' | 'publicDeck' | ArticleSeasonBlockType
export type ArticleMarkType = 'bold' | 'italic' | 'underline' | 'strikethrough' | 'link'
export type ArticleTextAlign = 'left' | 'center' | 'right' | 'justify'

export interface ArticleMark {
  type: ArticleMarkType
  from: number
  to: number
  href?: string
}

export interface ArticleTextBlock {
  id: string
  type: ArticleTextBlockType
  text: string
  marks: ArticleMark[]
  align: ArticleTextAlign
}

export interface ArticleImageBlock {
  id: string
  type: 'image'
  mediaAssetId: string
  alt: string
  caption: string
}

export interface ArticleDividerBlock { id: string; type: 'divider' }
export interface ArticleCardBlock { id: string; type: 'card'; cardId: string; alternateArtId?: string; caption?: string }
export interface ArticlePublicDeckBlock { id: string; type: 'publicDeck'; reference: string }
export type ArticleSeasonBlockType = 'seasonDisasters' | 'seasonRestrictions'
export interface ArticleSeasonRestriction {
  cardId: string
  maxCopies: number
  masterId?: string
  excludedMasterIds?: string[]
}
type ArticleSeasonSource = {
  id: string
  sourceSlot: 'current' | 'next'
  seasonId: string
  seasonName: string
  revision: number
}
export type ArticleSeasonBlock = ArticleSeasonSource & (
  | { type: 'seasonDisasters'; disasterCardIds: string[] }
  | { type: 'seasonRestrictions'; cardRestrictions: ArticleSeasonRestriction[] }
)
export type ArticleBlock = ArticleTextBlock | ArticleImageBlock | ArticleDividerBlock | ArticleCardBlock | ArticlePublicDeckBlock | ArticleSeasonBlock
export interface ArticleBodyDocument { format: 'l12-blocks'; version: 1; blocks: ArticleBlock[] }
export interface ArticleInlineRun { text: string; bold: boolean; italic: boolean; underline: boolean; strikethrough: boolean; href: string }
export interface ArticleListItem { text: string; from: number; to: number }

const textTypes = new Set<ArticleTextBlockType>(['paragraph', 'h2', 'h3', 'bulletList', 'orderedList', 'quote'])
const markTypes = new Set<ArticleMarkType>(['bold', 'italic', 'underline', 'strikethrough', 'link'])
const alignTypes = new Set<ArticleTextAlign>(['left', 'center', 'right', 'justify'])
export const ARTICLE_BLOCK_ID_MAX_LENGTH = 80

export function articleBlockId() {
  return globalThis.crypto?.randomUUID?.() ?? `block-${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`
}

function boundedArticleBlockId(value: unknown) {
  return typeof value === 'string' ? value.trim().slice(0, ARTICLE_BLOCK_ID_MAX_LENGTH) : ''
}

function unusedArticleBlockId(used: Set<string>, createId: () => string) {
  const base = boundedArticleBlockId(createId()) || 'block'
  if (!used.has(base)) return base
  for (let sequence = 2; ; sequence += 1) {
    const suffix = `-${sequence}`
    const candidate = `${base.slice(0, ARTICLE_BLOCK_ID_MAX_LENGTH - suffix.length)}${suffix}`
    if (!used.has(candidate)) return candidate
  }
}

export function normalizeArticleBlockIds(blocks: readonly ArticleBlock[], createId: () => string = articleBlockId): ArticleBlock[] {
  const used = new Set<string>()
  return blocks.map(block => {
    const candidate = boundedArticleBlockId(block.id)
    const id = candidate && !used.has(candidate) ? candidate : unusedArticleBlockId(used, createId)
    used.add(id)
    return id === block.id ? block : { ...block, id } as ArticleBlock
  })
}

export function newArticleTextBlock(type: ArticleTextBlockType = 'paragraph', text = ''): ArticleTextBlock {
  return { id: articleBlockId(), type, text, marks: [], align: 'left' }
}

export function newArticleImageBlock(): ArticleImageBlock {
  return { id: articleBlockId(), type: 'image', mediaAssetId: '', alt: '', caption: '' }
}

export function newArticleDividerBlock(): ArticleDividerBlock { return { id: articleBlockId(), type: 'divider' } }
export function newArticleCardBlock(cardId: string, caption = '', alternateArtId = ''): ArticleCardBlock {
  const cleanCaption = cleanArticleCardCaption(caption)
  const artId = cleanArticleAlternateArtId(alternateArtId)
  return { id: articleBlockId(), type: 'card', cardId: cleanArticleCardId(cardId), ...(artId ? { alternateArtId: artId } : {}), ...(cleanCaption ? { caption: cleanCaption } : {}) }
}
export function newArticlePublicDeckBlock(reference: string): ArticlePublicDeckBlock {
  return { id: articleBlockId(), type: 'publicDeck', reference: articlePublicDeckReference(reference) }
}

export function isArticleSeasonBlock(block: ArticleBlock): block is ArticleSeasonBlock {
  return block.type === 'seasonDisasters' || block.type === 'seasonRestrictions'
}

function isSeasonCardId(value: unknown): value is string {
  return typeof value === 'string' && /^[A-Z0-9._-]{3,64}$/.test(value)
}

function isSeasonCardList(value: unknown): value is string[] {
  return Array.isArray(value) && value.every(isSeasonCardId) && new Set(value).size === value.length
}

// Copy only public fields at all three boundaries: insertion, parsing and serialization.
// Reject a malformed block as a unit: dropping a rule or an exception changes the announcement.
function cleanSeasonBlock(block: Record<string, unknown>): ArticleSeasonBlock | null {
  const { type, sourceSlot, seasonId, seasonName, revision } = block
  if ((sourceSlot !== 'current' && sourceSlot !== 'next')
    || typeof seasonId !== 'string' || (!(sourceSlot === 'next' && !seasonId) && !/^[A-Za-z0-9._-]{1,64}$/.test(seasonId))
    || typeof seasonName !== 'string' || !seasonName.trim() || seasonName.length > 100
    || typeof revision !== 'number' || !Number.isSafeInteger(revision) || revision < 1) return null
  const source: ArticleSeasonSource = { id: boundedArticleBlockId(block.id), sourceSlot, seasonId, seasonName, revision }
  if (type === 'seasonDisasters') {
    const ids = block.disasterCardIds
    if (!isSeasonCardList(ids) || ids.length < 9 || ids.length > 64 || ids[ids.length - 1] !== 'S01-DS10') return null
    return { ...source, type, disasterCardIds: [...ids] }
  }
  if (type !== 'seasonRestrictions' || !Array.isArray(block.cardRestrictions)) return null
  const cardRestrictions: ArticleSeasonRestriction[] = []
  const scopes = new Set<string>()
  for (const rule of block.cardRestrictions) {
    if (!rule || typeof rule !== 'object') return null
    const { cardId, masterId, maxCopies, excludedMasterIds } = rule
    if (!isSeasonCardId(cardId) || !Number.isInteger(maxCopies) || maxCopies < 0 || maxCopies > 3
      || (masterId != null && !isSeasonCardId(masterId))
      || (excludedMasterIds != null && !isSeasonCardList(excludedMasterIds))
      || (masterId && excludedMasterIds?.length)) return null
    const scope = cardId + ':' + (masterId || '')
    if (scopes.has(scope)) return null
    scopes.add(scope)
    const entry: ArticleSeasonRestriction = { cardId, maxCopies }
    if (masterId) entry.masterId = masterId
    if (excludedMasterIds?.length) entry.excludedMasterIds = [...excludedMasterIds]
    cardRestrictions.push(entry)
  }
  return { ...source, type, cardRestrictions }
}

function requireSeasonBlock(value: Record<string, unknown>) {
  const result = cleanSeasonBlock(value)
  if (!result) throw new Error('赛季组件数据不完整，请重新选择已保存的赛季。')
  return result
}

export function articleSeasonBlockFor(type: ArticleSeasonBlockType, sourceSlot: ArticleSeasonBlock['sourceSlot'],
  season: SeasonDefinitionView, id: string = articleBlockId()): ArticleSeasonBlock {
  return requireSeasonBlock({
    id, type, sourceSlot, seasonId: season.seasonId, seasonName: season.name, revision: season.revision,
    disasterCardIds: season.configuration.disasterPool?.cardIds,
    cardRestrictions: season.configuration.cardRestrictions,
  })
}

export function isArticleTextBlock(block: ArticleBlock): block is ArticleTextBlock {
  return textTypes.has(block.type as ArticleTextBlockType)
}

export function cleanArticleCardId(value: string) {
  const cardId = value.trim()
  return /^[A-Za-z0-9-]{1,100}$/.test(cardId) ? cardId : ''
}

export function cleanArticleCardCaption(value: string) { return value.trim().slice(0, 500) }

export function cleanArticleAlternateArtId(value: string) {
  const id = value.trim()
  return /^[A-Za-z0-9:_-]{1,100}$/.test(id) ? id : ''
}

export function articlePublicDeckReference(value: string) {
  const input = value.trim()
  let reference = input
  if (/^https?:\/\//i.test(input)) {
    try {
      const path = new URL(input).pathname.replace(/\/+$/, '')
      const match = path.match(/(?:^|\/)decks\/([^/]+)$/)
      if (!match) return ''
      reference = decodeURIComponent(match[1])
    } catch { return '' }
  } else if (input.startsWith('/')) {
    const path = input.split(/[?#]/, 1)[0].replace(/\/+$/, '')
    const match = path.match(/(?:^|\/)decks\/([^/]+)$/)
    if (!match) return ''
    try { reference = decodeURIComponent(match[1]) }
    catch { return '' }
  }
  const canonical = reference.replaceAll('-', '').toLocaleUpperCase('en-US')
  return /^[23456789ABCDEFGHJKMNPQRSTVWXYZ]{12}$/.test(canonical) ? canonical : ''
}

function cleanMarks(value: unknown, textLength: number): ArticleMark[] {
  if (!Array.isArray(value)) return []
  return value.flatMap(mark => {
    if (!mark || typeof mark !== 'object') return []
    const item = mark as Record<string, unknown>
    if (!markTypes.has(item.type as ArticleMarkType)) return []
    const from = Number(item.from); const to = Number(item.to)
    if (!Number.isInteger(from) || !Number.isInteger(to) || from < 0 || to <= from || to > textLength) return []
    const type = item.type as ArticleMarkType
    const href = type === 'link' ? safeArticleHref(String(item.href || '')) : ''
    if (type === 'link' && !href) return []
    return [{ type, from, to, ...(href ? { href } : {}) }]
  }).slice(0, 200)
}

function cleanStructuredBlock(value: unknown): ArticleBlock | null {
  if (!value || typeof value !== 'object') return null
  const block = value as Record<string, unknown>
  const id = typeof block.id === 'string' ? block.id : ''
  if (block.type === 'seasonDisasters' || block.type === 'seasonRestrictions') return cleanSeasonBlock(block)
  if (block.type === 'image') {
    return {
      id, type: 'image', mediaAssetId: String(block.mediaAssetId || '').slice(0, 100),
      alt: String(block.alt || '').slice(0, 180), caption: String(block.caption || '').slice(0, 500),
    }
  }
  if (block.type === 'divider') return { id, type: 'divider' }
  if (block.type === 'card') {
    const cardId = cleanArticleCardId(String(block.cardId || ''))
    const alternateArtId = typeof block.alternateArtId === 'string' ? cleanArticleAlternateArtId(block.alternateArtId) : ''
    const caption = cleanArticleCardCaption(String(block.caption || ''))
    return cardId ? { id, type: 'card', cardId, ...(alternateArtId ? { alternateArtId } : {}), ...(caption ? { caption } : {}) } : null
  }
  if (block.type === 'publicDeck') {
    const reference = articlePublicDeckReference(String(block.reference || ''))
    return reference ? { id, type: 'publicDeck', reference } : null
  }
  if (!textTypes.has(block.type as ArticleTextBlockType)) return null
  const text = String(block.text || '').slice(0, 20_000)
  const align = alignTypes.has(block.align as ArticleTextAlign) ? block.align as ArticleTextAlign : 'left'
  return { id, type: block.type as ArticleTextBlockType, text, marks: cleanMarks(block.marks, text.length), align }
}

export function parseArticleBody(value?: string | null): ArticleBodyDocument {
  const source = value || ''
  if (source.trimStart().startsWith('{')) {
    try {
      const parsed = JSON.parse(source) as Record<string, unknown>
      if (parsed.format === 'l12-blocks' && parsed.version === 1 && Array.isArray(parsed.blocks)) {
        const blocks = normalizeArticleBlockIds(parsed.blocks.slice(0, 200).map(cleanStructuredBlock)
          .filter((block): block is ArticleBlock => Boolean(block)))
        return { format: 'l12-blocks', version: 1, blocks: blocks.length ? blocks : [newArticleTextBlock()] }
      }
    } catch { /* Legacy plain text may legitimately begin with a brace. */ }
  }
  const paragraphs = source ? source.split(/\r?\n\s*\r?\n/).map(text => text.trim()).filter(Boolean) : []
  return { format: 'l12-blocks', version: 1, blocks: paragraphs.length ? paragraphs.map(text => newArticleTextBlock('paragraph', text)) : [newArticleTextBlock()] }
}

export function serializeArticleBody(document: ArticleBodyDocument) {
  const blocks = normalizeArticleBlockIds(document.blocks).map(block => isArticleSeasonBlock(block)
    ? requireSeasonBlock(block) : block)
  return JSON.stringify({ format: 'l12-blocks', version: 1, blocks })
}

export function articleBodyText(value?: string | null, limit = 260) {
  const text = parseArticleBody(value).blocks.map(block => block.type === 'image' ? block.caption
    : block.type === 'card' ? block.caption || ''
    : isArticleSeasonBlock(block) ? block.seasonName + (block.type === 'seasonDisasters' ? ' · 赛季天灾' : ' · 赛季禁限')
    : isArticleTextBlock(block) ? block.text : '')
    .filter(Boolean).join(' ').replace(/\s+/g, ' ').trim()
  return text.length > limit ? `${text.slice(0, limit).trimEnd()}…` : text
}

export function safeArticleHref(value: string) {
  const href = value.trim()
  if (href.startsWith('/') && !href.startsWith('//')) return href
  try {
    const url = new URL(href)
    return url.protocol === 'http:' || url.protocol === 'https:' ? href : ''
  } catch { return '' }
}

export function articleInlineRuns(text: string, marks: ArticleMark[], from = 0, to = text.length): ArticleInlineRun[] {
  const start = Math.max(0, from); const end = Math.min(text.length, to)
  if (end <= start) return []
  const activeMarks = marks.filter(mark => mark.from < end && mark.to > start)
  const boundaries = [...new Set([start, end, ...activeMarks.flatMap(mark => [Math.max(start, mark.from), Math.min(end, mark.to)])])]
    .sort((left, right) => left - right)
  return boundaries.slice(0, -1).map((boundary, index) => {
    const next = boundaries[index + 1]
    const covering = activeMarks.filter(mark => mark.from <= boundary && mark.to >= next)
    return {
      text: text.slice(boundary, next), bold: covering.some(mark => mark.type === 'bold'),
      italic: covering.some(mark => mark.type === 'italic'),
      underline: covering.some(mark => mark.type === 'underline'),
      strikethrough: covering.some(mark => mark.type === 'strikethrough'),
      href: covering.find(mark => mark.type === 'link')?.href || '',
    }
  }).filter(run => run.text)
}

export function articleListItems(text: string): ArticleListItem[] {
  const items: ArticleListItem[] = []
  const expression = /[^\r\n]+/g
  for (const match of text.matchAll(expression)) {
    const from = match.index ?? 0
    const itemText = match[0].trim()
    if (!itemText) continue
    const leading = match[0].indexOf(itemText)
    items.push({ text: itemText, from: from + leading, to: from + leading + itemText.length })
  }
  return items
}
