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

export function selectionReady(prompt: Prompt, ids: string[]) {
  return ids.length >= prompt.minChoose && ids.length <= prompt.maxChoose
    && new Set(ids).size === ids.length && ids.every(id => selectable(prompt, id))
    && lockedIds(prompt).every(id => ids.includes(id))
}
