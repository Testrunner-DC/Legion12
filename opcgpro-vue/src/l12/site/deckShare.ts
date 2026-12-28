import { drawDeckPoster, posterArt } from './deckPoster'
import { automaticExtraCardIdsForMaster, deckCountSummary, type DeckCard, type SavedL12Deck } from '@/l12/decks'
import { compareDeckCardIds } from '@/l12/deckOrdering'
import { resolveCardAssetUrls } from '@/l12/cardAssets'
import { isHorizontalCardType } from '@/l12/cardPresentation'
import QRCode from 'qrcode'

export { encodeDeckCode, decodeDeckCode } from '../deckCodeCodec'

async function loadImage(cardId: string | undefined, legacyUrl?: string) {
  const candidates = await resolveCardAssetUrls(cardId ?? '', legacyUrl, 'detail')
  for (const url of candidates) {
    try {
      const response = await fetch(url, { credentials: url.startsWith('/') ? 'same-origin' : 'omit' })
      if (!response.ok) continue
      return await createImageBitmap(await response.blob())
    } catch {
      // 单向尝试下一候选；任何单图失败都不能中断整张牌库图。
    }
  }
  return null
}

function loadDataImage(url: string) {
  return new Promise<HTMLImageElement>((resolve, reject) => {
    const image = new Image()
    image.onload = () => resolve(image)
    image.onerror = () => reject(new Error('二维码图像生成失败'))
    image.src = url
  })
}

export interface DeckImageAlternateArt {
  id: string
  artCode?: string
  displayName?: string
  imageUrl?: string
  thumbnailUrl?: string
  cardImageId?: string
  builtIn?: boolean
}

export interface DeckImageOptions {
  publicUrl?: string
  alternateArts?: readonly DeckImageAlternateArt[]
}

export interface DeckImageAppearance {
  artId: string
  label: string
  cardImageId: string
  legacyUrl?: string
}

export interface DeckImageGroup extends DeckImageAppearance {
  cardId: string
  count: number
}

function appearanceFor(cardId: string, artId: string, arts: ReadonlyMap<string, DeckImageAlternateArt>, byId: ReadonlyMap<string, DeckCard>): DeckImageAppearance {
  const art = artId ? arts.get(artId) : undefined
  return {
    artId,
    label: art ? [art.artCode, art.displayName].filter(Boolean).join(' · ') : artId ? `异画 · ${artId}` : '原画',
    cardImageId: art?.cardImageId || (artId || cardId),
    legacyUrl: art ? (art.builtIn ? undefined : art.thumbnailUrl || art.imageUrl) : artId ? undefined : byId.get(cardId)?.imageUrl,
  }
}

export function deckImageGroups(deck: SavedL12Deck, catalog: DeckCard[], alternateArts: readonly DeckImageAlternateArt[] = []): DeckImageGroup[] {
  const byId = new Map(catalog.map(card => [card.id, card]))
  const arts = new Map(alternateArts.map(art => [art.id, art]))
  const masterFaction = byId.get(deck.masterId)?.faction
  const totals = deck.cardIds.reduce((map, id) => map.set(id, (map.get(id) || 0) + 1), new Map<string, number>())
  return [...totals.keys()].sort((left, right) => compareDeckCardIds(left, right, byId, masterFaction)).flatMap(cardId => {
    const count = totals.get(cardId) ?? 0
    const explicit = [...(deck.alternateArtCopies?.[cardId] ?? [])].slice(0, count)
    const appearances = explicit.length ? explicit : Array(count).fill(deck.alternateArtSelections?.[cardId] ?? '') as string[]
    while (appearances.length < count) appearances.push('')
    const grouped = new Map<string, number>()
    appearances.forEach(artId => grouped.set(artId, (grouped.get(artId) ?? 0) + 1))
    return [...grouped].map(([artId, appearanceCount]) => ({
      cardId,
      count: appearanceCount,
      ...appearanceFor(cardId, artId, arts, byId),
    }))
  })
}

