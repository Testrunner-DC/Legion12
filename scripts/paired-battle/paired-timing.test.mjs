import assert from 'node:assert/strict'
import test from 'node:test'
import { EventEmitter } from 'node:events'
import { startPairedTiming, summarizeSeat } from './paired-timing.mjs'

const seat = (role, pid) => ['Publish', 'Tick', 'Frame', 'Free'].map((key, i) => ({
  name: 'l12-pair-' + role + '-' + key, pid, tid: 3, ts: i * 5000, tts: pid * i * 500,
}))
const marks = [...seat('actor', 1), ...seat('peer', 2)]
const plain = { stages: {} }
const ready = { stages: { AnimationReady: 100 } }
const animation = { ...marks[0], name: 'l12-pair-actor-AnimationReady', ts: 9000, tts: 850 }
test('Independent thread clocks, overlapping optional animation and numeric-only output', () => {
  const entries = [...marks, animation]
  assert.deepEqual(summarizeSeat(entries, 'actor', ready), {
    actorPublishToTickMs: 5, actorPublishToTickCpuMs: 0.5,
    actorTickToFrameMs: 5, actorTickToFrameCpuMs: 0.5,
    actorFrameToFreeMs: 5, actorFrameToFreeCpuMs: 0.5,
    actorPublishToAnimationReadyMs: 9, actorPublishToAnimationReadyCpuMs: 0.85,
  })
  const peer = summarizeSeat(entries, 'peer', plain)
  assert.equal(peer.peerPublishToTickCpuMs, 1)
  assert.equal(Object.keys(peer).length, 6)
})

test('Do not substitute a missing clock, mix threads or accept missing/ambiguous events', () => {
  for (const change of [{ pid: 4 }, { tid: 5 }, { tts: undefined }, { tts: 1100 }, { ts: 11000 }])
    assert.throws(() => summarizeSeat(marks.with(1, { ...marks[1], ...change }), 'actor', plain))
  assert.throws(() => summarizeSeat(marks.slice(1), 'actor', plain))
  assert.throws(() => summarizeSeat([...marks, marks[0]], 'actor', plain))
  assert.throws(() => summarizeSeat(marks, 'actor', ready))
})

test('A lost buffer fails the sample and releases the browser session', async () => {
  const session = new EventEmitter()
  let detached = false
  session.send = async method => {
    if (method === 'Tracing.end') {
      session.emit('Tracing.dataCollected', { value: marks })
      session.emit('Tracing.tracingComplete', { dataLossOccurred: true })
    }
  }
  session.detach = async () => { detached = true }
  const stop = await startPairedTiming({ newBrowserCDPSession: async () => session })
  await assert.rejects(stop(plain, plain), /buffer loss/)
  assert.ok(detached)
})

test('Reading budgets, natural expiry, cancellation and incomplete reveals are distinct', () => {
  const started = { phase: 'started', at: 1, budget: 1650 }
  const elapsed = { phase: 'elapsed', at: 1655 }
  const released = { phase: 'released', at: 1800 }
  const check = reveals => summarizeSeat(marks, 'peer', { stages: {}, reveals })
  const summary = check([started, elapsed, released, { ...started, at: 2000 }, { ...released, at: 2050 }])
  assert.equal(summary.peerReveal0BudgetMs, 1650)
  assert.equal(summary.peerReveal0TimerMs, 1654)
  assert.equal(summary.peerReveal0ExitMs, 145)
  assert.equal(summary.peerReveal1Cancelled, 1)
  assert.equal(summary.peerReveal1TimerMs, undefined)
  for (const events of [[started], [elapsed], [released], [started, elapsed, elapsed], [started, elapsed, { ...released, at: 2 }]])
    assert.throws(() => check(events))
})
