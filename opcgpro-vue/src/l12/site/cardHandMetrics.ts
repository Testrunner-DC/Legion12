import type { AdminCardAnalyticsItem as Item } from '../platform'

// Refuse an older server's two-group counts during a mixed-version rollout.
export function hasHandGroups(item: Item) {
  const { sampleSize, handCoverageSamples, gihSamples, gnsSamples, unknownHandSamples, notStartedSamples } = item
  return [gihSamples, gnsSamples, unknownHandSamples, notStartedSamples].every(n => Number.isSafeInteger(n) && n >= 0)
    && handCoverageSamples === gihSamples + gnsSamples
    && handCoverageSamples + unknownHandSamples + notStartedSamples === sampleSize
}

export function handCoverage(item: Item) {
  return hasHandGroups(item) && item.sampleSize > 0
    ? ((item.handCoverageSamples / item.sampleSize) * 100).toFixed(1) + '%' : '—'
}

export function queryMinimum(value: number) {
  return Number.isFinite(value) ? Math.max(1, Math.min(1000, Math.trunc(value))) : 1
}

export function directionMinimum(minimum = 1) {
  return Math.max(30, queryMinimum(minimum))
}

export function sampledRate(rate: number | null | undefined, samples: number | undefined, minimum = 1) {
  return samples != null && Number.isSafeInteger(samples) && samples >= directionMinimum(minimum)
    && typeof rate === 'number' && Number.isFinite(rate) && rate >= 0 && rate <= 1
    ? (rate * 100).toFixed(1) + '%' : '—'
}

export function handRate(item: Item, group: 'gih' | 'gns', minimum = 1) {
  const n = group === 'gih' ? item.gihSamples : item.gnsSamples
  const rate = group === 'gih' ? item.gihWinRate : item.gnsWinRate
  return hasHandGroups(item) ? sampledRate(rate, n, minimum) : '—'
}

export function canCompareHand(item: Item, minimum = 1) {
  const threshold = directionMinimum(minimum)
  return hasHandGroups(item) && item.gihSamples >= threshold && item.gnsSamples >= threshold
    && Number.isFinite(item.gihWinRate) && Number.isFinite(item.gnsWinRate)
    && Number.isFinite(item.inHandWinRateDelta)
}

export function handDifference(item: Item, minimum = 1) {
  const delta = item.inHandWinRateDelta
  return canCompareHand(item, minimum) && delta != null
    ? (delta > 0 ? '+' : '') + (delta * 100).toFixed(1) : '—'
}