export async function createDeckImageBlob(deck: SavedL12Deck, catalog: DeckCard[], options: DeckImageOptions = {}) {
  const byId = new Map(catalog.map(card => [card.id, card]))
  const publicUrl = /^https?:\/\//i.test(options.publicUrl?.trim() ?? '') ? options.publicUrl!.trim() : ''
  const alternateArts = new Map((options.alternateArts ?? []).map(art => [art.id, art]))
  const groups = deckImageGroups(deck, catalog, options.alternateArts)
  const extraIds = [...new Set([
    ...(deck.specialIds ?? []),
    ...automaticExtraCardIdsForMaster(deck.masterId),
  ])]
  const canvas = document.createElement('canvas')
  canvas.width = 1920
  canvas.height = 1080
  const master = byId.get(deck.masterId)
  const context = canvas.getContext('2d')!
  const art = posterArt(deck.masterId, master?.faction)
  const loadSingle = (id: string) => {
    const appearance = appearanceFor(id, deck.alternateArtSelections?.[id] ?? '', alternateArts, byId)
    return loadImage(appearance.cardImageId, appearance.legacyUrl)
  }
  const [masterBitmap, ...otherBitmaps] = await Promise.all([
    loadSingle(deck.masterId),
    ...groups.map(group => loadImage(group.cardImageId, group.legacyUrl)),
    ...extraIds.map(loadSingle),
  ])
  const bitmaps = otherBitmaps.slice(0, groups.length)
  const extraBitmaps = otherBitmaps.slice(groups.length)
  try {
    const qr = publicUrl
      ? await QRCode.toDataURL(publicUrl, { errorCorrectionLevel: 'M', margin: 4, width: 162, color: { dark: '#050708', light: '#ffffff' } })
        .then(loadDataImage)
      : null
    const counts = new Map<string, number>()
    const variants = new Set<string>()
    for (const group of groups) {
      const type = byId.get(group.cardId)?.cardType || ''
      counts.set(type, (counts.get(type) ?? 0) + group.count)
      if (group.artId) variants.add(group.cardId)
    }
    const breakdown = [['legion', '军团'], ['artifact', '圣物'], ['tactic', '战术']]
      .filter(([type]) => counts.has(type))
      .map(([type, name]) => name + '  ' + counts.get(type)).join('     /     ')
    function posterCard(id: string, image: ImageBitmap | null) {
      const card = byId.get(id)
      const aspect = isHorizontalCardType(card?.cardType) ? 1752 / 1255 : 5 / 7
      return { name: card?.nameZh || id || '未选择主宰', image, aspect }
    }
    drawDeckPoster(context, {
      name: deck.name, master: posterCard(deck.masterId, masterBitmap), faction: master?.faction,
      mainCount: deckCountSummary(deck.cardIds, byId).label, distinct: new Set(deck.cardIds).size,
      morale: deck.moraleIds.length, breakdown, qr,
      groups: groups.map((group, i) => ({
        ...posterCard(group.cardId, bitmaps[i]), count: group.count,
        edition: variants.has(group.cardId) ? group.label : undefined,
      })),
      extras: extraIds.map((id, i) => posterCard(id, extraBitmaps[i])),
    }, await art)
  } finally {
    masterBitmap?.close()
    bitmaps.forEach(bitmap => bitmap?.close())
    extraBitmaps.forEach(bitmap => bitmap?.close())
  }
  return await new Promise<Blob>((resolve, reject) => canvas.toBlob(value => value ? resolve(value) : reject(new Error('牌库图生成失败')), 'image/png'))
}

export async function downloadDeckImage(deck: SavedL12Deck, catalog: DeckCard[], existingBlob?: Blob, options: DeckImageOptions = {}) {
  const blob = existingBlob || await createDeckImageBlob(deck, catalog, options)
  const anchor = document.createElement('a')
  anchor.href = URL.createObjectURL(blob)
  anchor.download = `${deck.name.replace(/[\\/:*?"<>|]/g, '_')}-牌库图.png`
  anchor.click()
  setTimeout(() => URL.revokeObjectURL(anchor.href), 1000)
}
