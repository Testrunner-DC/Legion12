import { onBeforeUnmount, onMounted, ref, toValue, watch, type MaybeRefOrGetter, type Ref } from 'vue'
import { isMobileViewportExperience, visibleViewport } from '../mobileViewport'

export type BattleStageSize = {
  replay?: boolean
  fullTable?: boolean
  width: number
  height: number
}

export type BattleViewportLayout = {
  compact: boolean
  mobile: boolean
  scale: number
  availableWidth: number
  availableHeight: number
}

type ResolveBattleViewportLayoutOptions = {
  replay?: boolean
  fullTable?: boolean
  viewportWidth: number
  viewportHeight: number
  stageWidth: number
  stageHeight: number
  gmPanelOpen: boolean
  mobile: boolean
}

const SITE_AND_OVERFLOW_RESERVE = 124
const GM_PANEL_RESERVE = 344
// 72px for the playback controls plus clearance for the progress marker.
const REPLAY_RESERVE = 79

/**
 * Single sizing boundary for the battle board.
 *
 * Mobile mode owns its logical canvas and therefore renders at scale 1; its
 * internal CSS tokens adapt to that canvas. Desktop keeps the established
 * 2048/2304 design stage and scales it uniformly. Keeping these policies in
 * one pure function prevents a mobile tweak from silently changing desktop.
 */
export function resolveBattleViewportLayout(options: ResolveBattleViewportLayoutOptions): BattleViewportLayout {
  const viewportWidth = Math.max(1, options.viewportWidth)
  const viewportHeight = Math.max(1, options.viewportHeight)
  const stageWidth = Math.max(1, options.stageWidth)
  const stageHeight = Math.max(1, options.stageHeight)
  const compact = viewportWidth < 820 || viewportHeight < 600
  const reserve = options.fullTable ? (options.replay ? REPLAY_RESERVE : 0) : SITE_AND_OVERFLOW_RESERVE
  const availableHeight = Math.max(1, viewportHeight - reserve)
  const availableWidth = Math.max(1, viewportWidth - (options.gmPanelOpen && !compact ? GM_PANEL_RESERVE : 0))
  // Desktop also scales upward. A hard cap at 1 left the 2048px design stage
  // stranded inside large and ultrawide viewports, making cards and labels
  // disproportionately small while wasting most of the available height.
  const desktopScale = Math.min(availableWidth / stageWidth, availableHeight / stageHeight)

  return {
    compact,
    mobile: options.mobile,
    scale: options.mobile ? 1 : desktopScale,
    availableWidth,
    availableHeight,
  }
}

type UseBattleViewportLayoutOptions = {
  stageSize: Ref<BattleStageSize>
  gmPanelOpen: MaybeRefOrGetter<boolean>
  afterUpdate?: () => void
}

export function useBattleViewportLayout(options: UseBattleViewportLayoutOptions) {
  const scale = ref(1)
  const compactViewport = ref(false)
  const mobileLandscapeViewport = ref(false)
  const useMarkerRail = ref(false)
  const handThumbnail = ref(false)
  let fullHandArt = false

  function readLayout() {
    const viewport = visibleViewport()
    const mobile = isMobileViewportExperience()
    const resolved = resolveBattleViewportLayout({
      viewportWidth: viewport.width,
      viewportHeight: viewport.height,
      stageWidth: options.stageSize.value.width,
      stageHeight: options.stageSize.value.height,
      fullTable: options.stageSize.value.fullTable,
      replay: options.stageSize.value.replay,
      gmPanelOpen: toValue(options.gmPanelOpen),
      mobile,
    })
    compactViewport.value = resolved.compact
    mobileLandscapeViewport.value = resolved.mobile
    // Use the logical canvas dimensions, including rotated portrait hosts.
    useMarkerRail.value = resolved.mobile && (viewport.width < 760 || viewport.height < 360 || viewport.width < viewport.height)
    scale.value = resolved.scale
    // The desktop hand slot is 114.4 x 160.6. Budget the longer edge for
    // rotated art as well. Once enlarged, keep that resolution for this board
    // to avoid reloading a whole hand when resizing or opening the GM panel.
    const density = window.devicePixelRatio * (window.visualViewport?.scale ?? 1)
    const fits = density > 0 && 161 * resolved.scale * density <= 240
    fullHandArt ||= resolved.mobile || !fits
    handThumbnail.value = !fullHandArt
  }

  // Use the actual canvas for the first render. In particular, avoid mounting
  // the desktop tree first on a phone. DOM measurements must wait for mount.
  if (typeof window !== 'undefined') readLayout()

  function update() {
    readLayout()
    options.afterUpdate?.()
  }

  watch(options.stageSize, update)
  watch(() => toValue(options.gmPanelOpen), update)
  onMounted(() => {
    update()
    window.addEventListener('resize', update)
    window.addEventListener('l12-viewport-change', update)
    window.visualViewport?.addEventListener('resize', update)
  })
  onBeforeUnmount(() => {
    window.removeEventListener('resize', update)
    window.removeEventListener('l12-viewport-change', update)
    window.visualViewport?.removeEventListener('resize', update)
  })

  return {
    scale,
    compactViewport,
    mobileLandscapeViewport,
    useMarkerRail,
    handThumbnail,
    update,
  }
}
