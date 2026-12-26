import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import ts from 'typescript'
import { runInNewContext } from 'node:vm'
import { actionPresentationFromEvent } from '../src/l12/game/actionPresentation.ts'

// 2026-12-02：阶段音效从「源码字符串存在」升级为行为断言 + 服务端文案集合比对。
const root = path.resolve(import.meta.dirname, '..')
const serverRoot = path.resolve(root, '..', '服务端WebSocket/TwelveLegions')
const clientSource = fs.readFileSync(path.join(root, 'src/l12/game/actionPresentation.ts'), 'utf8')

// Execute the actual board audio module with deterministic scheduling and a
// suspended device. No test needs to start a physical output device.
const audioModule = ts.transpileModule(fs.readFileSync(path.join(root, 'src/l12/game/useL12ActionAudio.ts'), 'utf8'), {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
}).outputText
function device({ muted = false, volume = 1, hidden = false, failFirst = false, legacy = false } = {}) {
  const events = []
  const prefs = { isMuted: muted, sfxVolume: volume }
  let paint, idle
  class Context {
    constructor() {
      events.push('create')
      if (failFirst) { failFirst = false; throw Error('gesture required') }
      this.state = 'suspended'
    }
    async resume() { events.push('resume'); this.state = 'running' }
  }
  const fakeWindow = {
    AudioContext: Context, requestAnimationFrame(fn) { paint = fn; return 1 },
    cancelAnimationFrame() { paint = undefined },
    requestIdleCallback: legacy ? undefined : fn => { idle = fn; return 2 },
    cancelIdleCallback() { idle = undefined },
  }
  const api = {}
  runInNewContext(audioModule, {
    exports: api, window: fakeWindow, document: { hidden },
    require(name) {
      assert.equal(name, '@/store/audioStore')
      return { useAudioStore: { getState: () => prefs } }
    },
  })
  return { api, events, prefs, paint: () => paint?.(), idle: () => idle?.() }
}
for (const settings of [{ muted: true }, { volume: 0 }, { hidden: true }, { legacy: true }]) {
  const d = device(settings)
  d.api.scheduleL12ActionAudio()
  d.paint(); d.idle()
  assert.deepEqual(d.events, [])
}
for (const afterPaint of [true, false]) {
  const d = device()
  const cancel = d.api.scheduleL12ActionAudio()
  if (afterPaint) d.paint()
  cancel(); d.paint(); d.idle()
  assert.deepEqual(d.events, [])
}
for (const failFirst of [true, false]) {
  const d = device({ failFirst })
  d.api.scheduleL12ActionAudio()
  assert.deepEqual(d.events, [])
  d.paint()
  assert.deepEqual(d.events, [])
  d.idle()
  assert.deepEqual(d.events, ['create'])
  d.api.primeL12ActionAudio()
  d.api.primeL12ActionAudio()
  assert.deepEqual(d.events, failFirst ? ['create', 'create', 'resume'] : ['create', 'resume'])
}
{
  const d = device()
  d.api.scheduleL12ActionAudio()
  d.paint(); d.api.primeL12ActionAudio(); d.idle()
  assert.deepEqual(d.events, ['create', 'resume'])
}
console.log('Board audio idle preparation passed (9 scenarios).')

let assertions = 0
const check = (condition, message) => { assertions += 1; assert.ok(condition, message) }
const event = (type, text, extra = {}) => ({ sequence: 1, type, text, ...extra })

check(actionPresentationFromEvent(event('turn-start', '回合开始'))?.kind === 'turn-start', 'turn-start 事件必须产生 turn-start 演出')
check(actionPresentationFromEvent(event('phase', '进入主要阶段'))?.kind === 'main-phase', '进入主要阶段必须产生 main-phase 演出')
check(actionPresentationFromEvent(event('phase', '执行结束阶段'))?.kind === 'turn-end', '执行结束阶段必须产生 turn-end 演出')
check(actionPresentationFromEvent(event('phase', '未知阶段文案')) === null, '未识别的 phase 文案不得凭空产生演出')
check(actionPresentationFromEvent(event('draw', '抽 1 张')) === null, '抽牌事件不得产生阶段演出')
check(actionPresentationFromEvent(event('move', '骑兵移动', { effectSceneId: 'scene-1' }))?.kind === 'cavalry-move', '带场景的 move 必须产生骑兵位移演出')
check(actionPresentationFromEvent(event('move', '普通移动')) === null, '无场景的 move 不得产生骑兵位移演出')

const move = (hidden, toRow, instanceId='cav') => actionPresentationFromEvent(event('move','可位移一次',{
  effectSceneId:'scene-1',cards:[{instanceId:'cav',cardId:'S01-0002',hidden,name:'佣兵部队'}],
  playerBattlefieldMovement:{facts:[{instanceId,fromRow:0,toRow,fromSlot:0,toSlot:2}]}
})).text
check(move(false,1)==='佣兵部队 · 前排 → 后排', '骑兵只报实际位移')
check(move(false,0)==='佣兵部队 · 前排内位移','同排位移不推断左右视角')
check(move(true,1)==='已位移' && move(false,1,'other')==='已位移','无法确认公开主体时不显示卡名')
const phaseTexts = new Set()
for (const file of fs.readdirSync(serverRoot).filter(name => name.endsWith('.cs'))) {
  const source = fs.readFileSync(path.join(serverRoot, file), 'utf8')
  for (const match of source.matchAll(/AddEvent\(\s*"phase"\s*,[^;]*?"([^"]+)"\s*\)/g)) phaseTexts.add(match[1])
}
check(phaseTexts.size > 0, '未在服务端找到任何 phase 事件，扫描规则可能已失效')
// 已知「有意不单独发声」的阶段切换：这些阶段由左侧阶段轨的推进表达，
// 再加音效会让每回合响五次。它们被显式登记在这里，而不是靠正则漏掉。
// 任何**新增**的 phase 文案都会掉进下面的 unhandled 断言，逼迫做一次分类。
const intentionallySilent = new Set(['执行触发天灾', '执行重置阶段', '执行抽牌阶段', '执行士气阶段'])
const unhandled = [...phaseTexts].filter(text => !clientSource.includes(text) && !intentionallySilent.has(text))
check(unhandled.length === 0, '服务端发出了客户端未识别的 phase 文案：' + unhandled.join(' / ') + '（新增阶段必须同步 actionPresentation.ts 与文本依赖清单）')

console.log('L12 phase audio behaviour passed: ' + assertions + ' assertions; server phase texts=' + [...phaseTexts].join('、'))
