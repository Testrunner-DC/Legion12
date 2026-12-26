import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'

// Only notification reads and the first paint of a notice are deferrable.
// Reward delivery, acknowledgements and tournament invitations do not use this queue.
const MAX_WAIT_MS = 30_000
const QUIET_MS = 1_000

export function useIdleNotice(blocked: () => boolean, hasNotice: () => boolean, read: () => Promise<void>) {
  const hidden = ref(true)
  const paused = computed(() => hidden.value || blocked())
  const ready = ref(false)
  let mounted = false
  let dirty = false
  let idle: number | undefined
  let timer: number | undefined
  let quietUntil = 0
  let deadline = 0

  function clear() {
    if (idle !== undefined) window.cancelIdleCallback(idle)
    if (timer !== undefined) window.clearTimeout(timer)
    idle = timer = undefined
  }

  function schedule() {
    if (!mounted || paused.value || idle !== undefined || timer !== undefined) return
    if (!dirty && (ready.value || !hasNotice())) return
    const now = performance.now()
    if (!deadline) deadline = now + MAX_WAIT_MS
    if (quietUntil > now) {
      timer = window.setTimeout(() => { timer = undefined; schedule() }, quietUntil - now)
    } else if (typeof window.requestIdleCallback === 'function') {
      idle = window.requestIdleCallback(run, { timeout: Math.max(1, Math.ceil(deadline - now)) })
    } else {
      timer = window.setTimeout(run, Math.max(0, Math.min(QUIET_MS, deadline - now)))
    }
  }

  function run() {
    idle = timer = undefined
    if (!mounted || paused.value || document.hidden) return
    // Never open over an active gesture, even if an idle timeout just expired.
    if (performance.now() < quietUntil) { schedule(); return }
    ready.value = hasNotice()
    if (ready.value) deadline = 0
    if (dirty) {
      dirty = false
      // A slow response and its first paint share one deadline.
      void read().finally(() => {
        if (!dirty && !hasNotice()) deadline = 0
      })
    }
  }

  function request() {
    dirty = true
    schedule()
  }
  // An explicit acknowledgement needs an authoritative read-back even while
  // the click is recent. Display of its result remains subject to the idle gate.
  function reconcile() {
    if (!mounted) return
    if (paused.value || document.hidden) request()
    else void read()
  }
  function activity() { quietUntil = performance.now() + QUIET_MS }
  function visibility() { hidden.value = document.hidden }

  watch([paused, hasNotice], ([suspended, available]) => {
    if (suspended || !available) ready.value = false
    if (suspended) {
      clear()
      deadline = 0
    } else schedule()
  }, { flush: 'sync' })

  const inputs = ['pointerdown', 'keydown', 'input', 'wheel']
  onMounted(() => {
    mounted = true
    document.addEventListener('visibilitychange', visibility)
    for (const input of inputs) document.addEventListener(input, activity, { capture: true, passive: true })
    // Share the first quiet window between account initialization and the
    // initial socket snapshot. A later change still triggers a fresh read.
    if (!document.hidden && !blocked()) activity()
    visibility()
    request()
  })
  onBeforeUnmount(() => {
    mounted = false
    clear()
    document.removeEventListener('visibilitychange', visibility)
    for (const input of inputs) document.removeEventListener(input, activity, true)
  })

  return { request, reconcile, visible: computed(() => ready.value && !paused.value) }
}
