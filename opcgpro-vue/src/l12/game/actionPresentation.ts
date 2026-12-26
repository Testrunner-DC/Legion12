import type { ActionEvent } from '../types'
import { canShowCardFace } from './battlefieldTargetPresentation.ts'

export type ActionPresentationKind = 'turn-start' | 'main-phase' | 'turn-end' | 'cavalry-move'

export interface ActionPresentation {
  sequence: number
  kind: ActionPresentationKind
  playerIndex?: number
  label: string
  text: string
}

const genericLabels: Record<ActionPresentationKind, string> = {
  'turn-start': '回合开始',
  'main-phase': '主要阶段',
  'turn-end': '回合结束',
  'cavalry-move': '骑兵位移',
}

function cavalryResult(event: ActionEvent) {
  const facts = event.playerBattlefieldMovement?.facts
  const fact = facts?.length === 1 ? facts[0] : null
  const card = fact?.instanceId && event.cards?.find(c => c.instanceId === fact.instanceId)
  if (!fact || !card || card.hidden || !canShowCardFace(card) || !card.name
    || (fact.fromRow !== 0 && fact.fromRow !== 1) || (fact.toRow !== 0 && fact.toRow !== 1))
    return '已位移'
  const rows = ['前排', '后排']
  const direction = fact.fromRow === fact.toRow ? rows[fact.toRow] + '内位移'
    : rows[fact.fromRow] + ' → ' + rows[fact.toRow]
  return card.name + ' · ' + direction
}

/**
 * Converts the server-projected event into a presentation-safe action.
 * Hidden card identity is deliberately never read for draws. The server event
 * sequence remains the only ordering and de-duplication key.
 */
export function actionPresentationFromEvent(event: ActionEvent): ActionPresentation | null {
  const kind: ActionPresentationKind | null = event.type === 'turn-start'
    ? 'turn-start'
    : event.type === 'phase' && event.text === '进入主要阶段'
      ? 'main-phase'
      : event.type === 'phase' && event.text === '执行结束阶段'
        ? 'turn-end'
        : event.type === 'move' && Boolean(event.effectSceneId)
          ? 'cavalry-move'
        : null
  if (!kind) return null
  return {
    sequence: event.sequence,
    kind,
    playerIndex: event.playerIndex,
    label: genericLabels[kind],
    text: kind === 'cavalry-move' ? cavalryResult(event) : event.effectText?.trim() || event.text,
  }
}

export const actionPresentationDurations: Record<ActionPresentationKind, number> = {
  'turn-start': 780,
  'main-phase': 680,
  'turn-end': 680,
  'cavalry-move': 760,
}
