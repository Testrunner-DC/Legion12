import { nextTick } from 'vue'
import type { FeedbackScene } from './feedbackScene'
import { visibleFocusTarget, type FocusTarget } from '../dialogFocus'

export function rememberSettingsOpener(event?: Event) {
  if (event?.currentTarget instanceof HTMLElement) return event.currentTarget
  return (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
}

export async function closeSettingsAndRestore(close: () => void, returnFocus: FocusTarget, fallbackFocus?: FocusTarget) {
  close()
  await nextTick()
  ;(visibleFocusTarget(returnFocus) ?? visibleFocusTarget(fallbackFocus))?.focus()
}

export async function openBugFeedbackFromSettings(close: () => void, returnFocus: FocusTarget, fallbackFocus?: FocusTarget, scene?: FeedbackScene) {
  close()
  await nextTick()
  window.dispatchEvent(new CustomEvent('l12-open-bug-feedback', {
    detail: { returnFocus, fallbackFocus, scene },
  }))
}
