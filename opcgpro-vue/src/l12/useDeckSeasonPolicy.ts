import { onBeforeUnmount, onMounted, shallowRef } from 'vue'
import { invalidatePrivateDeckSummaryCache } from './decks'
import { l12State } from './net'
import { getEffectiveOperationsPolicy, type EffectiveOperationsPolicy } from './platform'

// Keep the initial HTTP read local to the page. A delayed response must not undo a push.
export function useDeckSeasonPolicy(refreshDirectory?: () => void) {
  const operationsPolicy = shallowRef<EffectiveOperationsPolicy | null>(null)
  let disposed = false
  let retrying = false

  function accept(policy: EffectiveOperationsPolicy | null, initial = false) {
    const previous = operationsPolicy.value
    if (disposed || !policy || (previous && (policy.version < previous.version ||
        (initial && policy.version === previous.version)))) return
    operationsPolicy.value = policy
    if (initial) return
    if (previous && previous.season.id === policy.season.id &&
        JSON.stringify(previous.rankedCardRestrictions ?? previous.cardRestrictions) ===
        JSON.stringify(policy.rankedCardRestrictions ?? policy.cardRestrictions)) return
    invalidatePrivateDeckSummaryCache()
    refreshDirectory?.()
  }

  async function onResource(event: Event) {
    if ((event as CustomEvent).detail?.fallback !== true) {
      accept(l12State.operationsPolicy)
      return
    }
    if (retrying || l12State.status === 'online') return
    retrying = true
    const previous = operationsPolicy.value
    try {
      const policy = await getEffectiveOperationsPolicy()
      if (previous === operationsPolicy.value) accept(policy)
    } catch {
      // Retain the last confirmed policy until the next existing resource tick.
    } finally { retrying = false }
  }

  onMounted(() => window.addEventListener('l12-resource-operationsPolicy', onResource))
  onBeforeUnmount(() => {
    disposed = true
    window.removeEventListener('l12-resource-operationsPolicy', onResource)
  })
  return { operationsPolicy, acceptInitialPolicy: (policy: EffectiveOperationsPolicy | null) => accept(policy, true) }
}
