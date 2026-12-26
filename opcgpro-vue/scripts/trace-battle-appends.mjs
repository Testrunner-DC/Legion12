// Synthetic loopback only. Filter at collection time, never export trace
// arguments, script names, page data or raw events. Times are in microseconds.
import assert from 'node:assert/strict'

const names = new Set(['FunctionCall', 'RunMicrotasks', 'FireAnimationFrame', 'TimerFire',
  'EvaluateScript', 'UpdateLayoutTree', 'Layout', 'PrePaint', 'Paint'])
const marker = /^l12-lab-(combat|chain|long|rolling-combat|rolling-chain)-(?:mount-)?(start|flush|end)$/
const ms = us => Math.round(us / 10) / 100

// Entries can nest, especially when a script forces synchronous layout.
// Within a category count each instant only once. Do not add categories.
function covered(events, start, end, filter) {
  let cursor = start, total = 0
  for (const { name, ts, dur } of events) {
    if (!filter(name) || ts >= end) continue
    const until = Math.min(end, ts + dur)
    total += Math.max(0, until - Math.max(cursor, ts))
    cursor = Math.max(cursor, until)
  }
  return ms(total)
}

// Mount runs from publishing a synthetic board through Vue's flush to the
// next frame callback. It is not a measurement of screen presentation.
export function summarizeAppend(entries, kind, mount = false) {
  const prefix = 'l12-lab-' + kind + (mount ? '-mount-' : '-')
  const [start, flush, end] = ['start', 'flush', 'end'].map(key => {
    const events = entries.filter(e => e.name === prefix + key)
    assert.equal(events.length, 1, 'Missing or duplicate synthetic mark')
    return events[0]
  })
  assert.ok(start.ts <= flush.ts && flush.ts <= end.ts)
  const local = e => e.pid === start.pid && e.tid === start.tid
  assert.ok(local(flush) && local(end))
  const events = entries.filter(e => local(e) && e.dur > 0 && e.ts < end.ts && e.ts + e.dur > start.ts)
    .sort((a, b) => a.ts - b.ts)
  const phase = (from, to) => ({
    windowMs: ms(to - from),
    callbacksMs: covered(events, from, to, n =>
      ['FunctionCall', 'RunMicrotasks', 'FireAnimationFrame', 'TimerFire', 'EvaluateScript'].includes(n)),
    styleMs: covered(events, from, to, n => n === 'UpdateLayoutTree'),
    layoutMs: covered(events, from, to, n => n === 'Layout'),
    paintMs: covered(events, from, to, n => n === 'PrePaint' || n === 'Paint'),
    observedMs: covered(events, from, to, n => names.has(n)),
  })
  return { kind, flush: phase(start.ts, flush.ts), after: phase(flush.ts, end.ts) }
}

export async function traceAppends(page, measure, existing) {
  const session = existing ?? await page.context().newCDPSession(page)
  const rounds = [], mounts = []
  let hashes
  try {
    for (let i = 0; i < 6; i++) {
      const entries = []
      const collect = ({ value }) => {
        for (const { pid, tid, name, ts, dur, ph } of value) {
          if ((ph === 'X' && names.has(name)) || marker.test(name))
            entries.push({ pid, tid, name, ts, dur })
        }
      }
      session.on('Tracing.dataCollected', collect)
      await session.send('Tracing.start', {
        categories: 'devtools.timeline,blink.user_timing', transferMode: 'ReportEvents',
      })
      let rows
      try {
        rows = await measure(page, true)
      } finally {
        const done = new Promise(resolve => session.once('Tracing.tracingComplete', resolve))
        await session.send('Tracing.end')
        const result = await done
        session.off('Tracing.dataCollected', collect)
        assert.ok(!result.dataLossOccurred, 'Trace buffer overflow')
      }
      const current = rows.map(row => row.logHash)
      hashes ??= current
      assert.deepEqual(current, hashes)
      if (i) {
        rounds.push(rows.map(row => ({
          ...summarizeAppend(entries, row.kind),
          logViewportReads: row.logViewportReads, secondFrameMs: row.secondFrameMs,
        })))
        mounts.push(rows.map(row => summarizeAppend(entries, row.kind, true)))
      }
    }
    return { rounds, mounts, hashes }
  } finally {
    if (!existing) await session.detach()
  }
}
