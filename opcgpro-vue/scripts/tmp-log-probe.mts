import { projectLog } from '../src/l12/game/logViewModel.ts'

const card = (name) => ({ instanceId: 'c-' + name, name, hidden: false })
const ev = (sequence, type, text, extra = {}) => ({ sequence, type, text, playerIndex: 0, cards: [], ...extra })

// 同一次操作：play + 结算细节共享 playerLogGroupId，用于验证摘要规则
const g = 'play:4'
const events = [
  ev(1, 'turn-start', '第 1 回合 · 下方回合'),
  ev(4, 'play', '下方打出《伊丽莎白·都铎》', { cards: [card('伊丽莎白·都铎')], playerLogGroupId: g }),
  ev(5, 'effect', '《伊丽莎白·都铎》：符文变化 +1符文', { playerLogGroupId: g }),
  ev(6, 'draw', '抽取 1 张牌', { playerLogGroupId: g }),
  ev(7, 'effect-failed', '效果未能完成；原因：没有匹配的结算流程', { playerLogGroupId: g }),
]
const rows = projectLog(events, 0, [], false)
const out = rows.map(row => row.kind === 'line'
  ? { text: (row.parts || []).map(p => p.text).join(''), detail: (row.detail || []).length }
  : { kind: row.kind })
console.log(JSON.stringify(out, null, 1))