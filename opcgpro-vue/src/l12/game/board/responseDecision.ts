import type { GameState, Prompt } from '../../types'
import { canShowCardFace } from '../battlefieldTargetPresentation'
import { responseTargetGroups } from '../promptPlayerCopy'

const timings: Record<string,string> = {
  enter:'登场效果', 'promotion-enter':'晋升登场', attack:'进攻时', 'after-attack':'进攻后',
  death:'阵亡时', leave:'离场时', play:'战术效果', active:'主动效果', 'turn-start':'回合开始',
  'response-negate':'无效响应', reaction:'反击', 's2-reaction':'反击', disaster:'天灾效果',
}

export function publicResponseTiming(trigger: string) {
  return Object.prototype.hasOwnProperty.call(timings, trigger) ? timings[trigger] : undefined
}

// A pass-only window still needs an explicit decision. Use only the recipient's
// public stack and exact face-up source, never another seat's response options.
export function passResponse(game: GameState, p: Prompt) {
  if (p.kind !== 'response' || p.data?.choiceMode !== 'instant' || p.minChoose !== 1 || p.maxChoose !== 1
    || p.validChoices.length !== 1 || p.validChoices[0] !== 'pass' || p.data['disabledChoice:pass']) return
  const top = game.effectStack?.at(-1)
  if (!top?.stackItemId) return
  const source = game.players[top.controller]?.field.flat().find(card => card && !card.hidden
    && card.instanceId === top.sourceInstanceId && card.cardId === top.sourceCardId && canShowCardFace(card))
  return { name:source?.name, timing:publicResponseTiming(top.trigger) || '当前效果' }
}

// Only route choices which can be matched in full to this recipient's projection.
// The server, not the stack order, determines which effect a card can answer.
export function responseDecision(game: GameState, p: Prompt, selected?: string) {
  const stack = game.effectStack ?? []
  const targeting = p.kind === 'response-target'
  if (!stack.length || p.autoClose || p.minChoose !== 1 || p.maxChoose !== 1
    || (!targeting && (p.kind !== 'response' || p.data?.choiceMode !== 'instant'))) return
  const exit = targeting ? 'cancel' : 'pass'
  const ids = p.validChoices.filter(id => id !== exit)
  if (!ids.length || !p.validChoices.includes(exit) || p.validChoices.some(id => p.data?.['disabledChoice:' + id])) return
  const player = game.players[p.playerIndex]
  if (!player) return
  const field = player.field.flat()
  const cards = (targeting ? [p.data?.responseId] : ids).flatMap(id => {
    const card = [...field,...(player.hand ?? [])].find(c => c && c.instanceId === id)
    if (!card || !canShowCardFace(card) || p.data?.[id + ':cardId'] === 'hidden-card') return []
    return [{card, zone:field.includes(card) ? card.hidden ? '覆盖' : '战场' : '手牌'}]
  })
  if (cards.length !== (targeting ? 1 : ids.length)) return
  const groups = responseTargetGroups(p,stack)
  const layers = stack.flatMap((item,index) => {
    const id = item.stackItemId
    if (targeting && !ids.includes(id)) return []
    const timing = publicResponseTiming(item.trigger) ?? (/^[\u4e00-\u9fff]+$/.test(item.trigger) ? item.trigger : '效果')
    const face = game.players.flatMap(owner => owner.field.flat())
      .find(c => c && !c.hidden && c.instanceId === item.sourceInstanceId && c.cardId === item.sourceCardId && canShowCardFace(c))
    return [{id, face, number:index+1, side:item.controller === p.playerIndex ? '我方' : '对方',
      name:item.sourceName || '效果', timing, negated:item.negated,
      targets:groups.find(group => group.id === id)?.labels.join('、'),
      cost:p.data?.[id + ':responsePaidCostSummary'] || (index === stack.length-1 ? p.data?.responsePaidCostSummary : '')}]
  }).reverse()
  if (targeting && layers.length !== ids.length) return
  const active = cards.find(c => c.card.instanceId === selected) ?? cards[0]
  const layer = layers.find(row => row.id === selected)
  const source = (targeting ? layer : layers[0])?.face?.instanceId
  return { cards, card:active.card, layers, targeting, exit, source,
    choice:targeting ? layer?.id : active.card.instanceId }
}
export type ResponseDecision = NonNullable<ReturnType<typeof responseDecision>>
