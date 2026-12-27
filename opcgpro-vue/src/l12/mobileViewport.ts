import { onBeforeUnmount, onMounted, ref, watch, type Ref } from 'vue'
import { audioPreferences, type L12AudioPreferences } from './audioPreferences'
import { resolveMobileDialogFrame } from './mobileDialogLayout'

type ViewportMode = {
  rotated: boolean
  mobile: boolean
  width: number
  height: number
}

let layout = {
  width: 0,
  height: 0,
  physicalWidth: 0,
  physicalHeight: 0,
  left: 0,
  top: 0,
  rotated: false,
  mobile: false,
  active: false,
}

function compactLandscape(width: number, height: number, relaxed: boolean) {
  const ratio = width / Math.max(1, height)
  // The strict floors exclude 5:4 desktop windows (ratio 1.25): no shipped tablet is
  // 5:4, while 4:3 desks and 4:3 tablets are geometrically identical, so 1024x768 and
  // 1152x864 keep the mobile layout and rely on the replay eligibility below instead.
  const phone = width <= (relaxed ? 1180 : 1120)
    && height <= (relaxed ? 860 : 820)
    && ratio >= (relaxed ? 1.18 : 1.30)
  const tablet = width <= (relaxed ? 1400 : 1366)
    && height >= 700
    && height <= (relaxed ? 1120 : 1060)
    && ratio >= (relaxed ? 1.14 : 1.30)
    && ratio <= (relaxed ? 1.56 : 1.50)
  return phone || tablet
}

/** Resolve a logical canvas from the actual visual viewport only. */
export function resolveViewportMode(
  physicalWidth: number,
  physicalHeight: number,
  previous: Pick<ViewportMode, 'rotated' | 'mobile'> = { rotated: false, mobile: false },
  mobileLayout: L12AudioPreferences['mobileLayout'] = 'auto',
): ViewportMode {
  const portraitRatio = physicalHeight / Math.max(1, physicalWidth)
  const rotatedWidth = physicalHeight
  const rotatedHeight = physicalWidth
  // Rotation is geometry-only. Forcing the mobile layout must never loosen the
  // physical portrait thresholds or rotate an already-landscape viewport.
  const rotatedCandidate = compactLandscape(rotatedWidth, rotatedHeight, previous.rotated)
  const rotated = rotatedCandidate && portraitRatio >= (previous.rotated ? 1.05 : 1.12)
  const width = rotated ? rotatedWidth : physicalWidth
  const height = rotated ? rotatedHeight : physicalHeight
  const geometryMobile = compactLandscape(width, height, mobileLayout === 'auto' && previous.mobile)
  const mobile = mobileLayout === 'on' ? true : mobileLayout === 'off' ? false : geometryMobile
  return { rotated, mobile, width, height }
}

// Coordinates used by transformed canvas Teleports must be expressed in the
// same logical landscape coordinate space as the route canvas.
export function viewportRect(element: Element): DOMRect {
  const rect = element.getBoundingClientRect()
  if (!layout.active) return rect
  return layout.rotated
    ? new DOMRect(rect.top - layout.top, layout.height - (rect.right - layout.left), rect.height, rect.width)
    : new DOMRect(rect.left - layout.left, rect.top - layout.top, rect.width, rect.height)
}

/**
 * Return a logical rect whose center follows the rendered element but whose
 * size comes from its stable layout box. This excludes the element's own
 * in-progress transform while retaining the board's responsive scale.
 */
export function viewportLayoutRect(element: HTMLElement): DOMRect {
  const rendered = viewportRect(element)
  const stage = element.closest('.board-stage')
  let scaleX = 1
  let scaleY = 1
  if (stage instanceof HTMLElement && stage.offsetWidth > 0 && stage.offsetHeight > 0) {
    const stageRect = viewportRect(stage)
    scaleX = stageRect.width / stage.offsetWidth
    scaleY = stageRect.height / stage.offsetHeight
  }
  const width = element.offsetWidth * scaleX
  const height = element.offsetHeight * scaleY
  const centerX = rendered.left + rendered.width / 2
  const centerY = rendered.top + rendered.height / 2
  return new DOMRect(centerX - width / 2, centerY - height / 2, width, height)
}

/** Finish element-owned CSS motion synchronously while it is covered by a
 * presentation ghost. This establishes the authoritative final class state
 * without a timing delay or a persistent inline-style override. */
export function settleElementGeometry(element: HTMLElement) {
  void getComputedStyle(element).transform
  for (const animation of element.getAnimations()) {
    try { animation.finish() } catch { /* Ignore non-finite decorative motion. */ }
  }
}

