import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { battleTimerScale } from '../src/l12/game/battleAnimationScale.ts'

// Real timer helper, including a preference change during one session.
let inlineScale = '1'
const node = { style: { getPropertyValue: key => {
  assert.equal(key, '--l12-animation-scale')
  return inlineScale
} } }
const originalStyle = Object.getOwnPropertyDescriptor(globalThis, 'getComputedStyle')
let computedReads = 0
try {
  globalThis.getComputedStyle = root => {
    assert.equal(root, node)
    computedReads++
    return { getPropertyValue: () => inlineScale === 'var(--theme)' ? '.75' : inlineScale }
  }
  for (const [value, expected] of [['1', 1], ['.55', .55], ['0', 1], ['0.55', .55], ['1', 1]]) {
    inlineScale = value
    assert.equal(battleTimerScale(node), expected)
  }
  assert.equal(computedReads, 0)
  for (const [value, expected] of [['var(--theme)', .75], ['', 1], ['-1', 1], ['invalid', 1]]) {
    inlineScale = value
    assert.equal(battleTimerScale(node), expected)
  }
  assert.equal(computedReads, 4)
} finally {
  if (originalStyle) Object.defineProperty(globalThis, 'getComputedStyle', originalStyle)
  else delete globalThis.getComputedStyle
}

// 2026-12-01 演出批次的守卫：把"只吃权威字段""隐藏信息不泄漏""不恢复 14px 下限""可跳过"四条
// 契约钉在源码上，避免后续改动把这些行为悄悄退回去。只看源码形状与显式反例，不做语义猜测。

