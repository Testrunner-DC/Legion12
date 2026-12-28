import type { AlternateArt, GalleryPresentationCatalog } from './platformAlternateArtContracts'

function record(value: unknown): value is Record<string, unknown> {
  return !!value && typeof value === 'object' && !Array.isArray(value)
}

function optionalText(value: unknown) {
  return value == null || typeof value === 'string'
}

function named(value: unknown) {
  return record(value) && typeof value.name === 'string'
}

function metadata(value: unknown) {
  if (value == null) return true
  if (!record(value)) return false
  const traits = value.traits
  return [value.cardType, value.faction, value.profession].every(optionalText)
    && (value.isCounterTactic == null || typeof value.isCounterTactic === 'boolean')
    && [value.cost, value.troops, value.hp, value.disasterLevel, value.trialValue, value.deckLimit]
      .every(item => item == null || Number.isFinite(item))
    && (traits == null || (Array.isArray(traits) && traits.every(item => typeof item === 'string')))
}

// The archive maps product and rarity names and falls back to slicing the id.
// Check those paths before the shared cache can serve a malformed row again.
function validArt(value: unknown, overlay: boolean) {
  if (!record(value)) return false
  if (!overlay && (typeof value.id !== 'string' || !value.id.trim() || typeof value.displayName !== 'string')) return false
  if (value.kind !== 'gallery-card' && typeof value.baseCardId !== 'string'
    && !(overlay && typeof value.cardImageId === 'string')) return false
  return [value.artCode, value.imageUrl, value.thumbnailUrl, value.productName, value.cardImageId,
    value.effect, value.artist, value.collaboration, value.baseCardName].every(optionalText)
    && (value.active == null || typeof value.active === 'boolean')
    && (value.builtIn == null || typeof value.builtIn === 'boolean')
    && [value.products, value.rarities].every(items => items == null || (Array.isArray(items) && items.every(named)))
    && metadata(value.cardInformation)
}

export function publicArts(arts: AlternateArt[]) {
  if (!Array.isArray(arts) || !arts.every(art => validArt(art, false)))
    throw new Error('公开异画数据格式异常，请稍后重试')
  return arts
}

export function publicPresentation(catalog: GalleryPresentationCatalog) {
  if (!record(catalog) || !Array.isArray(catalog.regularCards) || !catalog.regularCards.every(art => validArt(art, true))
    || !Array.isArray(catalog.filterProducts) || !catalog.filterProducts.every(named))
    throw new Error('公开图鉴数据格式异常，请稍后重试')
  return catalog
}
