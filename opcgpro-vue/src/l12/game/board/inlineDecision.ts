import type { Prompt } from '../../types'

export function decisionKey(prompt?: Prompt | null) {
  return prompt ? JSON.stringify([prompt.promptId, prompt.activationId, prompt.step,
    prompt.createdRevision, prompt.playerIndex, prompt.kind, prompt.data?.choiceMode]) : ''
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
  return { byTarget, assigned: ids.length * unit, total: portions * unit, remaining: (portions - ids.length) * unit }
}

export function selectionReady(prompt: Prompt, ids: string[]) {
  return ids.length >= prompt.minChoose && ids.length <= prompt.maxChoose
    && new Set(ids).size === ids.length && ids.every(id => selectable(prompt, id))
    && lockedIds(prompt).every(id => ids.includes(id))
}
