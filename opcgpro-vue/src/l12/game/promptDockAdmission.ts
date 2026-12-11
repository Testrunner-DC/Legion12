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
  /** 左栏可用宽度（屏幕 CSS px）。 */
  hostWidth: number
  /** 左栏可用高度（屏幕 CSS px）。 */
  hostHeight: number
  /** 棋盘缩放系数。 */
  scale: number
}

export interface PromptDockResult {
  dock: boolean
  reason: 'docked' | 'not-desktop' | 'multi-card-browse' | 'unknown-kind' | 'host-too-narrow' | 'host-too-short' | 'scale-invalid'
}

/** 决策框需要完整可读，宽度门槛与卡牌详情一致；高度按常见提示内容量取 260。 */
// 用户裁定：宽度跟随卡牌详情栏本身，不再用固定门槛卡它；只留一个窄到不能读的下限。
const MIN_PROMPT_DOCK_WIDTH = 170
const MIN_PROMPT_DOCK_HEIGHT = 260

export function resolvePromptDock(input: PromptDockInput): PromptDockResult {
  if (!(input.scale > 0) || !Number.isFinite(input.scale)) return { dock: false, reason: 'scale-invalid' }
  // 没有 kind 就无法判断来源，宁可回退浮窗也不猜（评审要求按实际提示来源核对边界）。
  if (!input.kind || !input.kind.trim()) return { dock: false, reason: 'unknown-kind' }
  if (!input.desktopLayout) return { dock: false, reason: 'not-desktop' }
  if (input.displaysManyCards || MULTI_CARD_BROWSE_KINDS.has(input.kind))
    return { dock: false, reason: 'multi-card-browse' }
  if (input.hostWidth < MIN_PROMPT_DOCK_WIDTH) return { dock: false, reason: 'host-too-narrow' }
  if (input.hostHeight < MIN_PROMPT_DOCK_HEIGHT) return { dock: false, reason: 'host-too-short' }
  return { dock: true, reason: 'docked' }
}

/** 原型开关：URL 带 ?dockprompt=1。 */
export function promptDockPrototypeEnabled(search: string): boolean {
  try { return new URLSearchParams(search).has('dockprompt') } catch { return false }
}
