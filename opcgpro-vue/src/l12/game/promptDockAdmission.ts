/**
 * 战斗内"卡效提示"是否停靠左栏的判定（用户裁定 2026-12-11 / 方案 §3.2 修订）。
 *
 * 范围：凡由卡效驱动的对战内提示——效果选择目标、是否发动/响应、主宰技能、阵营效果、
 * 天灾揭示与选择——在空间合格时停靠进左栏；需要同时展示多张卡面的检索/浏览类保持原形态。
 *
 * 与工具面板不同，这里是"决策"：停靠只改变承载位置，不改变权限——棋盘仍然禁用，
 * 仍保留 aria-modal 与 Tab 圈定。
 */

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
  /** 锚点列（卡牌详情列）左边缘与可用高度，仅用于对齐抽屉。 */
  hostWidth: number
  hostHeight: number
  /** 可视区尺寸：抽屉宽度固定 320，空间是否够用由可视区决定。 */
  viewportWidth: number
  viewportHeight: number
  /** 棋盘缩放系数。 */
  scale: number
}

export interface PromptDockResult {
  dock: boolean
  reason: 'docked' | 'not-desktop' | 'multi-card-browse' | 'unknown-kind' | 'viewport-too-narrow' | 'viewport-too-short' | 'scale-invalid'
}

/** 决策框需要完整可读，宽度门槛与卡牌详情一致；高度按常见提示内容量取 260。 */
// 用户裁定（方案 B）：抽屉固定 320 起步，锚定详情列左缘、浮于其上；
// 是否放得下由可视区决定，而不是详情列宽度（实测详情列只有 136 CSS px）。
const DRAWER_WIDTH = 320
const MIN_PROMPT_DOCK_HEIGHT = 420

export function resolvePromptDock(input: PromptDockInput): PromptDockResult {
  if (!(input.scale > 0) || !Number.isFinite(input.scale)) return { dock: false, reason: 'scale-invalid' }
  // 没有 kind 就无法判断来源，宁可回退浮窗也不猜（评审要求按实际提示来源核对边界）。
  if (!input.kind || !input.kind.trim()) return { dock: false, reason: 'unknown-kind' }
  if (!input.desktopLayout) return { dock: false, reason: 'not-desktop' }
  if (input.displaysManyCards || MULTI_CARD_BROWSE_KINDS.has(input.kind))
    return { dock: false, reason: 'multi-card-browse' }
  if (input.viewportWidth < DRAWER_WIDTH + 120) return { dock: false, reason: 'viewport-too-narrow' }
  if (input.viewportHeight < MIN_PROMPT_DOCK_HEIGHT) return { dock: false, reason: 'viewport-too-short' }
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

/** 抽屉几何：锚定详情列左缘，宽度 320，高度贴合该列可用高度。 */
export function promptDrawerRect(host: { left: number; top: number; height: number }, viewportWidth: number) {
  const width = Math.min(320, Math.max(240, viewportWidth - 120))
  return { left: Math.round(host.left), top: Math.round(host.top), width, height: Math.round(host.height) }
}
