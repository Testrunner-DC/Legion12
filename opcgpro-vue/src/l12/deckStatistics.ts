/** Main-deck copies, including cards exempt from construction count; missing cost is not zero. */
export function buildDeckCostStatistics(entries: readonly { card: { cost?: number | null }; count: number }[]) {
  const curve = Array<number>(9).fill(0)
  let unknown = 0
  for (const { card, count } of entries) {
    const cost = card.cost
    if (typeof cost !== 'number' || !Number.isFinite(cost) || !Number.isInteger(cost) || cost < 0) {
      unknown += count
      continue
    }
    curve[Math.min(8, cost)]! += count
  }
  return { curve, unknown }
}

// No replacement. When all six miss, discarded cards stay at the bottom
// until the replacement draw is complete.
export function openingProbabilities(total: number, a: number, b: number, band: number, redraw: number) {
  if (![total, a, b, band, redraw].every(n => Number.isSafeInteger(n) && n >= 0)
    || total < 6 || a + b > total || band > total || redraw > Math.min(6, total - 6)) return null
  function miss(copies: number, draws = 6) {
    if (total - copies < draws) return 0
    let chance = 1
    for (let i = 0; i < draws; i++) chance *= (total - copies - i) / (total - i)
    return chance
  }
  return {
    a: 1 - miss(a), b: 1 - miss(b), band: 1 - miss(band),
    both: Math.max(0, 1 - miss(a) - miss(b) + miss(a + b)),
    redraw: 1 - miss(a, 6 + redraw),
  }
}