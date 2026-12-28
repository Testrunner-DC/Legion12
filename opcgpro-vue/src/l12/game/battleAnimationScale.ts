// Settings write these three values directly on the root. Reading the computed
// style during a Vue update can flush pending style changes across the board.
// Keep the existing timer fallback for off (CSS hides the actual animation).
export function battleTimerScale(root = document.documentElement) {
  const name = '--l12-animation-scale'
  const inline = root.style.getPropertyValue(name)
  if (inline === '1' || inline === '0') return 1
  if (inline === '.55' || inline === '0.55') return .55
  const value = Number.parseFloat(getComputedStyle(root).getPropertyValue(name))
  return Number.isFinite(value) && value > 0 ? value : 1
}
