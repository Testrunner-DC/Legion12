import type { ActionEvent } from '../types'

const labels = new Map([
  ['play','打出卡牌'], ['move','移动军团'], ['attack','发起进攻'],
  ['defense','抵挡'], ['effect-decision','效果选择'],
])

// Only project allowlisted kinds. Never forward raw text, hidden targets, or card data.
export function recentOwnActions(events: readonly ActionEvent[] | undefined, you: number) {
  if (you !== 0 && you !== 1) return []
  const actions = new Map<number,string>()
  for (const event of events ?? []) {
    const label = labels.get(event.type)
    if (event.playerIndex !== you || !label || !Number.isSafeInteger(event.sequence) || event.sequence < 1) continue
    actions.set(event.sequence, label)
  }
  return [...actions].sort(([a],[b]) => b-a).slice(0,5).map(([sequence,label]) => ({sequence,label}))
}

export function reviewLocation(round: number, width: number, height: number) {
  const location = Number.isSafeInteger(round) && round > 0 ? ` · 第 ${round} 回合结束` : ''
  return `对局结果${location} · 视口 ${Math.round(width)} × ${Math.round(height)}`
}