export function visibleViewport() {
  if (layout.active) return { width: layout.width, height: layout.height }
  const viewport = window.visualViewport
  return { width: viewport?.width ?? window.innerWidth, height: viewport?.height ?? window.innerHeight }
}

export function isMobileViewportExperience() {
  if (typeof window === 'undefined') return false
  if (layout.active) return layout.mobile
  const viewport = window.visualViewport
  const width = viewport?.width ?? window.innerWidth
  const height = viewport?.height ?? window.innerHeight
  return resolveViewportMode(width, height, undefined, audioPreferences.mobileLayout).mobile
}

/**
 * Replay needs a desktop-sized physical viewport. This asks a different question than
 * the mobile layout does (a phone in landscape qualifies for the layout but never for
 * the replay canvas), so a desktop window that merely looks tablet-shaped keeps its
 * mobile layout and still gets replay. Geometry only: no pointer, UA or orientation.
 */
export function canRenderReplayCanvas(width: number, height: number) {
  return width >= 1000 && height >= 700
}

// Compatibility entry used by the replay blocker: it now answers the replay-canvas
// question instead of reusing the layout classification.
export function isMobileDeviceExperience() {
  if (typeof window === 'undefined') return true
  const viewport = window.visualViewport
  return !canRenderReplayCanvas(viewport?.width ?? window.innerWidth, viewport?.height ?? window.innerHeight)
}

/** Replay admission follows the visible canvas even after a window resize. */
export function useReplayCanvasBlocked() {
  const blocked = ref(isMobileDeviceExperience())
  function update() { blocked.value = isMobileDeviceExperience() }
  onMounted(() => {
    window.addEventListener('resize', update)
    window.visualViewport?.addEventListener('resize', update)
    update()
  })
  onBeforeUnmount(() => {
    window.removeEventListener('resize', update)
    window.visualViewport?.removeEventListener('resize', update)
  })
  return blocked
}

export function landscapeTeleportTarget() {
  return typeof document !== 'undefined' && document.getElementById('l12-landscape-teleports')
    ? '#l12-landscape-teleports'
    : 'body'
}

/**
 * Imperative motion layers must use the same containing block as Vue
 * Teleports. viewportRect() returns logical-canvas coordinates while the
 * portrait mobile canvas is rotated, so appending those layers to body would
 * mix logical coordinates with the physical viewport.
 */
export function landscapeTeleportElement() {
  if (typeof document === 'undefined') return null
  return document.getElementById('l12-landscape-teleports') ?? document.body
}

type BattleOrientation = 'landscape' | 'portrait' | 'auto'
const orientationKey = 'l12-battle-orientation-v1'

function readOrientation(): BattleOrientation {
  try {
    const saved = localStorage.getItem(orientationKey)
    if (saved === 'portrait' || saved === 'auto') return saved
  } catch { /* Storage can be disabled in private browsing. */ }
  return 'landscape'
}

// Device-specific, independent of the account's synced layout preference.
export const battleOrientation = ref<BattleOrientation>(readOrientation())

