import { nextTick, onBeforeUnmount } from 'vue'
import { l12AnimationDuration } from './audioPreferences'

/** Reorders retained children without animating layout properties. */
export function useFlip(selector = '[data-flip-id]') {
  let rects: Map<string, DOMRect> | null = null
  let generation = 0
  let running: Animation[] = []
  const keyOf = (element: Element) => (element as HTMLElement).dataset.flipId ?? null

  function capture(container: HTMLElement | null) {
    generation++
    rects = null
    if (!container || l12AnimationDuration(260, 0) <= 0) return
    rects = new Map()
    for (const element of container.querySelectorAll(selector)) {
      const key = keyOf(element)
      if (key) rects.set(key, element.getBoundingClientRect())
    }
  }

  async function play(container: HTMLElement | null, durationMs = 260) {
    const captured = rects
    rects = null
    if (!container || !captured?.size) return
    const currentGeneration = generation
    await nextTick()
    if (generation !== currentGeneration) return
    const duration = l12AnimationDuration(durationMs, 0)
    if (duration <= 0) return
    running.forEach(animation => animation.cancel())
    running = []
    // Read the entire new fan before the first animation dirties its layout.
    const shifts: { element: Element; dx: number; dy: number }[] = []
    for (const element of container.querySelectorAll(selector)) {
      const key = keyOf(element)
      const previous = key ? captured.get(key) : undefined
      if (!previous) continue
      const current = element.getBoundingClientRect()
      const dx = previous.left - current.left
      const dy = previous.top - current.top
      if (Math.abs(dx) < 1 && Math.abs(dy) < 1) continue
      shifts.push({ element, dx, dy })
    }
    for (const { element, dx, dy } of shifts) {
      running.push(element.animate(
        [{ transform: `translate(${dx}px,${dy}px)` }, { transform: 'translate(0,0)' }],
        { duration, easing: 'cubic-bezier(.22,1,.36,1)' },
      ))
    }
  }

  onBeforeUnmount(() => {
    generation++
    rects = null
    running.forEach(animation => animation.cancel())
  })
  return { capture, play }
}
