import type { Card, GameState } from '../types'

// Only the recipient projection grants a covered identity. Neither the board
// side, an old art URL nor a client's role can grant access.
export function canShowCardFace(card: Pick<Card, 'cardId' | 'hidden' | 'identityKnown'> | null | undefined) {
  return Boolean(card?.cardId && card.cardId !== 'hidden-card' && card.cardId !== 'hidden-trial'
    && (!card.hidden || card.identityKnown === true))
}

// Focus can survive a projection change. Resolve physical cards again even if
// they moved between zones or the new projection omits their identity.
function projectedCard(players: GameState['players'], id: string): Card | undefined {
  if (!id) return
  function find(cards?: (Card | null | undefined)[]): Card | undefined {
    if (!cards) return
    for (const card of cards) {
      if (card?.instanceId === id) return card
      if (card?.attachedCards?.length) {
        const attached = find(card.attachedCards)
        if (attached) return attached
      }
    }
  }
  for (const player of players) {
    for (const row of player.field) {
      const match = find(row)
      if (match) return match
    }
    const special = player.specialZones
    const match = find(special?.trials) ?? find([player.relic, player.libraryTop]) ?? find(player.extraRelics)
      ?? find(player.hand) ?? find(player.resolving) ?? find(player.graveyard)
      ?? find(special?.godPower) ?? find(special?.canopicProgress) ?? find(special?.canopicTrack)
    if (match) return match
  }
}

export function createInspectorResolver() {
  // Synthetic summaries (e.g. a master or a prompt) have no physical zone.
  // Never take that fallback for a card we previously resolved on this board.
  const previouslyProjected = new WeakSet<Card>()
  return (players: GameState['players'], focus: Card | null) => {
    if (!focus || !canShowCardFace(focus)) return null
    const current = projectedCard(players, focus.instanceId)
    if (!current) return previouslyProjected.has(focus) ? null : focus
    previouslyProjected.add(focus)
    return canShowCardFace(current) ? current : null
  }
}

export type BattlefieldRelativeSide = 'self' | 'opponent'

export interface BattlefieldTargetLocation {
  card: Card
  playerIndex: number
  row: number
  slot: number
  relativeSide: BattlefieldRelativeSide
  label: string
}

export function battlefieldSlotLabel(side: BattlefieldRelativeSide, row: number, slot: number, width = 3) {
  const column = (width === 4 ? ['左格', '左中格', '右中格', '右格'] : ['左格', '中格', '右格'])[slot]
  if ((row !== 0 && row !== 1) || !column) return ''
  return `${side === 'self' ? '我方' : '对方'}${row === 0 ? '前排' : '后排'}${column}`
}

export function findBattlefieldTarget(game: Pick<GameState, 'players' | 'variant'>, viewerPlayerIndex: number, instanceId: string) {
  for (const player of game.players) {
    for (let row = 0; row < player.field.length; row += 1) {
      for (let slot = 0; slot < player.field[row].length; slot += 1) {
        const card = player.field[row][slot]
        if (!card || card.instanceId !== instanceId) continue
        const sameTeam = game.variant ? game.variant.seats[player.playerIndex] === game.variant.seats[viewerPlayerIndex]
          : player.playerIndex === viewerPlayerIndex
        const relativeSide: BattlefieldRelativeSide = sameTeam ? 'self' : 'opponent'
        return {
          card,
          playerIndex: player.playerIndex,
          row,
          slot,
          relativeSide,
          label: battlefieldSlotLabel(relativeSide, row, slot, player.field[row].length),
        } satisfies BattlefieldTargetLocation
      }
    }
  }
  return null
}

export function battlefieldTargetIds(game: Pick<GameState, 'players'>, candidateIds: Iterable<string>) {
  const candidates = new Set(candidateIds)
  return [...new Set(game.players.flatMap(player => player.field.flat())
    .filter((card): card is Card => Boolean(card?.instanceId && candidates.has(card.instanceId)))
    .map(card => card.instanceId))]
}

export function battlefieldTargetLabel(
  game: Pick<GameState, 'players'>,
  viewerPlayerIndex: number,
  instanceId: string,
  visibleLabel?: string | null,
) {
  const location = findBattlefieldTarget(game, viewerPlayerIndex, instanceId)
  if (!location) return visibleLabel?.trim() || ''
  if (!canShowCardFace(location.card)) return location.label
  // Saved prompt labels may carry an earlier location. The visible field decides the present one.
  const identity = (visibleLabel?.trim() || location.card.name?.trim())
    ?.replace(/\s*·\s*(?:我方|对方)(?:前排|后排)(?:第[1234]格|[左右]中格|[左中右]格)$/, '')
    .replace(/（(?:我方|对方)?(?:前排|后排)(?:第[1234]格|[左右]中格|[左中右]格)）$/, '')
  if (!identity || identity.includes(location.label)) return identity || location.label
  return `${identity} · ${location.label}`
}
