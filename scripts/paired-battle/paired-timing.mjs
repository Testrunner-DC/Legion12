import assert from 'node:assert/strict'

// Browser-wide user timing only. Both pages share the trace, never a clock
// subtraction. Do not open/detach a second emulation session on either page.
const marker = /^l12-pair-(actor|peer)-(Publish|Tick|Frame|AnimationReady|Free)$/

export async function startPairedTiming(browser) {
  const session = await browser.newBrowserCDPSession()
  const marks = []
  session.on('Tracing.dataCollected', ({ value }) => {
    for (const { name, pid, tid, ts, tts } of value) {
      if (marker.test(name)) marks.push({ name, pid, tid, ts, tts })
    }
  })
  try {
    await session.send('Tracing.start', { categories: '-*,blink.user_timing', transferMode: 'ReportEvents' })
  } catch (error) {
    await session.detach()
    throw error
  }
  return async (actor, peer) => {
    try {
      const done = new Promise(resolve => session.once('Tracing.tracingComplete', resolve))
      await session.send('Tracing.end')
      assert.equal((await done).dataLossOccurred, false, 'Paired timing buffer loss')
      return {
        ...summarizeSeat(marks, 'actor', actor),
        ...summarizeSeat(marks, 'peer', peer),
      }
    } finally {
      await session.detach()
    }
  }
}

// Elapsed and renderer thread CPU milliseconds. Frame is the first rAF
// callback, Free the existing presentation gate (including prompt checks).
export function summarizeSeat(marks, role, trace) {
  const read = key => {
    const matches = marks.filter(m => m.name === 'l12-pair-' + role + '-' + key)
    assert.equal(matches.length, 1, 'Missing or duplicate paired mark ' + role + key)
    const mark = matches[0]
    assert.ok([mark.pid, mark.tid, mark.ts, mark.tts].every(Number.isSafeInteger), 'Missing mark clock or thread')
    return mark
  }
  const published = read('Publish'), tick = read('Tick'), frame = read('Frame'), free = read('Free')
  const result = {}
  function interval(label, start, end) {
    assert.ok(start.pid === end.pid && start.tid === end.tid, 'Renderer thread changed')
    assert.ok(start.ts <= end.ts && start.tts <= end.tts, 'Paired clocks out of order')
    result[role + label + 'Ms'] = (end.ts - start.ts) / 1000
    result[role + label + 'CpuMs'] = (end.tts - start.tts) / 1000
  }
  interval('PublishToTick', published, tick)
  interval('TickToFrame', tick, frame)
  interval('FrameToFree', frame, free)
  // Animation readiness can occur on either side of the first rAF and
  // does not exist for every action. This window overlaps the others.
  if (trace.stages.AnimationReady != null)
    interval('PublishToAnimationReady', published, read('AnimationReady'))
  if (trace.reveals?.length) Object.assign(result, revealIntervals(role, trace.reveals))
  return result
}

// Report reading time separately. A cancelled timer has no natural expiry.
function revealIntervals(role, events) {
  const fields = {}
  let pending, count = 0
  for (const { phase, budget, at } of events) {
    assert.ok(Number.isFinite(at))
    if (phase === 'started') {
      assert.ok(!pending && Number.isFinite(budget) && budget >= 0)
      pending = { at, budget }
    } else if (phase === 'elapsed') {
      assert.ok(pending && pending.end == null && at >= pending.at)
      pending.end = at
    } else {
      assert.ok(phase === 'released' && pending && at >= (pending.end ?? pending.at))
      const prefix = role + 'Reveal' + count++
      if (pending.end == null) fields[prefix + 'Cancelled'] = 1
      else {
        fields[prefix + 'BudgetMs'] = pending.budget
        fields[prefix + 'TimerMs'] = pending.end - pending.at
        fields[prefix + 'ExitMs'] = at - pending.end
      }
      pending = undefined
    }
  }
  assert.ok(!pending, 'Unfinished reveal')
  return fields
}
