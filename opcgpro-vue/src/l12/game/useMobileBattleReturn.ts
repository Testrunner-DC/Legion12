import { inject, onBeforeUnmount, onMounted } from 'vue'
import { matchedRouteKey, onBeforeRouteLeave, onBeforeRouteUpdate } from 'vue-router'

// Use the router's existing entry. No history entries are created for overlays.
// Button navigation and forward navigation remain normal router transitions.
export function useMobileBattleReturn(enabled: () => boolean, dismiss: () => boolean) {
  const entry = typeof window === 'undefined' ? undefined : window.history.state?.position
  if (inject(matchedRouteKey, null)) {
    const guard = () => {
      const position = window.history.state?.position
      if (enabled() && typeof entry === 'number' && typeof position === 'number' && position < entry && dismiss())
        return false
    }
    onBeforeRouteLeave(guard)
    onBeforeRouteUpdate(guard)
  }
  function key(event: KeyboardEvent) {
    if (!enabled() || event.key !== 'Escape' || event.defaultPrevented) return
    const target = event.target instanceof Element ? event.target : null
    // The tools dialog owns Escape on non-editable mode selectors.
    if (!event.isComposing && target?.matches('.tools-dialog input[type="radio"]')) return
    // Let the editor/IME handle Escape locally. Never pass it to a decision.
    if (event.isComposing || target?.closest('input,textarea,select,[contenteditable="true"]')) {
      event.stopPropagation()
      return
    }
    const modal = target?.closest('dialog[open],[role="alertdialog"],[role="dialog"]')
    if (modal && !modal.matches('.hand-drawer,.mobile-card-inspector,.mobile-record-overlay,.prompt-panel')) return
    if (event.repeat || dismiss()) {
      event.preventDefault()
      event.stopImmediatePropagation()
    }
  }
  onMounted(() => document.addEventListener('keydown', key, true))
  onBeforeUnmount(() => document.removeEventListener('keydown', key, true))
}
