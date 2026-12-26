import assert from 'node:assert/strict'
import { runInNewContext } from 'node:vm'
import { readFileSync } from 'node:fs'
import { measureBattleFrames, snapshotLimit } from './measure-battle-frames.mjs'
import { summarizeAppend } from './trace-battle-appends.mjs'

const entry = (name, ts, dur, tid = 1) => ({ pid: 5, tid, name, ts, dur })
const marks = ['start', 'flush', 'end'].map((phase, index) => entry('l12-lab-long-' + phase, index * 10000))
const engine = readFileSync(new URL('../../服务端WebSocket/TwelveLegions/L12GameEngine.cs', import.meta.url), 'utf8')
assert.equal(Number(engine.match(/const int MaximumSnapshotEvents\s*=\s*(\d+);/)?.[1]), snapshotLimit)
assert.equal(snapshotLimit % 4, 0, 'rolling samples use complete action groups')
for (const kind of ['rolling-combat', 'rolling-chain']) {
  const shifted = marks.map(m => ({ ...m, name: m.name.replace('long-', kind + '-') }))
  assert.equal(summarizeAppend([...marks, ...shifted], kind).flush.windowMs, 10)
}
const result = summarizeAppend([
  ...marks,
  entry('RunMicrotasks', 2500, 10000),
  entry('FunctionCall', -500, 4000),
  entry('Layout', 8500, 4000),
  entry('UpdateLayoutTree', 8000, 500),
  entry('Paint', 19000, 2000),
  entry('PrePaint', 18500, 1000),
  entry('Layout', 0, 20000, 2),
  { ...entry('Paint', 0, 20000), pid: 6 },
  entry('other', 0, 20000),
], 'long')
assert.deepEqual(result, {
  kind: 'long',
  flush: { windowMs: 10, callbacksMs: 10, styleMs: 0.5, layoutMs: 1.5, paintMs: 0, observedMs: 10 },
  after: { windowMs: 10, callbacksMs: 2.5, styleMs: 0, layoutMs: 2.5, paintMs: 1.5, observedMs: 4 },
})
const mount = marks.map(m => ({ ...m, name: m.name.replace('long-', 'long-mount-'), ts: m.ts + 30000 }))
const both = [...marks, ...mount, entry('Layout', 39000, 3000)]
assert.equal(summarizeAppend(both, 'long').after.layoutMs, 0)
assert.equal(summarizeAppend(both, 'long', true).flush.layoutMs, 1)
assert.equal(summarizeAppend(both, 'long', true).after.layoutMs, 2)
assert.throws(() => summarizeAppend(marks, 'long', true))
assert.throws(() => summarizeAppend(mount, 'long'))
assert.throws(() => summarizeAppend(marks.slice(1), 'long'))
assert.throws(() => summarizeAppend([...marks, marks[1]], 'long'))
assert.throws(() => summarizeAppend([marks[0], { ...marks[1], tid: 2 }, marks[2]], 'long'))
assert.throws(() => summarizeAppend([marks[0], { ...marks[1], ts: 30000 }, marks[2]], 'long'))
// Exercise the browser callback without a browser. Reject mislabeled samples
// before the first DOM read, including a real-time board left in read-only mode.
function fakePage(applied, props) {
  return { evaluate: (callback, settings) => runInNewContext('(' + callback + ')(settings)', {
    settings, performance, requestAnimationFrame: fn => fn(),
    PerformanceObserver: { supportedEntryTypes: [] },
    document: {
      documentElement: { dataset: { l12Viewport: 'landscape' } },
      querySelector: () => true, getElementById: () => true,
    },
    window: {
      pair: { motion: () => applied },
      replayLab: () => ({
        show() {}, nextTick() {}, dispose() {}, boardProps: () => props,
      }),
    },
  }) }
}
for (const [mode, motion] of [['fast', 'fast'], ['live', 'unknown']])
  await assert.rejects(measureBattleFrames(null, false, mode, motion), /Invalid battle measurement/)
await assert.rejects(measureBattleFrames(fakePage('standard'), false, 'live', 'fast'), /Unexpected motion/)
for (const [mode, readOnly, replayPlaybackSpeed] of [
  ['live', true, null], ['live', false, 2], ['replay', false, 2], ['replay', true, null],
]) {
  const page = fakePage('fast', { readOnly, replayPlaybackSpeed })
  await assert.rejects(measureBattleFrames(page, false, mode, 'fast'), /Unexpected board timing/)
}
console.log('Battle append timing checks passed')
