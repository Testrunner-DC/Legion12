import type { DeckCard } from './decks'

// The archive supplies the printed number of the visible edition.
export function matchesCardLookup(card: DeckCard, keyword: string, number = card.number) {
  const term = keyword.trim().toLocaleLowerCase('zh-CN')
  return !term || [card.nameZh, number, card.product, ...(card.products ?? []), card.rarity,
    card.profession, ...(card.traits ?? []), card.effect]
    .some(value => value?.toLocaleLowerCase('zh-CN').includes(term))
}
