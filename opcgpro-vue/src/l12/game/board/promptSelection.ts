// Local draft only. Immediate decisions, prompt identity and sending stay in the overlay.
export function validChoicesInOrder(values: readonly string[], legal: readonly string[]) {
  const valid = new Set(legal)
  return [...new Set(values.filter(id => valid.has(id)))]
}

export function toggleDraft(values: readonly string[], legal: readonly string[], max: number,
  id: string, isDecline: (id: string) => boolean) {
  const current = validChoicesInOrder(values, legal)
  if (!legal.includes(id)) return current
  if (current.includes(id)) return current.filter(choice => choice !== id)
  if (isDecline(id) || max === 1) return [id]
  const kept = current.filter(choice => !isDecline(choice))
  if (kept.length < max) kept.push(id)
  return kept
}
