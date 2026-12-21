function shuffle(cardIds: readonly string[], random: () => number) {
  const pool = [...cardIds]
  for (let index = pool.length - 1; index > 0; index -= 1) {
    const swapWith = Math.floor(Math.max(0, Math.min(0.999999999, random())) * (index + 1))
    ;[pool[index], pool[swapWith]] = [pool[swapWith], pool[index]]
  }
  return pool
}

export function samplePublicDeckOpeningHand(cardIds: readonly string[], random = Math.random, size = 6) {
  const pool = shuffle(cardIds, random)
  return pool.slice(0, Math.min(Math.max(0, size), pool.length))
}

// Keep the identity of each physical copy, including its alternate art, through the redraw.
export type OpeningCopy = { key: string; card: { id: string } }
export type Deal = { hand: string[]; library: string[]; relic?: string; fixed?: string; exchanged: boolean }

export function dealOpeningHand(copies: readonly OpeningCopy[], master: string,
  ring: boolean, hammer: boolean, random = Math.random): Deal {
  const remaining = [...copies]
  const take = (id: string) => {
    const index = remaining.findIndex(copy => copy.card.id === id)
    return index < 0 ? undefined : remaining.splice(index, 1)[0]!.key
  }
  const relic = ring ? take('S02-0305') : undefined
  const fixed = hammer && master === 'S02-03M1' ? take('S02-0301') : undefined
  const library = shuffle(remaining.map(copy => copy.key), random)
  const hand = fixed ? [fixed] : []
  const need = (relic ? 4 : 6) - hand.length
  if (library.length < need) return { hand: [], library: copies.map(copy => copy.key), exchanged: false }
  hand.push(...library.splice(0, need))
  return { library, hand, relic, fixed, exchanged: false }
}

export function exchangeOpeningHand(deal: Deal, indexes: number[], random = Math.random): Deal {
  const chosen = new Set(indexes)
  if (deal.exchanged || !deal.hand.length || indexes.length > deal.library.length ||
    indexes.length !== chosen.size || indexes.some(i => !Number.isInteger(i) || i < 0 || i >= deal.hand.length))
    throw Error('调度选择无效')
  const library = [...deal.library, ...deal.hand.filter((_, i) => chosen.has(i))]
  const hand = [...deal.hand.filter((_, i) => !chosen.has(i)), ...library.splice(0, chosen.size)]
  return { ...deal, hand, library: shuffle(library, random), exchanged: true }
}
