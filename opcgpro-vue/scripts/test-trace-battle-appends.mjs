import assert from 'node:assert/strict'
import { summarizeAppend } from './trace-battle-appends.mjs'

const entry = (name, ts, dur, tid = 1) => ({ pid: 5, tid, name, ts, dur })
const marks = ['start', 'flush', 'end'].map((phase, index) => entry('l12-lab-long-' + phase, index * 10000))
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
assert.throws(() => summarizeAppend(marks.slice(1), 'long'))
assert.throws(() => summarizeAppend([...marks, marks[1]], 'long'))
assert.throws(() => summarizeAppend([marks[0], { ...marks[1], tid: 2 }, marks[2]], 'long'))
assert.throws(() => summarizeAppend([marks[0], { ...marks[1], ts: 30000 }, marks[2]], 'long'))
console.log('Battle append timing checks passed')
