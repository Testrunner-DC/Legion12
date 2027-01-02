import type { PlayerView, Prompt } from '../../types'
import { lockedIds } from './inlineDecision'

type AttackTarget = { type: 'master' } | { type: 'legion'; instanceId: string }

// Use the server's current legal targets. Do not recompute attack range here.
export function attackOrder(attacker: string | null, legal: readonly string[], target: AttackTarget) {
  const id = target.type === 'master' ? 'master' : target.instanceId
  return attacker && legal.includes(id) ? { cardInstanceId: attacker, target } : null
}

// Compare visible board values only. A declaration may open further attack and response timings.
export function previewAttack(me: PlayerView, opponent: PlayerView, attacker: string | null,
  legal: readonly string[], target: string | null, variant: boolean, masterDamage?: Record<string, number>) {
  if (!attacker || !target || !legal.includes(target)) return null
  const source = me.field.flat().find(card => card?.instanceId === attacker)
  if (!source || source.hidden || source.identityKnown === false) return null
  if (target === 'master') {
    const damage = masterDamage?.[attacker]
    const hp = opponent.master.hp
    if (damage == null || !Number.isSafeInteger(damage) || damage < 0) return null
    return { kind: 'master' as const, damage, hp,
      after: !variant && Number.isSafeInteger(hp) ? Math.max(0, hp - damage) : null }
  }
  const defender = opponent.field.flat().find(card => card?.instanceId === target)
  if (!defender || defender.hidden || defender.identityKnown === false
    || !Number.isFinite(source.troops) || !Number.isFinite(defender.troops)) return null
  return { kind: 'legion' as const, attack: source.troops, defense: defender.troops,
    difference: source.troops - defender.troops }
}

export function supportCandidates(field: PlayerView['field'], targetId?: string) {
  const result: string[] = []
  for (let slot = 0; slot < field[0].length; slot++) {
    const target = field[0][slot]
    if (!target || target.instanceId !== targetId) continue
    field[1].forEach((support, supportSlot) => {
      if (!support || support.cannotSupport) return
      const hasCooperativeSupport = support.activeKeywords?.includes('协防')
      if (supportSlot === slot || hasCooperativeSupport) result.push(support.instanceId)
    })
  }
  return result
}

export function selectTargetId(prompt: Prompt, selected: string[], id: string) {
  const locked = lockedIds(prompt)
  if (locked.includes(id)) return selected
  const index = selected.indexOf(id)
  if (index >= 0) selected.splice(index, 1)
  else if (prompt.maxChoose === 1 && !locked.length) return [id]
  else if (selected.length < prompt.maxChoose) selected.push(id)
  return selected
}
