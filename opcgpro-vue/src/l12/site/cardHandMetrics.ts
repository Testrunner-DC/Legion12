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

export function handRate(item: Item, group: 'gih' | 'gns') {
  const n = group === 'gih' ? item.gihSamples : item.gnsSamples
  const rate = group === 'gih' ? item.gihWinRate : item.gnsWinRate
  return hasHandGroups(item) && n >= 30 && typeof rate === 'number' && Number.isFinite(rate)
    ? (rate * 100).toFixed(1) + '%' : '—'
}

export function canCompareHand(item: Item) {
  return hasHandGroups(item) && item.gihSamples >= 30 && item.gnsSamples >= 30
    && Number.isFinite(item.gihWinRate) && Number.isFinite(item.gnsWinRate)
    && Number.isFinite(item.inHandWinRateDelta)
}

export function handDifference(item: Item) {
  const delta = item.inHandWinRateDelta
  return canCompareHand(item) && delta != null
    ? (delta > 0 ? '+' : '') + (delta * 100).toFixed(1) : '—'
}
