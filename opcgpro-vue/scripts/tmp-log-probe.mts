import { projectLog } from '../src/l12/game/logViewModel.ts'

const card = (name) => ({ instanceId: 'c-' + name, name, hidden: false })
const ev = (sequence, type, text, extra = {}) => ({ sequence, type, text, playerIndex: 0, cards: [], ...extra })
const show = (label, events) => {
  const rows = projectLog(events, 0, [], false)
  const out = rows.map(row => row.kind === 'line'
    ? (row.parts || []).map(p => p.text).join('') + (row.detail && row.detail.length ? ' [+' + row.detail.length + ']' : '')
    : row.kind)
  console.log(label + ' => ' + JSON.stringify(out))
}

const g = 'play:4'
show('A 效果独立', [
  ev(1, 'turn-start', '第 1 回合 · 下方回合'),
  ev(4, 'play', '下方打出《伊丽莎白·都铎》', { cards: [card('伊丽莎白·都铎')], playerLogGroupId: g }),
  ev(5, 'effect', '《伊丽莎白·都铎》：符文变化 +1符文', { playerLogGroupId: g }),
  ev(6, 'draw', '抽取 1 张牌', { playerLogGroupId: g }),
  ev(7, 'effect-failed', '效果未能完成；原因：没有匹配的结算流程', { playerLogGroupId: g }),
])

show('B 过程词', [
  ev(10, 'play', '下方打出《加拉哈德》', { cards: [card('加拉哈德')], playerLogGroupId: 'play:10' }),
  ev(11, 'effect', '《加拉哈德》：试炼 0→2 并发动登场时效果，推进试炼', { playerLogGroupId: 'play:10' }),
])

show('C 回合宣告不并入', [
  ev(20, 'play', '下方打出《侍从骑士》', { cards: [card('侍从骑士')], playerLogGroupId: 'play:20' }),
  ev(21, 'morale', '回合开始时追加 2 张士气', { playerLogGroupId: 'play:20' }),
])

show('D 跨行去重', [
  ev(30, 'play', '下方打出《白起》', { cards: [card('白起')], playerLogGroupId: 'play:30' }),
  ev(31, 'draw', '抽取 1 张牌', { playerLogGroupId: 'play:30' }),
  ev(32, 'draw', '抽取 1 张牌'),
])