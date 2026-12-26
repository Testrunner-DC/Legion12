import { computed, onBeforeUnmount, readonly, ref, type Ref } from 'vue'

export type BattleCardMode = 'auto' | 'full' | 'short'
const key = 'l12-battle-card-mode-v1'

// Follow the viewport until the player explicitly chooses a card format.
function readMode(): BattleCardMode {
  try {
    const value = localStorage.getItem(key)
    if (value === null) return 'auto'
    if (value === 'auto' || value === 'short') return value
  } catch { /* Storage may be blocked. */ }
  return 'full'
}
const choice = ref<BattleCardMode>(readMode())
const volatile = ref(false)
export const cardModeSessionOnly = readonly(volatile)
export function setBattleCardMode(mode: BattleCardMode) {
  choice.value = mode
  try {
    if (mode === 'auto') localStorage.removeItem(key)
    else localStorage.setItem(key, mode)
    volatile.value = false
  } catch {
    volatile.value = true
  }
}
export const battleCardMode = computed({ get: () => choice.value, set: setBattleCardMode })

// Keep the current hit boxes until the last board pointer and any native drag
// have finished. A resize or a settings change can happen during either one.
export function useBattleCardDisplay(mobile: Ref<boolean>) {
  const pointers = new Set<number>()
  let dragging = false
  const held = ref<boolean | null>(null)
  const shortCards = computed(() => held.value ?? (choice.value === 'short'
    || (choice.value === 'auto' && mobile.value)))
  function clear() {
    pointers.clear()
    dragging = false
    held.value = null
    window.removeEventListener('pointerup', release, true)
    window.removeEventListener('pointercancel', release, true)
    window.removeEventListener('dragend', endDrag, true)
    window.removeEventListener('blur', clear)
  }
  function release(event: PointerEvent) {
    pointers.delete(event.pointerId)
    if (!dragging && !pointers.size) clear()
  }
  function endDrag() {
    dragging = false
    if (!pointers.size) clear()
  }
  function hold(event: PointerEvent | DragEvent) {
    // Hand scrolling cancels native dragstart. A cancelled drag has no dragend.
    if (event.type === 'dragstart' && event.defaultPrevented) return
    if (event.type === 'dragstart') dragging = true
    else pointers.add((event as PointerEvent).pointerId)
    if (held.value !== null) return
    held.value = shortCards.value
    window.addEventListener('pointerup', release, true)
    window.addEventListener('pointercancel', release, true)
    window.addEventListener('dragend', endDrag, true)
    window.addEventListener('blur', clear)
  }
  onBeforeUnmount(clear)
  return { shortCards, hold }
}
