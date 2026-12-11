import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'

// EFF-07 守卫：事件类型是自由字符串，"新事件忘了做演出"会反复发生。
// 这里把服务端实际发射的类型与前端决策台账对账：新增类型若没在台账里表态就失败，
// 从而把"漏展示"变成一次必须显式做出的决定，而不是靠玩家投诉发现。

const front = path.resolve(import.meta.dirname, '..')
const repo = path.resolve(front, '..')
const serverRoot = path.join(repo, '服务端WebSocket', 'TwelveLegions')
const catalogPath = path.join(front, 'src/l12/game/eventPresentationCatalog.ts')

const serverTypes = new Set()
const patterns = [/AddEvent\(\s*"([a-z0-9-]+)"/g, /AddPlayerLogEvent\(\s*"([a-z0-9-]+)"/g, /eventType"\s*,\s*"([a-z0-9-]+)"/g]
for (const file of fs.readdirSync(serverRoot).filter(name => name.endsWith('.cs'))) {
  const source = fs.readFileSync(path.join(serverRoot, file), 'utf8')
  for (const pattern of patterns) {
    let match
    while ((match = pattern.exec(source))) serverTypes.add(match[1])
  }
}
assert.ok(serverTypes.size > 50, '服务端事件类型提取失败：只找到 ' + serverTypes.size + ' 个')

const catalogSource = fs.readFileSync(catalogPath, 'utf8')
const entries = [...catalogSource.matchAll(/^\s*'([a-z0-9-]+)':\s*'([a-z-]+)',/gm)].map(match => [match[1], match[2]])
assert.ok(entries.length > 50, '台账条目解析失败：只读到 ' + entries.length + ' 条')
const catalog = new Map(entries)

// 'continuous' 自 2026-12-11 起服务端不再发射（内部计数行已剔除）；旧记录/回放里仍可能出现该类型，
// 因此保留台账条目但标注为 client-only，不再要求服务端发射。
const clientOnly = new Set(['effect-result', 'effect-announced', 'search', 'continuous'])
const missing = [...serverTypes].filter(type => !catalog.has(type)).sort()
assert.deepEqual(missing, [], '这些服务端事件类型还没在 eventPresentationCatalog 里表态：' + missing.join(', '))

const channels = new Set(['zone-movement', 'draw-flight', 'deck-pulse', 'combat-motion', 'dice', 'public-reveal', 'board-state', 'log-only'])
assert.deepEqual(entries.filter(([, channel]) => !channels.has(channel)).map(([type]) => type), [], '台账里出现了未知通道')

const orphan = entries.filter(([type]) => !serverTypes.has(type) && !clientOnly.has(type)).map(([type]) => type)
assert.deepEqual(orphan, [], '台账里有服务端已不再发射的类型（应删掉或改为 client-only）：' + orphan.join(', '))

// 每条通道都要有真实的实现来源，否则台账会变成"写了就算"的空头支票。
const layerFor = {
  'zone-movement': ['src/l12/game/ZoneMovementPresentationLayer.vue', "event.type === '"],
  'draw-flight': ['src/l12/game/DrawFlightLayer.vue', "event.type !== 'draw'"],
  'deck-pulse': ['src/l12/game/DeckPulseLayer.vue', "event.type !== 'shuffle'"],
  'combat-motion': ['src/l12/game/CombatMotionPresentationLayer.vue', "event.type === '"],
}
for (const [channel, [file, needle]] of Object.entries(layerFor)) {
  const source = fs.readFileSync(path.join(front, file), 'utf8')
  assert.ok(source.includes(needle), channel + ' 通道的实现来源缺少预期标记：' + file)
}
const zoneSource = fs.readFileSync(path.join(front, 'src/l12/game/ZoneMovementPresentationLayer.vue'), 'utf8')
const unimplemented = entries.filter(([, channel]) => channel === 'zone-movement')
  .map(([type]) => type)
  .filter(type => !zoneSource.includes("event.type === '" + type + "'"))
assert.deepEqual(unimplemented, [], '标为位移通道但位移层没有实现：' + unimplemented.join(', '))
const combatSource = fs.readFileSync(path.join(front, 'src/l12/game/CombatMotionPresentationLayer.vue'), 'utf8')
const combatMissing = entries.filter(([, channel]) => channel === 'combat-motion')
  .map(([type]) => type)
  .filter(type => !combatSource.includes("event.type === '" + type + "'"))
assert.deepEqual(combatMissing, [], '标为战斗动作通道但该层没有实现：' + combatMissing.join(', '))

const pulseLayer = fs.readFileSync(path.join(front, 'src/l12/game/DeckPulseLayer.vue'), 'utf8')
assert.ok(pulseLayer.includes("event.type !== 'shuffle' && event.type !== 'reorder'"), '牌库脉冲层只处理洗切/重排')
assert.ok(!/cardId|imageUrl/.test(pulseLayer), '牌库脉冲层不得读取任何牌面身份')
const drawLayer = fs.readFileSync(path.join(front, 'src/l12/game/DrawFlightLayer.vue'), 'utf8')
assert.ok(drawLayer.includes("event.type !== 'draw'"), '抽牌专用图层必须只处理 draw 事件')
assert.ok(!zoneSource.includes("event.type === 'draw'"), '抽牌不得再回到单槽位移层，否则连抽会串行')

console.log('L12 event presentation catalog passed: ' + entries.length + ' entries covering '
  + serverTypes.size + ' server event types, no unstated type')