export function useLandscapeViewport(enabled: Ref<boolean>, battle?: Ref<boolean>) {
  let portrait = false
  let probe: HTMLDivElement | null = null
  let previous: Pick<ViewportMode, 'rotated' | 'mobile'> = { rotated: false, mobile: false }
  const editable = () => document.activeElement instanceof HTMLElement
    && document.activeElement.matches('input:not([type=checkbox]):not([type=radio]),textarea,[contenteditable=true]')

  function clear() {
    layout.active = false
    const root = document.documentElement
    portrait = false
    delete root.dataset.l12BattlePortrait
    delete root.dataset.l12Viewport
    delete root.dataset.l12Compact
    delete root.dataset.l12Mobile
    delete root.dataset.l12Rotated
    root.style.removeProperty('--l12-viewport-width')
    root.style.removeProperty('--l12-viewport-height')
    root.style.removeProperty('--l12-physical-width')
    root.style.removeProperty('--l12-physical-height')
    root.style.removeProperty('--l12-viewport-left')
    root.style.removeProperty('--l12-viewport-top')
    root.style.removeProperty('--l12-mobile-dialog-width')
    root.style.removeProperty('--l12-mobile-dialog-height')
    document.body.removeAttribute('data-l12-rotated')
  }

  function update() {
    if (!enabled.value) {
      clear()
      window.dispatchEvent(new Event('l12-viewport-change'))
      return
    }
    const visual = window.visualViewport
    const safe = probe ? getComputedStyle(probe) : null
    const inset = (value?: string) => Math.max(0, parseFloat(value ?? '') || 0)
    const safeLeft = inset(safe?.paddingLeft)
    const safeRight = inset(safe?.paddingRight)
    const safeTop = inset(safe?.paddingTop)
    const safeBottom = inset(safe?.paddingBottom)
    const left = (visual?.offsetLeft ?? 0) + safeLeft
    const top = (visual?.offsetTop ?? 0) + safeTop
    const physicalWidth = Math.max(1, (visual?.width ?? innerWidth) - safeLeft - safeRight)
    const physicalHeight = Math.max(1, (visual?.height ?? innerHeight) - safeTop - safeBottom)
    const resolved = resolveViewportMode(physicalWidth, physicalHeight, previous, audioPreferences.mobileLayout)
    // An overlay keyboard may outlive focus. A reduced visual height alone
    // must not turn an existing mobile battle into a scaled desktop board.
    const heightOccluded = battle?.value && previous.mobile && layout.active
      && audioPreferences.mobileLayout !== 'off' && visual && visual.height < innerHeight - 1
      && Math.abs(physicalWidth - layout.physicalWidth) < 1 && Math.abs(visual.width - innerWidth) < 1
    const keepOrientation = editable() || heightOccluded
    const nextPortrait = keepOrientation ? portrait : Boolean(battle?.value && resolved.mobile &&
      (battleOrientation.value === 'portrait' || (battleOrientation.value === 'auto' && physicalHeight > physicalWidth)))
    // Both canvas and Teleports use this transform, including its inverse for pointer coordinates.
    const mode = keepOrientation
      ? {
          rotated: previous.rotated,
          mobile: previous.mobile,
          width: previous.rotated ? physicalHeight : physicalWidth,
          height: previous.rotated ? physicalWidth : physicalHeight,
        }
      : nextPortrait ? {
          rotated: physicalWidth > physicalHeight,
          mobile: true,
          width: Math.min(physicalWidth, physicalHeight),
          height: Math.max(physicalWidth, physicalHeight),
        } : resolved
    previous = { rotated: mode.rotated, mobile: mode.mobile }
    const nextLayout = {
      active: true,
      rotated: mode.rotated,
      mobile: mode.mobile,
      left,
      top,
      width: mode.width,
      height: mode.height,
      physicalWidth,
      physicalHeight,
    }
    const changed = portrait !== nextPortrait || JSON.stringify(layout) !== JSON.stringify(nextLayout)
    layout = nextLayout
    const root = document.documentElement
    portrait = nextPortrait
    root.toggleAttribute('data-l12-battle-portrait', portrait)
    const dialogFrame = portrait
      ? { width: Math.max(1, mode.width - 16), height: Math.round(mode.height * .8) }
      : resolveMobileDialogFrame(mode.width, mode.height)
    root.dataset.l12Viewport = 'landscape'
    root.dataset.l12Compact = String(mode.mobile || mode.width < 820 || mode.height < 600)
    root.dataset.l12Mobile = String(mode.mobile)
    root.dataset.l12Rotated = String(mode.rotated)
    root.style.setProperty('--l12-viewport-width', `${mode.width}px`)
    root.style.setProperty('--l12-viewport-height', `${mode.height}px`)
    root.style.setProperty('--l12-physical-width', `${physicalWidth}px`)
    root.style.setProperty('--l12-physical-height', `${physicalHeight}px`)
    root.style.setProperty('--l12-viewport-left', `${left}px`)
    root.style.setProperty('--l12-viewport-top', `${top}px`)
    root.style.setProperty('--l12-mobile-dialog-width', `${dialogFrame.width}px`)
    root.style.setProperty('--l12-mobile-dialog-height', `${dialogFrame.height}px`)
    if (changed) window.dispatchEvent(new Event('l12-viewport-change'))
  }

  watch([enabled, () => audioPreferences.mobileLayout], update)
  if (battle) watch(battle, update)
  watch(battleOrientation, value => {
    try { localStorage.setItem(orientationKey, value) } catch { /* Keep the in-memory selection. */ }
    if (battle?.value) update()
  })
  onMounted(() => {
    probe = document.createElement('div')
    probe.style.cssText = 'position:fixed;visibility:hidden;pointer-events:none;padding:env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left)'
    document.body.append(probe)
    window.addEventListener('resize', update)
    window.visualViewport?.addEventListener('resize', update)
    window.visualViewport?.addEventListener('scroll', update)
    document.addEventListener('focusin', update)
    document.addEventListener('focusout', update)
    update()
  })
  onBeforeUnmount(() => {
    window.removeEventListener('resize', update)
    window.visualViewport?.removeEventListener('resize', update)
    window.visualViewport?.removeEventListener('scroll', update)
    document.removeEventListener('focusin', update)
    document.removeEventListener('focusout', update)
    probe?.remove()
    clear()
  })
}
