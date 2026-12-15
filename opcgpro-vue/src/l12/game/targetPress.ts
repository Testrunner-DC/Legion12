// A swipe can still end in a compatibility click on the same card. Track travel
// without taking pointer capture away from the browser or the scrolling strip.
export const vTargetPress = {
  mounted(element: HTMLElement) {
    let start: { id: number; x: number; y: number } | undefined
    let dragged = false
    element.addEventListener('pointerdown', event => {
      if (!event.isPrimary || event.button !== 0) return
      start = { id: event.pointerId, x: event.clientX, y: event.clientY }
      dragged = false
    })
    const measure = (event: PointerEvent) => {
      if (!start || event.pointerId !== start.id) return
      if (Math.hypot(event.clientX - start.x, event.clientY - start.y) > 8) dragged = true
      if (event.type !== 'pointermove') start = undefined
    }
    element.addEventListener('pointermove', measure)
    element.addEventListener('pointerup', measure)
    element.addEventListener('pointercancel', event => {
      if (event.pointerId === start?.id) { dragged = true; start = undefined }
    })
    element.addEventListener('click', event => {
      if (!dragged || !event.detail) return
      dragged = false
      event.preventDefault()
      event.stopImmediatePropagation()
    }, true)
  },
}
