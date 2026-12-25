import type { GameState, Prompt } from '../types'
import { canShowCardFace } from './battlefieldTargetPresentation'

// displayCardIds puts legal cards first. Recover original positions from the
// recipient's graveyard without adding anything outside the prompt.
export function graveyardSelection(p: Prompt, game: GameState, ids: string[]) {
  if (p.kind !== 'grave-card' || p.data?.choiceMode || p.data?.placementMode || p.data?.previewCardId
    || p.data?.lockedChoices || p.autoClose || !ids.length || p.maxChoose < 1) return null
  const displayed = new Set(ids)
  const options = p.validChoices.filter(id => id !== 'skip' && id !== 'cancel')
  if (!options.length || options.some(id => !displayed.has(id))) return null
  const legal = new Set(options)
  const owners = game.players.map(player => {
    const cards = (player.graveyard ?? []).flatMap((card, index) => displayed.has(card.instanceId)
      ? [{ card, position: index + 1, legal: legal.has(card.instanceId) }] : [])
    return { playerIndex: player.playerIndex, cards }
  }).filter(owner => owner.cards.length)
  if (owners.length !== 1 || owners[0].cards.length !== displayed.size
    || owners[0].cards.some(({ card }) => !canShowCardFace(card)
      || p.data?.[card.instanceId + ':cardId'] === 'hidden-card')) return null
  const { cards, playerIndex } = owners[0]
  return { cards, title: playerIndex === p.playerIndex ? '我方墓地' : '对方墓地' }
}
export type GraveyardSelection = NonNullable<ReturnType<typeof graveyardSelection>>
