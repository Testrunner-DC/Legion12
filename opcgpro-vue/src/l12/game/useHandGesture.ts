import { onBeforeUnmount, onMounted, watch, type Ref } from 'vue'

import { landscapeTeleportElement, viewportRect } from '../mobileViewport'

// One contact owns the hand. A horizontal swipe can never turn into a drop.
const slop = 9
const holdMs = 460
type Contact = {
  pointer: number
  tile: HTMLElement
  id: string
  x: number
  y: number
  scroll: number
  kind: 'pending' | 'reading' | 'scroll' | 'placement' | 'ignored'
}

export function useHandGesture(
  hand: Ref<HTMLElement | null>,
  props: { mobileLayout?: boolean; placementId?: string; revision?: number; playerIndex?: number },
  inspect: (id: string, tile: HTMLElement) => void,
  place: (id: string, slot: HTMLElement) => void,
) {
  let contact: Contact | null = null
  let timer: number | undefined
  let hover: HTMLElement | null = null
  let blockClick = false
  let line: HTMLElement | null = null
  let playStart = 0
  function beginPlay(event: PointerEvent) {
    playStart = event.timeStamp
  }
  function cancelPlay() {
    playStart = -Infinity
  }
  function allowPlay(event: MouseEvent) {
    return !props.mobileLayout || !event.detail || event.timeStamp - playStart < holdMs
  }
  function drawGuide(tile: HTMLElement, dx: number, dy: number) {
    if (!line) {
      const rect = viewportRect(tile)
      line = document.createElement('div')
      line.setAttribute('aria-hidden', 'true')
      line.className = 'hand-drop-line'
      line.style.left = rect.x + rect.width / 2 + 'px'
      line.style.top = rect.y + rect.height / 2 + 'px'
      landscapeTeleportElement()?.append(line)
    }
    line.style.width = Math.hypot(dx, dy) + 'px'
    line.style.transform = 'rotate(' + Math.atan2(dy, dx) + 'rad)'
  }

  function highlight(slot: HTMLElement | null) {
    if (hover === slot) return
    hover?.classList.remove('hand-drop-target')
    hover = slot
    hover?.classList.add('hand-drop-target')
  }
  function cancel() {
    if (!contact) return
    const { pointer, tile } = contact
    blockClick = true
    contact = null
    window.clearTimeout(timer)
    line?.remove()
    line = null
    highlight(null)
    if (tile.hasPointerCapture?.(pointer)) tile.releasePointerCapture(pointer)
  }
  function current(c: Contact) {
    return c.tile.isConnected && hand.value?.contains(c.tile)
      && c.tile.dataset.cardInstanceId === c.id
  }
  function down(event: PointerEvent) {
    if (!props.mobileLayout || event.button !== 0 || !hand.value) return
    if (contact || !event.isPrimary) { cancel(); return }
    blockClick = false
    const tile = event.target instanceof Element ? event.target.closest<HTMLElement>('.card-tile') : null
    const id = tile?.dataset.cardInstanceId
    if (!tile || !id) return
    const c: Contact = {
      pointer: event.pointerId, tile, id, x: event.clientX, y: event.clientY,
      scroll: hand.value.scrollLeft, kind: 'pending',
    }
    contact = c
    tile.setPointerCapture?.(c.pointer)
    timer = window.setTimeout(() => {
      if (contact !== c || c.kind !== 'pending' || !current(c)) return
      if (Math.abs(hand.value!.scrollLeft - c.scroll) >= slop) { cancel(); return }
      c.kind = 'reading'
      blockClick = true
      inspect(c.id, c.tile)
    }, holdMs)
  }
  function move(event: PointerEvent) {
    const c = contact, row = hand.value
    if (!row || !c || c.pointer !== event.pointerId) return
    if (!current(c)) { cancel(); return }
    const rotated = document.documentElement.dataset.l12Rotated === 'true'
    const dx = rotated ? event.clientY - c.y : event.clientX - c.x
    const dy = rotated ? c.x - event.clientX : event.clientY - c.y
    if (c.kind === 'pending') {
      if (Math.hypot(dx, dy) < slop) return
      window.clearTimeout(timer)
      blockClick = true
      c.kind = Math.abs(dx) >= Math.abs(dy) ? 'scroll'
        : dy < 0 && c.id === props.placementId ? 'placement' : 'ignored'
    }
    if (c.kind === 'scroll') {
      // Unarmed touch pans natively. Armed tiles must also allow upward drags.
      if (rotated || event.pointerType !== 'touch' || c.id === props.placementId)
        row.scrollLeft = c.scroll - dx
    } else if (c.kind === 'placement') {
      const rect = c.tile.getBoundingClientRect()
      const x = event.clientX - (rect.left + rect.width / 2)
      const y = event.clientY - (rect.top + rect.height / 2)
      drawGuide(c.tile, rotated ? y : x, rotated ? -x : y)
      const slot = document.elementFromPoint(event.clientX, event.clientY)
        ?.closest<HTMLElement>('.formation-slot.available') ?? null
      highlight(slot && slot.closest('.board-center') === row.closest('.board-center') ? slot : null)
    }
  }
  function up(event: PointerEvent) {
    const c = contact
    if (!c || c.pointer !== event.pointerId) return
    move(event)
    if (!contact) return
    const slot = c.kind === 'placement' ? hover : null
    const tap = c.kind === 'pending' && Math.abs((hand.value?.scrollLeft ?? 0) - c.scroll) < slop
    cancel()
    blockClick = !tap
    if (slot && c.id === props.placementId && current(c)) place(c.id, slot)
  }
  function captureClick(event: MouseEvent) {
    if (!blockClick || event.detail === 0) return
    event.preventDefault()
    event.stopImmediatePropagation()
  }
  function otherContact(event: PointerEvent) {
    if (contact && contact.pointer !== event.pointerId) cancel()
  }
  const interrupt = () => cancel()
  watch(() => [props.mobileLayout, props.placementId, props.revision, props.playerIndex] as const,
    cancel, { flush: 'sync' })
  onMounted(() => {
    window.addEventListener('blur', interrupt)
    window.addEventListener('resize', interrupt)
    document.addEventListener('visibilitychange', interrupt)
    document.addEventListener('pointerdown', otherContact, true)
  })
  onBeforeUnmount(() => {
    cancel()
    window.removeEventListener('blur', interrupt)
    window.removeEventListener('resize', interrupt)
    document.removeEventListener('visibilitychange', interrupt)
    document.removeEventListener('pointerdown', otherContact, true)
  })
  return { down, move, up, cancel, captureClick, beginPlay, cancelPlay, allowPlay }
}
