import type { PlayerView, Prompt } from '../../types'
import { lockedIds } from './inlineDecision'

type Resource = PlayerView['morale'][number]

export function temporaryMoraleCount(player: PlayerView) {
  return Math.max(0, Math.floor(player.temporaryMorale ?? 0))
}

export function activeMoraleCount(player: PlayerView) {
  return player.morale.filter(card => !card.tapped).length + temporaryMoraleCount(player)
}

// One order for the battlefield and the large touch targets below it.
export function orderedMorale(player: PlayerView, choices?: string[]) {
  const olympus = player.faction === 'olympus'
  const resources = player.morale.map((resource, originalIndex) => ({ resource, originalIndex }))
  const payable = (resource: Resource) => choices?.includes(resource.instanceId) ? 1 : 0
  const rank = ({ isGodPower, tapped }: Resource) => olympus
    ? (isGodPower ? (tapped ? 2 : 0) : (tapped ? 3 : 1))
    : (tapped ? 1 : 0)
  resources.sort((left, right) => payable(right.resource) - payable(left.resource)
    || rank(left.resource) - rank(right.resource)
    || left.originalIndex - right.originalIndex)
  return resources.map(({ resource }) => resource)
}

export function resetLockLabel(card: Resource, round: number) {
  if (card.cannotUntapAtNextReset) return '下个重置阶段无法转为活跃'
  const lockedUntilRound = card.cannotUntapUntilRound ?? 0
  return lockedUntilRound > 0 && lockedUntilRound >= round ? '重置阶段无法转为活跃' : null
}

export function moraleState(card: Resource) {
  if (card.isGodPower) return card.tapped ? 'rested-god-power' : 'active-god-power'
  return card.tapped ? 'rested-morale' : 'active-morale'
}
export function isBlackLotusMorale(card: Resource) {
  return card.resourceType === 'black-lotus'
}
export function moraleResourceLabel(card: Resource, round: number) {
  const state = moraleState(card)
  const labels: Record<string, string> = {
    'active-morale': '活跃士气',
    'rested-morale': '休整士气',
    'active-god-power': '活跃神力',
    'rested-god-power': '休整神力',
  }
  const label = isBlackLotusMorale(card) ? `黑色莲花（${card.tapped ? '休整' : '活跃'}）` : labels[state]
  const lockLabel = resetLockLabel(card, round)
  return lockLabel ? `${label}；${lockLabel}` : label
}
// The caller has already matched a complete, known narrative using moraleDecisionCopy.
// Never infer the action, cost or eligible cards from card names or the local count.
export function plainMoraleDecision(prompt: Prompt, player: PlayerView) {
  const returning = prompt.kind === 'resource-return'
  if ((!returning && prompt.kind !== 'resource-payment') || prompt.playerIndex !== player.playerIndex
    || prompt.autoClose || prompt.data?.selectionConstraint || prompt.presentation?.paymentStatus === 'paid'
    || (prompt.data?.choiceMode && prompt.data.choiceMode !== prompt.kind)
    || prompt.minChoose < 1 || prompt.minChoose !== prompt.maxChoose) return
  const ids = prompt.validChoices.filter(id => id !== 'cancel' && id !== 'skip')
  if (ids.length < prompt.maxChoose || new Set(ids).size !== ids.length
    || prompt.validChoices.length - ids.length > 1
    || lockedIds(prompt).some(id => !ids.includes(id))) return
  const ordinary = (kind?: string) => !kind || ['morale','active-morale','rested-morale'].includes(kind)
  const choices = orderedMorale(player, ids).filter(card => ids.includes(card.instanceId))
  if (choices.length !== ids.length || choices.some(card => card.isGodPower || !ordinary(card.resourceType)
    || !ordinary(prompt.data?.[card.instanceId + ':resourceType']))) return
  return {
    returning, choices,
    remaining: returning ? player.morale.length - prompt.maxChoose : undefined,
    alternate: prompt.validChoices.find(id => id === 'cancel' || id === 'skip'),
  }
}
