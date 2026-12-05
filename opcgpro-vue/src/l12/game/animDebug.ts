// Temporary diagnostic for the battle presentation layers. Enabled only with ?animdebug=1 so a
// production build never records this: it answers whether the revision/sequence gates ever
// advance while a real play happens.
export function animDebugEnabled() {
  if (typeof window === 'undefined') return false
  try { return new URLSearchParams(window.location.search).has('animdebug') } catch { return false }
}

export function recordAnimDebug(layer: 'state' | 'zone' | 'state-claim' | 'zone-claim', detail: Record<string, unknown>) {
  const target = window as unknown as { __l12anim?: Array<Record<string, unknown>> }
  target.__l12anim = target.__l12anim ?? []
  target.__l12anim.push({ layer, at: Date.now() % 1_000_000, ...detail })
  if (target.__l12anim.length > 200) target.__l12anim.splice(0, 100)
}
