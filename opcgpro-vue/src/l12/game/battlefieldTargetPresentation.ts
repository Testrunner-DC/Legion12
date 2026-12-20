import type { Card, GameState } from '../types'

// Only the recipient projection grants a covered identity. Neither the board
// side, an old art URL nor a client's role can grant access.
export function canShowCardFace(card: Pick<Card, 'cardId' | 'hidden' | 'identityKnown'> | null | undefined) {
  return Boolean(card?.cardId && card.cardId !== 'hidden-card' && card.cardId !== 'hidden-trial'
    && (!card.hidden || card.identityKnown === true))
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

export function battlefieldSlotLabel(side: BattlefieldRelativeSide, row: number, slot: number) {
  const column = ['左格', '中格', '右格'][slot]
  if ((row !== 0 && row !== 1) || !column) return ''
  return `${side === 'self' ? '我方' : '对方'}${row === 0 ? '前排' : '后排'}${column}`
}

export function findBattlefieldTarget(game: Pick<GameState, 'players'>, viewerPlayerIndex: number, instanceId: string) {
  for (const player of game.players) {
    for (let row = 0; row < player.field.length; row += 1) {
      for (let slot = 0; slot < player.field[row].length; slot += 1) {
        const card = player.field[row][slot]
        if (!card || card.instanceId !== instanceId) continue
        const relativeSide: BattlefieldRelativeSide = player.playerIndex === viewerPlayerIndex ? 'self' : 'opponent'
        return {
          card,
          playerIndex: player.playerIndex,
          row,
          slot,
          relativeSide,
          label: battlefieldSlotLabel(relativeSide, row, slot),
        } satisfies BattlefieldTargetLocation
      }
    }
  }
  return null
}

export function battlefieldTargetIds(game: Pick<GameState, 'players'>, candidateIds: Iterable<string>) {
  const candidates = new Set(candidateIds)
  return game.players.flatMap(player => player.field.flat())
    .filter((card): card is Card => Boolean(card?.instanceId && candidates.has(card.instanceId)))
    .map(card => card.instanceId)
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
    ?.replace(/\s*·\s*(?:我方|对方)(?:前排|后排)(?:第[123]格|[左中右]格)$/, '')
    .replace(/（(?:我方|对方)?(?:前排|后排)(?:第[123]格|[左中右]格)）$/, '')
  if (!identity || identity.includes(location.label)) return identity || location.label
  return `${identity} · ${location.label}`
}
