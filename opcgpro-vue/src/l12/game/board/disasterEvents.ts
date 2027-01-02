import type { ActionEvent } from '../../types'

// The server publishes either an explicit reveal or a trigger scene after
// disaster-trigger-source. Only the movement lane needs the missing reveal.
// Keep the trigger intact in the effect lane, ordered after its source.
export function disasterMovementEvent(event: ActionEvent, batch: readonly ActionEvent[]): ActionEvent {
  if (event.type !== 'disaster-trigger-source') return event
  const card = event.cards?.[0]
  if (!card?.instanceId || card.hidden || card.cardType !== 'destruction') return event
  const related = batch.filter(item => item.cards?.[0]?.instanceId === card.instanceId)
  if (related.some(isDisasterRevealEvent) || !related.some(item => item.type === 'effect-trigger'
    && item.sequence > event.sequence && item.playerIndex == null && !item.cards?.[0]?.hidden)) return event
  return { ...event, type: 'disaster-reveal', cards: [card] }
}

// Never fold a subsequent effect into a caption that precedes the flip.
export function startsDisasterEffect(event: ActionEvent) {
  return event.type === 'effect-trigger' && event.cards?.[0]?.cardType === 'destruction'
}

export function isDisasterRevealEvent(event: { type: string }) { return event.type === 'disaster-reveal' }
