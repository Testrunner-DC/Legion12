import type { GameState, TutorialProjection } from '../types'

export const checkpoints = [
  ['response-artifact', '初始局面'],
  ['response-search-pick', '检索选牌'],
  ['response-end-turn', '盖牌完成'],
  ['response-defend', '选择防御'],
  ['response-choose', '受伤后响应'],
  ['response-return', '返还士气'],
  ['response-position', '选择站位'],
  ['completed', '登场完成'],
] as const

export function checkpointName(step: string) {
  const index = checkpoints.findIndex(([id]) => id === step)
  return index < 0 ? '' : 'CP0' + (index + 1) + ' · ' + checkpoints[index][1]
}

// Only the learner's live projection supplies instance IDs, costs and legal choices.
export function nextCommand(t: TutorialProjection, game: GameState): Record<string, unknown> | null {
  const focus = t.focus
  const own = game.players[game.you]
  if (!own || !focus || t.lessonId !== 'response' || t.recipeId !== 'public-response-v1'
    || t.version !== 2 || t.status !== 'active') return null
  const prompts = game.prompts ?? []
  if (!prompts.length) {
    if (t.stepId === 'response-artifact' && focus.artifactInstanceId && own.relic?.instanceId === focus.artifactInstanceId)
      return { type: 'activateAbility', cardInstanceId: focus.artifactInstanceId, ability: 'artifactSearch' }
    if (t.stepId === 'response-cover') {
      const card = own.hand?.find(c => c.instanceId === focus.counterInstanceId)
      const cost = card?.currentCost
      if (!card || cost == null || !Number.isInteger(cost) || cost < 0 || own.field[1]?.[2] !== null) return null
      const payment = own.morale.filter(m => !m.tapped).slice(0, cost)
      if (payment.length !== cost) return null
      return { type: 'playCard', cardInstanceId: card.instanceId, row: 1, slot: 2,
        cardInstanceIds: payment.map(m => m.instanceId) }
    }
    if (t.stepId === 'response-end-turn') return { type: 'endTurn' }
    if (t.stepId === 'response-defend' && game.pendingDefense?.stage === 'DefenseChoice')
      return { type: 'resolveDefense', cardInstanceIds: [] }
    return null
  }
  const prompt = prompts[0]
  if (prompts.length !== 1 || !prompt.promptId || prompt.playerIndex !== game.you) return null
  const { promptId, activationId, sourceInstanceId, sourceCardId, step, createdRevision, controller, validChoices } = prompt
  const command = { type: 'resolvePrompt', promptId, activationId, sourceInstanceId, sourceCardId,
    step, createdRevision, controller }
  let choice: string | null | undefined
  switch (t.stepId) {
    case 'response-search-cost': choice = focus.costCardInstanceId; break
    case 'response-search-pick':
    case 'response-summon': choice = focus.legionInstanceId; break
    case 'response-search-order':
      return { ...command, topCardInstanceIds: [...validChoices], bottomCardInstanceIds: [] }
    case 'response-pass': if (validChoices.length === 1) choice = 'pass'; break
    case 'response-choose': choice = 'mode:use'; break
    case 'response-return':
      choice = validChoices.find(id => own.morale.some(m => m.instanceId === id && !m.tapped))
      break
    case 'response-position': choice = '0:0'; break
  }
  return choice && validChoices.includes(choice) ? { ...command, cardInstanceIds: [choice] } : null
}
