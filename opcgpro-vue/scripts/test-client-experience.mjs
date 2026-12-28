import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'

const source = readFileSync(new URL('../src/l12/perf/clientPerf.ts', import.meta.url), 'utf8')
const js = ts.transpileModule(source, {
  compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext },
}).outputText
const url = 'data:text/javascript;base64,' + Buffer.from(js).toString('base64')
let clock = 80, frame, busy = false
const payloads = [], listeners = new Map(), session = new Map([['l12-perf-sample', '1']])
const target = {
  addEventListener(type, handler) { assert.ok(!listeners.has(type)); listeners.set(type, handler) },
  removeEventListener(type, handler) { assert.equal(listeners.get(type), handler); listeners.delete(type) },
}
const document = { ...target, hidden: false }
const environment = {
  document, window: target, performance: { now: () => clock },
  requestAnimationFrame(callback) { frame = callback; return 1 },
  cancelAnimationFrame() { frame = undefined },
  sessionStorage: { getItem: key => session.get(key), setItem: (key, value) => session.set(key, value) },
  navigator: { sendBeacon(path, body) {
    assert.equal(path, '/api/perf/client')
    assert.ok(body.size <= 512)
    payloads.push(body)
    return true
  } },
}
const saved = new Map()
for (const [key, value] of Object.entries(environment)) {
  saved.set(key, Object.getOwnPropertyDescriptor(globalThis, key))
  Object.defineProperty(globalThis, key, { configurable: true, value })
}
try {
  const api = await import(url)
  api.initClientPerf()
  api.initClientPerf()
  const detach = api.observeBoardBusy(() => busy)
  const tick = ms => { clock += ms; frame(clock) }
  const flush = async () => { api.flushClientPerf(); return JSON.parse(await payloads.pop().text()) }
  const click = () => {
    listeners.get('click')({ timeStamp: clock, eventPhase: 2 })
    clock += 2
    api.notePendingLockStart()
  }
  async function success(ack, animation) {
    click()
    tick(10)
    clock += ack - 10
    const start = clock
    api.notePendingLockEnd('accepted', start)
    clock += 8
    api.noteClientMessageHandled(start, 256)
    busy = animation > 0
    tick(12)
    busy = false
    if (animation) tick(animation)
    const body = await flush()
    assert.equal(body.v, 2)
    assert.deepEqual(body.outcomes, [1, 0, 0, 0, 0])
    assert.equal(body.pending[0], 1)
    return body.stages.map(row => row.findIndex(Boolean))
  }
  tick(20)
  assert.deepEqual(await success(800, 0), [0, 0, 6, 0, 0, 0, 6])
  assert.deepEqual(await success(40, 800), [0, 0, 1, 0, 0, 6, 6])
  // When the acknowledgement beats the first animation frame, account
  // for the feedback and the state opportunity exactly once on that frame.
  const immediateAck = () => {
    click()
    clock += 4
    const start = clock
    api.notePendingLockEnd('accepted', start)
    clock += 1
    api.noteClientMessageHandled(start, 256)
  }
  const totals = body => body.stages.map(row => row.reduce((sum, n) => sum + n, 0))
  immediateAck()
  tick(76)
  tick(16)
  const combined = await flush()
  assert.deepEqual(totals(combined), [1, 1, 1, 1, 1, 1, 1])
  assert.equal(combined.stages[5][0], 1)
  assert.equal(combined.lost, 0)
  immediateAck()
  immediateAck()
  tick(16)
  const replaced = await flush()
  assert.equal(replaced.lost, 1)
  assert.deepEqual(totals(replaced), [2, 1, 2, 2, 1, 1, 1])
  for (const reason of ['rejected', 'cancelled', 'reconnect']) {
    click()
    api.notePendingLockEnd(reason)
    api.notePendingLockEnd('accepted')
  }
  click()
  tick(30_001)
  const rejected = await flush()
  assert.deepEqual(rejected.outcomes, [0, 1, 1, 1, 1])
  assert.equal(rejected.pending[0], 0)
  assert.ok(rejected.stages.every(row => row.every(x => !x)))
  for (let i = 0; i < 2; i++) {
    document.hidden = true
    listeners.get('visibilitychange')()
    listeners.get('pagehide')()
    clock += 30_000
    document.hidden = false
    listeners.get('visibilitychange')()
    tick(16)
    assert.equal(api.clientPerfState().aggregates.frameMaxMs, 0)
    tick(100)
    const visible = await flush()
    assert.equal(visible.long, 1)
    assert.equal(visible.frameMax, 100)
    assert.deepEqual(visible.visibility, [0, 1])
  }
  for (let i = 0; i < 210; i++) {
    api.noteClientMessageHandled(clock, 64)
    api.flushClientPerf()
  }
  assert.equal(api.clientPerfState().sentBatches, 200)
  assert.equal(listeners.size, 0)
  assert.equal(frame, undefined)
  const reloaded = await import(url + '#reload')
  reloaded.initClientPerf()
  assert.equal(reloaded.clientPerfState().enabled, false)
  detach()
  console.log('PASS client perf: acknowledgement, presentation, outcomes, visibility, foreground block, lifetime cap')
} finally {
  for (const [key, descriptor] of saved) {
    if (descriptor) Object.defineProperty(globalThis, key, descriptor)
    else delete globalThis[key]
  }
}
