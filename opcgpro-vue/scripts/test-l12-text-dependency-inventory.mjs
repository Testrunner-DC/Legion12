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

const generatedPlay = readServer('服务端WebSocket/TwelveLegions/L12EffectGeneratedPlay.cs')
const slotFailure = '声明的反击战术覆盖位置已失效；不覆盖、不改选，卡牌保留在原区域'
check(generatedPlay.includes('{reason}' + slotFailure)
  && read('src/l12/game/effectResultPresentation.ts').includes('〈冲田总司〉' + slotFailure),
  '冲田总司的盖伏失败原因必须对应服务端同次选位失败，禁止透传内部原文')
inventory.push('冲田总司盖伏失败 ← L12EffectGeneratedPlay 选位复验')

const s2 = readServer('服务端WebSocket/TwelveLegions/L12S2FactionEffects.cs')
const starter = readServer('服务端WebSocket/TwelveLegions/L12StarterRemainingEffects.cs')
const resources = readServer('服务端WebSocket/TwelveLegions/L12SimpleResourceTriggerEffects.cs')
check(s2.includes('〈荣耀之路〉翻转{flipped}张士气') && s2.includes('已声明士气对象在逆结算后失效')
  && s2.split('AddEvent("morale", item.Controller, "翻转1张士气"').length === 3, '核对普通士气翻为神力的实际数量')
check(starter.includes('雅典娜翻转1张士气') && starter.includes('toGodPower: !morale.IsGodPower'),
  '雅典娜的翻面方向须取自当次可见的牌面')
check(resources.includes('阿塔兰忒阵亡时翻转1张士气') && resources.includes('阿尔忒弥斯将声明的士气翻转为神力'),
  '单段触发的翻面数量不能记成士气增量')
inventory.push('翻面结果 ← L12S2FactionEffects、L12StarterRemainingEffects、L12SimpleResourceTriggerEffects')

const runeReceipts = readServer('服务端WebSocket/TwelveLegions/L12GameEngine.EffectPresentations.cs')
for (const marker of ['符文已满，未增加', '符文 +{actual}，已达上限', '符文 +{actual}'])
  check(runeReceipts.includes(marker), '核对实际符文增量及满额提示：' + marker)
const runeBoard = read('src/l12/game/GameBoard.vue')
check(runeBoard.includes("event.type !== 'effect-activation' && event.type !== 'stack-push'")
  && runeBoard.includes("event.type === 'reveal'") && runeBoard.includes("event.type === 'search'"),
  '发动与入栈中提及展示不能代替真实展示或检索')
inventory.push('符文结果 ← GrantRunesForEffect 的实际增量、部分溢出和已满文案')

const disasters = readServer('服务端WebSocket/TwelveLegions/L12Disasters.cs')
const pair = '掷骰：{State.Players[0].Name} {first}，{State.Players[1].Name} {second}；'
check(disasters.includes(pair + '最低玩家为'), '双方骰点与最低方应来自同一事件')
check(disasters.includes(pair + '平点，双方均为最低玩家，当前回合玩家{State.Players[State.ActivePlayer].Name}先处理，再由{State.Players[other].Name}处理'),
  '历史平点的处理顺序必须从当时的事件读取')
check(actions.includes('进攻时掷骰结果为 {thunderRoll}') && disasters.includes('〈黯陨晨星〉掷骰结果为 {roll}')
  && disasters.includes('〈魔龙降世〉掷骰结果为 {roll}，清除第'), '单骰点数不能与军团名和列号混淆')
inventory.push('骰面与战报 ← L12Disasters.cs 双骰与单骰、L12Actions.cs 进攻检定')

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

// 4) 行动超时提示的措辞必须与服务端计时语义同步（D3）。
// 服务端：准备阶段掉线仍计时、正常阶段掉线冻结（L12RankedClock.cs 的 PlayerConnected 早退），
// 重连用尽即判负。文案一旦说成"仍在计时"或"服务器代为处理"，就是在骗玩家。
const deadlineSource = read('src/l12/game/OperationDeadlineNotice.vue')
// 只检查真正的文案（去掉注释），否则解释性注释本身会触发否定断言。
const deadline = deadlineSource.split('\n').filter(line => !line.trim().startsWith('//')).join('\n')
const rankedClock = readServer('服务端WebSocket/TwelveLegions/L12RankedClock.cs')
check(rankedClock.includes('if (!PlayerConnected(room, index)) continue;'), '服务端必须在正常阶段对掉线玩家冻结行动计时')
check(deadline.includes('本次准备决策仍在计时'), '准备阶段掉线的提示必须说明"准备决策仍在计时"')
check(deadline.includes('你的行动计时已暂停'), '正常阶段掉线的提示必须说明"行动计时已暂停"')
check(deadline.includes('重连时间已用尽，本局将判负'), '重连用尽的提示必须说明判负后果')
check(deadline.includes("compact: '重连超时，将判负'") && deadline.includes("compact: '行动超时，将代为处理'"), '横屏下须区分重连判负与单次操作超时')
check(!deadline.includes('本次行动仍在计时'), '禁止恢复"连接中断仍在计时"这类与服务端相反的措辞')
check(!deadline.includes('服务器代为处理'), '禁止把判负说成"服务器代为处理"')
inventory.push('行动超时提示 ← L12RankedClock 的分阶段计时与判负语义')

console.log('L12 text dependency inventory:')
for (const line of inventory) console.log('  - ' + line)
console.log(`L12 text dependency guard passed: ${assertions} assertions`)
