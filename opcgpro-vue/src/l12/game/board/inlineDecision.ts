import type { Prompt } from '../../types'

// Copy only the server-provided transaction identity. Callers own selection, eligibility and routing.
function promptBindingFields(prompt: Prompt) {
  return {
    activationId: prompt.activationId,
    sourceInstanceId: prompt.sourceInstanceId,
    sourceCardId: prompt.sourceCardId,
    step: prompt.step,
    createdRevision: prompt.createdRevision,
    controller: prompt.controller,
  }
}

export function withPromptBinding(p: Prompt, command: Record<string, unknown> = {}) {
  return {
    ...command,
    type: 'resolvePrompt',
    promptId: p.promptId,
    ...promptBindingFields(p),
  }
}
export function orderedAnswer(p: Prompt | null, order: readonly string[], destination: 'top' | 'bottom') {
  if (!p || !order.length || order.length !== p.validChoices.length
    || new Set(order).size !== p.validChoices.length
    || !order.every(id => p.validChoices.includes(id))
    || (destination === 'top' && p.data.placementMode !== 'all-top-bottom')) return
  return withPromptBinding(p, {
    topCardInstanceIds: destination === 'top' ? [...order] : [],
    bottomCardInstanceIds: destination === 'bottom' ? [...order] : [],
  })
}
export function decisionKey(prompt?: Prompt | null) {
  return prompt ? JSON.stringify([prompt.promptId, prompt.activationId, prompt.step,
    prompt.createdRevision, prompt.playerIndex, prompt.controller, prompt.sourceInstanceId,
    prompt.sourceCardId, prompt.kind, prompt.data?.choiceMode]) : ''
}

export function lockedIds(prompt: Prompt) {
  return prompt.data?.lockedChoices?.split('|').filter(Boolean) ?? []
}

function selectable(prompt: Prompt, id: string) {
  return id !== 'skip' && id !== 'cancel' && prompt.validChoices.includes(id)
}

// An update may remove choices without starting another step. Never infer
// which of several still-valid choices the player would prefer to give up.
export function reconcileSelection(prompt: Prompt | null, previous: string[]) {
  if (!prompt) return []
  return [...new Set([...lockedIds(prompt), ...previous])].filter(id => selectable(prompt, id))
}

// Earlier portions are server-confirmed. The current selection is only a preview.
export function damagePreview(prompt: Prompt | null, selected: readonly string[]) {
  const unit = Number(prompt?.data?.damagePerPortion)
  const portions = Number(prompt?.data?.portions)
  if (!prompt || !Number.isSafeInteger(unit) || unit <= 0 || !Number.isSafeInteger(portions) || portions <= 0) return null
  const ids = prompt.data.allocations?.split('|').filter(Boolean) ?? []
  ids.push(...selected.filter(id => selectable(prompt, id)))
  if (ids.length > portions) return null
  const byTarget = new Map<string, number>()
  for (const id of ids) byTarget.set(id, (byTarget.get(id) ?? 0) + unit)
  return { unit, byTarget, assigned: ids.length * unit, total: portions * unit, remaining: (portions - ids.length) * unit }
}

export function selectionReady(prompt: Prompt, ids: string[]) {
  return ids.length >= prompt.minChoose && ids.length <= prompt.maxChoose
    && new Set(ids).size === ids.length && ids.every(id => selectable(prompt, id))
    && lockedIds(prompt).every(id => ids.includes(id))
}

// Only relocate decisions that can be expressed entirely by the visible hand.
// hand-card(s) can mean reveal, deploy or return, so never infer discard from copy.
export function handDecision(prompt: Prompt | undefined, actor: number, visibleIds: string[]) {
  if (!prompt || prompt.playerIndex !== actor || prompt.autoClose || prompt.data?.selectionConstraint
    || !['discard', 'discard-cost', 'discard-or-decline', 'hand-card', 'hand-cards'].includes(prompt.kind)
    || (prompt.data?.choiceMode && prompt.data.choiceMode !== 'instant')
    || prompt.minChoose < 1 || prompt.maxChoose < prompt.minChoose) return null
  const choices = new Set(visibleIds)
  const alternate = prompt.kind === 'discard-or-decline' ? 'decline'
    : prompt.data?.allowCancel === 'true' && prompt.validChoices.includes('cancel') ? 'cancel'
    : prompt.validChoices.includes('skip') ? 'skip' : null
  const ids = prompt.validChoices.filter(id => id !== alternate)
  if ((alternate && !prompt.validChoices.includes(alternate)) || ids.some(id => !choices.has(id))
    || new Set(ids).size < prompt.minChoose || lockedIds(prompt).some(id => !ids.includes(id))) return null
  return { prompt, ids, alternate, discard: prompt.kind.startsWith('discard') }
}
