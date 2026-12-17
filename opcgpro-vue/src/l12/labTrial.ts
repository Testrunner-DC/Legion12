import type { SavedL12Deck } from './decks'

// One tab, one navigation. The URL contains no deck, identity or account token.
let pending: { key: string; owner: string; token: string; deck: SavedL12Deck; until: number } | undefined
export function stageLabTrial(owner: string, token: string, deck: SavedL12Deck) {
  const key = crypto.randomUUID()
  pending = { key, owner, token, deck, until: Date.now() + 60000 }
  setTimeout(() => { if (pending?.key === key) pending = undefined }, 60000)
  return key
}
export function takeLabTrial(key: string, owner: string, token: string) {
  const trial = pending
  pending = undefined
  if (!trial || trial.key !== key || !owner || !token || owner !== trial.owner || token !== trial.token
    || Date.now() >= trial.until) throw new Error('试配副本已失效，请返回概率实验室重新带入。')
  return trial.deck
}
export function makeLabTrial(source: SavedL12Deck, out: string, into: string, amount: number): SavedL12Deck {
  const cards = [...source.cardIds]
  if (!Number.isSafeInteger(amount) || amount < 0 || amount > cards.length || (amount && (!into || into === out)))
    throw new Error('试配数量无效')
  for (let i = 0; i < amount; i++) {
    const index = cards.lastIndexOf(out)
    if (index < 0) throw new Error('牌库已变化，请重新试配')
    cards[index] = into
  }
  // Use original artwork so old entitlements and per-copy choices cannot
  // leak into a replacement. Keep only the sections required for play.
  return {
    name: '概率实验室试配', masterId: source.masterId, cardIds: cards,
    moraleIds: [...source.moraleIds], specialIds: [...source.specialIds], updatedAt: new Date().toISOString(),
  }
}
