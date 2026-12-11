/**
 * 对战详情面板"停靠 vs 浮窗"的准入判定（方案 3.4）。
 *
 * 背景：棋盘是缩放渲染的，设计像素不等于屏幕 CSS px。340 设计 px 的左栏在 1366×768
 * 实测只有约 173 屏幕 px，48 设计 px 的按钮实际仅约 24.5 CSS px，达不到可点面积。
 * 因此不能只看 CSS 字面值判断"放得下"，必须用运行时几何 + scale 换算后的屏幕像素。
 *
 * 本模块只做纯计算，便于契约测试；调用方负责用 getBoundingClientRect 取实测值，
 * 并在不满足时回退到既有浮窗（回差由调用方在稳定布局后处理）。
 */

export interface DockAdmissionInput {
  /** 本批面板种类；设置类表单比主宰/阵营需要更宽更高。 */
  kind: 'master' | 'faction' | 'settings' | 'tools'
  /** 桌面布局判定结果（既有判定，不按 UA/设备名推测）。 */
  desktopLayout: boolean
  /** 停靠壳可用的屏幕宽度（CSS px，已按 scale 换算）。 */
  hostWidth: number
  /** 面板展开后可用的屏幕高度（CSS px）。 */
  hostHeight: number
  /** 卡牌详情区剩余空间（屏幕 CSS px）。 */
  inspectorResidualHeight: number
  /** 棋盘缩放系数；用于把设计尺寸换算成屏幕尺寸。 */
  scale: number
}

export interface DockAdmissionResult {
  dock: boolean
  /** 不通过时的第一个原因，便于诊断与验收记录。 */
  reason: 'docked' | 'not-desktop' | 'host-too-narrow' | 'host-too-short' | 'inspector-squeezed' | 'scale-invalid'
}

// 用户裁定 2026-12-11：工具面板宽度跟随卡牌详情栏本身，不再用固定宽度门槛卡它；
// 只保留一个窄到不能读数的下限。主宰/阵营仍按 240，设置按 280。
const MIN_HOST_WIDTH: Record<DockAdmissionInput['kind'], number> = { master: 240, faction: 240, settings: 280, tools: 160 }
const MIN_HOST_HEIGHT: Record<DockAdmissionInput['kind'], number> = { master: 240, faction: 240, settings: 300, tools: 200 }
/** 卡牌详情剩余：≥280 设计 px 且 ≥180 屏幕 CSS px。 */
const MIN_INSPECTOR_DESIGN = 280
const MIN_INSPECTOR_SCREEN = 180

export function resolveDockAdmission(input: DockAdmissionInput): DockAdmissionResult {
  if (!(input.scale > 0) || !Number.isFinite(input.scale)) return { dock: false, reason: 'scale-invalid' }
  if (!input.desktopLayout) return { dock: false, reason: 'not-desktop' }
  if (input.hostWidth < MIN_HOST_WIDTH[input.kind]) return { dock: false, reason: 'host-too-narrow' }
  if (input.hostHeight < MIN_HOST_HEIGHT[input.kind]) return { dock: false, reason: 'host-too-short' }
  // 工具面板直接占据该栏，不再要求详情仍剩出空间；其余面板仍按原规则保护卡牌详情。
  if (input.kind !== 'tools')
  {
    const inspectorDesign = input.inspectorResidualHeight / input.scale
    if (input.inspectorResidualHeight < MIN_INSPECTOR_SCREEN || inspectorDesign < MIN_INSPECTOR_DESIGN)
      return { dock: false, reason: 'inspector-squeezed' }
  }
  return { dock: true, reason: 'docked' }
}

/** 原型开关：URL 带 ?docktools=1 时启用，仅用于本批验证，不写任何持久设置。 */
export function dockPrototypeEnabled(search: string): boolean {
  try { return new URLSearchParams(search).has('docktools') } catch { return false }
}
