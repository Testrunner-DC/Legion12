import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'

// PLAY 收口：客户端仍有几处必须读服务端文案（战斗伤害数字、阶段切换）才能决定演出。
// 这类耦合无法在客户端单方面消除，但可以让它**变脆**：服务端一改文案，这里立刻红，
// 而不是等玩家发现伤害浮标或阶段音效悄悄消失。每条登记项都要写明服务端出处。

const root = path.resolve(import.meta.dirname, '..')
const read = relative => fs.readFileSync(path.join(root, relative), 'utf8')
const readServer = relative => fs.readFileSync(path.resolve(root, '..', relative), 'utf8')

let assertions = 0
const check = (condition, message) => { assertions += 1; assert.ok(condition, message) }

const combat = read('src/l12/game/CombatMotionPresentationLayer.vue')
const actionPresentation = read('src/l12/game/actionPresentation.ts')
const actions = readServer('服务端WebSocket/TwelveLegions/L12Actions.cs')
const engine = readServer('服务端WebSocket/TwelveLegions/L12GameEngine.cs')
const gmCommands = readServer('服务端WebSocket/TwelveLegions/L12GmCommands.cs')
const prompts = readServer('服务端WebSocket/TwelveLegions/L12PromptsAndSetup.cs')

const inventory = []

check(combat.includes('点战斗伤害'), '战斗层必须仍按「造成 N 点战斗伤害」取伤害数字')
check(combat.includes('以当前兵力'), '战斗层必须仍按「防守军团以当前兵力 N 反击」取反击数字')
check(combat.includes('进攻无损'), '战斗层必须仍识别「进攻无损」分支')
check(actions.includes('点战斗伤害'), '服务端必须仍输出「点战斗伤害」文案（L12Actions.cs）')
check(actions.includes('进攻无损'), '服务端必须仍输出「进攻无损」分支文案（L12Actions.cs）')
check(actions.includes('以当前兵力'), '服务端必须仍输出「以当前兵力 N 反击」文案（L12Actions.cs）')
inventory.push('战斗伤害浮标 ← L12Actions.cs 的两条战斗文案（进攻无损 / 常规反击）')

check(actionPresentation.includes('进入主要阶段'), '阶段音效必须仍以「进入主要阶段」判定')
check(actionPresentation.includes('执行结束阶段'), '阶段音效必须仍以「执行结束阶段」判定')
check(engine.includes('进入主要阶段') && engine.includes('执行结束阶段'), 'L12GameEngine 必须同时保留两条阶段文案')
check(gmCommands.includes('进入主要阶段') || prompts.includes('执行结束阶段'), 'GM/开场路径至少要保留一条阶段文案，否则客户端阶段判定会失真')
inventory.push('阶段音效 ← L12GameEngine / L12GmCommands / L12PromptsAndSetup 的 phase 文案')

check(combat.includes("event.playerDeparture?.cause === 'card-effect'"), '阵亡显示必须继续使用 playerDeparture 权威事实')
check(!combat.includes("event.text.includes('阵亡"), '阵亡判定不得回退到文案解析')
inventory.push('阵亡标签 ← playerDeparture（已结构化，禁止回退）')

console.log('L12 text dependency inventory:')
for (const line of inventory) console.log('  - ' + line)
console.log(`L12 text dependency guard passed: ${assertions} assertions`)
