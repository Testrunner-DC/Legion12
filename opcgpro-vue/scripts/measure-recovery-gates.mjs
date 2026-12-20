import assert from 'node:assert/strict'

// Vite fixture only. Mirror the live free-action gate at each change. Never
// export a card, a player, a command or the contents of a pending decision.
const reasons = {
  Hidden: 'hiddenRevealCard.value',
  Public: 'publicReveal.value',
  Dice: 'diceReveal.value || dicePresentationPending.value',
  Movement: 'replayZonePresentationBusy.value',
  Sequence: 'replaySequencePresentationBusy.value',
  Combat: 'combatPresentationBusy.value',
  Pending: 'l12State.pendingAction',
  Suspended: 'boardInteractionSuspended.value',
}
const names = Object.keys(reasons)

export function observeRecoveryGates(code, inject) {
  const marker = 'let stopObserving: (() => void) | undefined'
  const mask = Object.values(reasons).map((value, i) => '((' + value + ') ? ' + (1 << i) + ' : 0)').join(' | ')
  return inject(code, marker, marker + `
    watch(() => ${mask}, mask => {
      if (window.pairedGates) {
        if (!!mask !== !!(freeActionBusy.value || boardInteractionSuspended.value))
          throw Error('Paired free-action gate drift')
        window.pairedGates.push([performance.timeOrigin + performance.now(), mask])
      }
    }, { flush: 'sync' })
  `)
}

// The first actual movement release starts the tail. Additional movements,
// effects, reader time and waiting for the next observation can overlap.
// Account for each interval exactly once by its complete gate combination.
export function recoveryBreakdown(prefix, trace) {
  const releases = Object.entries(trace.stages).filter(([key]) => /^ReleaseSlot\d+P20$/.test(key)).map(([, stamp]) => stamp)
  if (!releases.length || trace.choice || trace.waiting) return {}
  const start = Math.min(...releases)
  assert.ok(start >= trace.published && trace.stop >= Math.max(...releases))
  const buckets = new Map()
  let cursor = start, active = 0, previous = -Infinity
  function account(until) {
    const end = Math.min(until, trace.stop)
    if (end <= cursor) return
    const name = names.filter((_, i) => active & (1 << i)).join('And') || 'NoBoardGate'
    buckets.set(name, (buckets.get(name) ?? 0) + end - cursor)
    cursor = end
  }
  for (const [stamp, mask] of trace.gates) {
    assert.ok(Number.isFinite(stamp) && stamp >= previous && Number.isInteger(mask) && mask >= 0 && mask < 2 ** names.length)
    previous = stamp
    if (stamp > trace.stop) break
    account(stamp)
    active = mask
  }
  account(trace.stop)
  assert.equal(active, 0, 'Busy sample cannot end a free-action measurement')
  const total = trace.stop - start
  assert.ok(Math.abs([...buckets.values()].reduce((a, b) => a + b, 0) - total) < .01)
  const round = value => Math.round(value * 100) / 100
  const frames = [start, ...trace.frames.filter(frame => frame > start && frame < trace.stop), trace.stop]
  const result = {
    [prefix + 'TailMs']: round(total),
    [prefix + 'TailAfterLastMoveMs']: round(trace.stop - Math.max(...releases)),
    [prefix + 'TailMaxFrameGapMs']: round(frames.reduce((max, stamp, i) => i ? Math.max(max, stamp - frames[i - 1]) : 0, 0)),
  }
  for (const [name, duration] of buckets) result[prefix + 'Tail' + name + 'Ms'] = round(duration)
  return result
}
