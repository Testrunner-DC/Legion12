import type { ActionEvent, Card } from '../types'
import { failedCounterSlotText } from './effectResultPresentation.ts'

// Fast/off playback still uses the player's animation scale. Keep short receipts brief.
export function continuationReadingMs(text: string) {
  const count = Array.from(text.replace(/\s/g, '')).length
  return Math.min(3000, Math.max(900, 360 + 64 * count))
}

// Only shorten the animation. The log keeps each payment and the declared return order.
export function compactRevealReceipt(event: ActionEvent, source: Card | undefined, events: readonly ActionEvent[]) {
  if (event.effectResultStatus === 'failed') return failedCounterSlotText(event, source, events)
  if (event.type !== 'effect-result' || event.effectResultStatus !== 'resolved'
    || !source?.instanceId || source.hidden || source.instanceId !== event.playerLogSemantic?.sourceInstanceId
    || event.cards?.[0]?.instanceId !== source.instanceId || event.cards[0].hidden) return
  if (source.cardId === 'S02-05D1' && event.effectAbilityId === 'S02-05D1:ability:active:f160e84288ecb28c')
    return '本回合，我方下次奥林匹斯军团晋升免付神力。'

  if (source.cardId !== 'S01-0305' || event.playerLogTiming !== 'death' || event.causeSequence == null) return
  const payment = event.playerLogSemantic.outcomeLabel ?? ''
  const selfDamage = /^已支付费用：对我方主宰造成(\d+)点伤害$/u.exec(payment.split('；')[0] ?? '')
  const paidCards = payment.split('；').slice(1)
  if (!selfDamage || !paidCards.length || !paidCards.every(line => /^将墓地中的〈.+〉置于牌库底部$/u.test(line))) return
  const facts = events.filter(e => e.playerIndex === event.playerIndex && e.causeSequence === event.causeSequence
    && e.sequence < event.sequence)
  const count = facts.filter(e => e.type === 'return' && e.playerLibraryReturn?.libraryOwner === event.playerIndex)
    .reduce((n, e) => n + (e.playerLibraryReturn?.bottomCount ?? 0), 0)
  // An entity may count as multiple cards for payment. Never infer four actual moves from the printed cost.
  if (count !== paidCards.length) return
  const placed = facts.find(e => e.type === 'put' && event.playerPresentationFactSequences?.includes(e.sequence)
    && e.cards?.[0]?.instanceId === source.instanceId && !e.cards[0].hidden)
  const entry = placed?.cards?.[0]
  const paid = `我方主宰自伤${selfDamage[1]}点，墓地${count}张牌返回牌库底。`
  return entry ? paid + `勇士比约恩${entry.tapped ? '休整' : ''}登场。` : paid
}
