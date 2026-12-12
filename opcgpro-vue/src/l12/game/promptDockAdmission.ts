/** 只改变桌面卡效提示的位置。权限、提交、开局与移动布局沿用原流程。 */
/** 需要横向浏览多张卡面的提示（检索、墓地/牌库浏览、展示多张手牌）。 */
const MULTI_CARD_BROWSE_KINDS = new Set([
  'grave-card', 'search', 'library-search', 'hand-reveal', 'multi-card', 'card-strip',
])

export interface PromptDockInput {
  /** 提示类型（PromptOverlay 里的 kind/continuation）。 */
  kind: string
  /** 是否需要同时展示多张卡面。 */
  displaysManyCards: boolean
  /** 桌面布局判定（既有判定，不按 UA 推测）。 */
  desktopLayout: boolean
  /** 卡牌详情面板实际可见尺寸，不含观战名单和下方工具栏。 */
  hostWidth: number
  hostHeight: number
  /** 可视区尺寸（CSS 像素）。 */
  viewportWidth: number
  viewportHeight: number
  /** 棋盘缩放系数。 */
  scale: number
}

export interface PromptDockResult {
  dock: boolean
  reason: 'docked' | 'not-desktop' | 'multi-card-browse' | 'unknown-kind' | 'viewport-too-narrow' | 'viewport-too-short' | 'scale-invalid' | 'host-unavailable'
}

const MIN_VIEWPORT_WIDTH = 440
const MIN_VIEWPORT_HEIGHT = 420

export function resolvePromptDock(input: PromptDockInput): PromptDockResult {
  if (!(input.scale > 0) || !Number.isFinite(input.scale)) return { dock: false, reason: 'scale-invalid' }
  // 没有 kind 就无法判断来源，宁可回退浮窗也不猜（评审要求按实际提示来源核对边界）。
  if (!input.kind || !input.kind.trim()) return { dock: false, reason: 'unknown-kind' }
  if (!input.desktopLayout) return { dock: false, reason: 'not-desktop' }
  if (input.displaysManyCards || MULTI_CARD_BROWSE_KINDS.has(input.kind))
    return { dock: false, reason: 'multi-card-browse' }
  if (input.viewportWidth < MIN_VIEWPORT_WIDTH) return { dock: false, reason: 'viewport-too-narrow' }
  if (input.viewportHeight < MIN_VIEWPORT_HEIGHT) return { dock: false, reason: 'viewport-too-short' }
  if (![input.hostWidth, input.hostHeight].every(n => Number.isFinite(n) && n > 0))
    return { dock: false, reason: 'host-unavailable' }
  return { dock: true, reason: 'docked' }
}

/**
 * 停靠开关（用户 2026-12-11 裁定：默认开启）。
 * 默认停靠；只有显式 ?dockprompt=0 才关闭，便于出问题时一键回退到原浮窗。
 */
export function promptDockPrototypeEnabled(search: string): boolean {
  try {
    const value = new URLSearchParams(search).get('dockprompt')
    return value !== '0'
  } catch { return true }
}

/** 同一视口坐标系，保留棋盘缩放产生的亚像素，避免挤到阶段栏。 */
export function promptDrawerRect({ left, top, width, height }: Pick<DOMRect, 'left' | 'top' | 'width' | 'height'>) {
  return { left, top, width, height }
}