const root = path.resolve(import.meta.dirname, '..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
let assertions = 0
const check = (condition, message) => { assertions += 1; assert.ok(condition, message) }

const troops = read('src/l12/game/TroopsDeltaFloats.vue')
check(troops.includes('event.playerTroopsModifier'), '战力浮标必须只消费 playerTroopsModifier 权威字段')
check(!/event\.text|effectText/.test(troops), '战力浮标不得解析事件文本推断数值')
check(troops.includes('data-ui-contract="troops-delta-float"'), '战力浮标必须保留契约属性')
check(troops.includes('html[data-l12-animation="off"]'), '战力浮标必须在关动画时关闭')
check(!troops.includes('prefers-reduced-motion'), '对局组件不得自带 prefers-reduced-motion 覆盖')
check(troops.includes('onBeforeUnmount(clearFloats)'), '战力浮标必须在卸载时清理定时器')

const board = read('src/l12/game/GameBoard.vue')
check(board.includes('<TroopsDeltaFloats'), 'GameBoard 必须挂载战力浮标层')
check(board.includes('mergedLive.length <= 4'), '同批并入必须保留卡片数上限')
check(/playerLogGroupId/.test(board), '同批并排必须按服务端分组键合并')

const playerMat = read('src/l12/game/PlayerMat.vue')
check(playerMat.includes('masterHpDelta'), '主宰血量变化必须有可见反馈')
check(playerMat.includes('useCountDelta'), '牌库/墓地/士气变化必须走统一的数值差通道')
check(/\.value-delta\{[^}]*font-size:var\(--l12-board-copy/.test(playerMat), '数值浮标必须使用语义字号令牌而不是固定像素')
check(!playerMat.includes('prefers-reduced-motion'), '对局组件不得自带 prefers-reduced-motion 覆盖')
check(playerMat.includes('html[data-l12-animation="off"]'), 'PlayerMat 必须以显式 off 选择器关断')

const zone = read('src/l12/game/ZoneMovementPresentationLayer.vue')
const drawLayer = read('src/l12/game/DrawFlightLayer.vue')
const pulseLayer = read('src/l12/game/DeckPulseLayer.vue')
for (const [name, source] of [['TroopsDeltaFloats', troops], ['DrawFlightLayer', drawLayer], ['DeckPulseLayer', pulseLayer]]) {
  check(source.includes('let cursor = -1'), name + ' 必须用 -1 表示"未建立基线"')
  check(source.includes('if (cursor < 0)'), name + ' 首次挂载必须先取基线，不得补播 recentEvents 里的历史事件')
  check(!/cursor = 0\b/.test(source), name + ' 不得把 cursor 初始化成 0（会把历史事件补播）')
}
check(drawLayer.includes("event.type !== 'draw'"), '抽牌必须由专用并行图层处理')
check(!zone.includes("event.type === 'draw'"), '抽牌不得回到单槽位移层（会让连抽串行）')
check(drawLayer.includes('data-ui-contract="draw-flight-back"'), '抽牌飞行必须保留契约属性')
check(drawLayer.includes('html[data-l12-animation="off"]'), '抽牌飞行必须在关动画时关闭')
check(!/cardId|imageUrl/.test(drawLayer), '抽牌飞行不得读取卡面身份：只画卡背')

check(drawLayer.includes('acquireAuthoritativeCardVisibility(target)') && drawLayer.includes('release()')
  && drawLayer.includes('@animationend.self=') && drawLayer.includes('@animationcancel.self=')
  && drawLayer.includes('onBeforeUnmount(clearFlights)'), '抽牌飞行时只遮新增落点，完成、中断和卸载均需还原')
check(drawLayer.includes('targets.length !== sequences.length') && drawLayer.includes('!before.includes(node)')
  && drawLayer.includes('props.synchronizing'), '重连与混合手牌变化不猜测抽牌落点')
check(board.indexOf('<ZoneMovementPresentationLayer') >= 0
  && board.indexOf('<ZoneMovementPresentationLayer') < board.indexOf('<PlayerMat')
  && board.indexOf('<CardStateTransitionLayer') >= 0
  && board.indexOf('<CardStateTransitionLayer') < board.indexOf('<PlayerMat'),
  '移区和横置必须在双方区域重绘前抓取旧卡面')
check(['library','graveyard','master'].every(zone => playerMat.includes('movingFaces?.' + zone))
  && playerMat.includes('.pile.face-in-motion > .pile-card')
  && playerMat.includes('.master-column.face-in-motion .master-visual-body')
  && board.split(':moving-faces="').length === 3, '双方牌库、墓地与主宰区只遮移动实体的卡图')

const projection = read('src/l12/game/visualTransitionProjection.ts')
const publicFaceBody = projection.slice(projection.indexOf('export function isAuthoritativePublicFaceMovement'),
  projection.indexOf('export function isMovementCardConcealed'))
check(!publicFaceBody.includes("'draw'"), '抽牌不得被当作公开正面：否则抽到的牌会对对手泄漏')
check(projection.includes("if (from === 'library') return true"), '牌库来源一律视为隐藏，抽牌只播卡背')

const combatLayer = read('src/l12/game/CombatMotionPresentationLayer.vue')
const projection2 = read('src/l12/game/visualTransitionProjection.ts')
check(combatLayer.includes("event.playerDeparture?.code === 'defeat'"), '阵亡判定必须消费权威 playerDeparture 事实')
check(projection2.includes("event.playerDeparture?.code === 'defeat'"), '离场谓词必须消费权威 playerDeparture 事实')
check(!/阵亡\(\?:（等待触发完成后进入墓地）\)\?/.test(combatLayer), '战斗层不得回到阵亡文本正则')
check(!/即将阵亡\|代替承受/.test(projection2), '投影层不得回到替代文本正则')
check(!/阵亡\|击杀\|兵力不高于0/.test(projection2), '投影层不得用文本猜阵亡')

const victory = read('src/l12/game/OsirisVictorySequence.vue')
check(victory.includes('data-ui-contract="osiris-victory-skip"'), '胜利序列必须提供跳过入口')
check(victory.includes('timers.push(setTimeout(finish, 7000))'), '胜利序列必须保留 7000 ms 上限')
check(victory.includes("dataset.l12Animation === 'off'"), '关动画时胜利序列必须立即收束')

const cueSource = read('src/l12/game/useL12ActionAudio.ts')
check(cueSource.includes('export function playL12EventCue'), '事件音效必须走统一出口 playL12EventCue')
check(/CUE_MERGE_MS = 120/.test(cueSource), '同类事件音效必须在 120 ms 内合并')
check(/case 'draw'/.test(cueSource) && /case 'play'/.test(cueSource) && /case 'hit'/.test(cueSource) && /case 'defeat'/.test(cueSource), '四类事件音效都必须有独立音色')
check(!/https?:\/\//.test(cueSource), '事件音效必须是本地程序化合成，不得引入网络音频资源')

const eventAudio = read('src/l12/game/useL12EventAudio.ts')
// The server serialises L12FieldLeaveKind with its member name ("Defeat"), so the old
// lowercase literal never matched; the cue now reads that authoritative fact directly.
check(eventAudio.includes('isDefeatLeave(departure?.code)') && /\^defeat\$/i.test(eventAudio),
  '阵亡音效必须只吃权威阵亡事实')
check(eventAudio.includes('playerTroopsModifier?.troopsDelta'), '受击音效必须只吃权威战力变化字段')
check(!/event\.text|effectText/.test(eventAudio), '事件音效不得解析事件文本')
check(board.includes('useL12EventAudio('), 'GameBoard 必须挂载事件音效映射')
check(/sequence > cursor/.test(eventAudio), '事件音效必须只处理本次新增事件，重连快照不得重复发声')

const motionSource = read('src/l12/motion.css')
check(/--l12-ease-standard: cubic-bezier\(\.22, 1, \.36, 1\)/.test(motionSource), '标准缓动必须由 --l12-ease-standard 令牌定义')
const standardEasing = motionSource.match(/--l12-ease-standard:\s*([^;]+);/)?.[1]
for (const layer of ['CardStateTransitionLayer', 'ZoneMovementPresentationLayer']) {
  const source = read(`src/l12/game/${layer}.vue`)
  check(Boolean(standardEasing) && source.includes(standardEasing), `${layer} 的 WAAPI 必须使用与 --l12-ease-standard 一致的已解析曲线`)
  check(!/\beasing\s*:[^,\n]*\bvar\s*\(/.test(source), `${layer} 不得把 CSS var() 直接传给 WAAPI`)
}

console.log(`L12 delta feedback contracts passed: ${assertions} assertions`)
