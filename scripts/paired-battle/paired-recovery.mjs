// Run with: node scripts/paired-battle/paired-recovery.mjs <paired-battle.json> [...]
// One item per input run, one row per action. No raw trace, URL or path is emitted.
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { pathToFileURL } from 'node:url'

const round = value => Math.round(value * 100) / 100

// The QA page arms while idle. Observe the whole first-rAF-to-free span,
// including actions with no movement. A nonzero mask is one busy interval
// even when several gates overlap. No gate does not prove an avoidable delay.
export function frameGates(role, trace) {
  if (trace.choice || trace.waiting || !trace.gates) return {}
  const { paint, stop } = trace
  assert.ok(Number.isFinite(paint) && Number.isFinite(stop) && stop >= paint)
  let cursor = paint, busy = 0, active = false, released, previous = -Infinity
  for (const [stamp, mask] of trace.gates) {
    assert.ok(Number.isFinite(stamp) && stamp >= previous && Number.isSafeInteger(mask) && mask >= 0)
    previous = stamp
    if (stamp > stop) break
    if (stamp > cursor && active) {
      busy += stamp - cursor
      released = stamp
    }
    active = mask !== 0
    cursor = Math.max(cursor, stamp)
  }
  assert.ok(!active, 'Gate still active at free observation')
  const output = {
    [role + 'FrameGatedMs']: round(busy),
    [role + 'FrameUngatedMs']: round(stop - paint - busy),
  }
  if (released != null) output[role + 'AfterLastGateMs'] = round(stop - released)
  // The thread observer already validates event order. Read budgets use
  // performance.now(), whereas gate transitions and frames use timeOrigin + now.
  // Clip only naturally expired budgets to this seat's own recovery window.
  // Timer overrun and fades stay separate; the remainder is not "avoidable".
  if (trace.reveals?.length && Number.isFinite(trace.revealOrigin)) {
    let observed = 0
    for (const [i, event] of trace.reveals.entries()) {
      if (event.phase !== 'started') continue
      const next = trace.reveals[i + 1]
      if (next?.phase !== 'elapsed') return output
      const start = trace.revealOrigin + event.at
      const end = Math.min(start + event.budget, trace.revealOrigin + next.at)
      observed += Math.max(0, Math.min(stop, end) - Math.max(paint, start))
    }
    output[role + 'FrameReadBudgetMs'] = round(observed)
  }
  return output
}

function number(value) {
  if (value == null) return null
  assert.ok(Number.isFinite(value) && value >= 0, 'Expected nonnegative measurement')
  return value
}

function elapsed(start, end) {
  if (start == null || end == null) return null
  assert.ok(end >= start, 'Out-of-order paired stamps')
  return round(end - start)
}

// Reading budgets, actual timers and exits may overlap the gate intervals.
// Report only observed, completed timers. Cancellation carries no expiry.
function reveals(c, role) {
  const keys = new RegExp('^' + role + 'Reveal([0-9]+)(BudgetMs|TimerMs|ExitMs|Cancelled)$')
  const events = new Map()
  for (const key of Object.keys(c)) {
    const match = keys.exec(key)
    if (!match) continue
    const event = events.get(match[1]) ?? {}
    event[match[2]] = number(c[key])
    events.set(match[1], event)
  }
  if (!events.size) return null
  return [...events.values()].map(({ BudgetMs, TimerMs, ExitMs, Cancelled }) => {
    if (Cancelled === 1) {
      assert.ok(BudgetMs == null && TimerMs == null && ExitMs == null)
      return { cancelled: true }
    }
    assert.ok(Cancelled == null && BudgetMs != null && TimerMs != null && ExitMs != null)
    return { budgetMs: BudgetMs, timerMs: round(TimerMs), exitMs: round(ExitMs) }
  })
}

// Older captures start gate accounting at the first movement release.
// Never add this overlapping tail to the full post-frame gate measurement.
function movementTail(c, role) {
  const totalMs = number(c[role + 'TailMs'])
  if (totalMs == null) return null
  const bins = {}
  const reason = '(?:Hidden|Public|Dice|Movement|Sequence|Combat|Pending|Suspended)'
  const bucket = new RegExp('^' + role + 'Tail(NoBoardGate|' + reason + '(?:And' + reason + '){0,7})Ms$')
  for (const key of Object.keys(c)) {
    const match = bucket.exec(key)
    if (match) bins[match[1]] = number(c[key])
  }
  return { totalMs, reasonsMs: bins }
}

// Existing captures contain callback delays but no frame identity.
// Do not infer coalescing from rounded performance.now() readings.
function firstOpportunity(c) {
  if (c.sameFeedbackRaf == null) return null
  const flag = value => {
    assert.ok(value === 0 || value === 1)
    return value === 1
  }
  return {
    sameFrameAsState: flag(c.sameFeedbackRaf),
    pending: flag(c.pendingAtFeedback), acknowledged: flag(c.ackAtFeedback),
    revisionAdvanced: flag(c.advancedAtFeedback),
    availableSlot: c.slotAvailableAtFeedback == null ? null : flag(c.slotAvailableAtFeedback),
    sendToFeedbackLongTaskMs: number(c.sendToFeedbackBlocked),
    publishToFeedbackLongTaskMs: number(c.publishToFeedbackBlocked),
  }
}

export function pairedRecovery({ client: c, engineMs, persistenceMs }) {
  assert.ok(c && typeof c === 'object' && !Array.isArray(c) && ['send', 'ack', 'bothFree', 'choiceReadyMs'].some(key => Object.hasOwn(c, key)))
  const action = c.decision === 1 ? 'reply' : c.play === 1 ? (c.plainPlay === 1 ? 'plainPlay' : 'play')
    : c.play === 0 && c.decision === 0 ? 'mulligan' : null
  const choice = c.choiceReadyMs != null || c.waitReadyMs != null
  const ack = number(c.ack), bothPaint = number(c.bothPaint), bothFree = number(c.bothFree)
  const actorFrame = number(c.actorFrame), peerFrame = number(c.peerFrame)
  const sent = number(c.send)
  if (actorFrame != null && peerFrame != null && bothPaint != null)
    assert.ok(Math.max(actorFrame, peerFrame) === bothPaint, 'Inconsistent paired frame')
  if (choice) {
    assert.ok(c.choiceReadyMs != null && c.waitReadyMs != null && [0, 1].includes(c.choiceByActor))
    assert.ok(c.actorFree == null && c.peerFree == null && bothFree == null, 'Decision is not free')
  }
  const seat = role => {
    const frame = number(c[role + 'Frame']), free = number(c[role + 'Free'])
    const publish = number(c[role + 'Publish'])
    const gated = number(c[role + 'FrameGatedMs']), ungated = number(c[role + 'FrameUngatedMs'])
    const after = number(c[role + 'AfterLastGateMs'])
    const frameToFree = elapsed(frame, free)
    if (gated != null || ungated != null || after != null) {
      assert.ok(frameToFree != null && gated != null && ungated != null)
      assert.ok(Math.abs(gated + ungated - frameToFree) <= .03 && (after == null || after <= ungated))
    }
    return {
      rxToPublishMs: elapsed(number(c[role + 'Rx']), publish),
      publishToFrameMs: elapsed(publish, frame),
      frameToFreeMs: frameToFree, inputToFreeMs: free,
      gatedMs: gated, ungatedMs: ungated, afterLastGateMs: after,
      publicReadBudgetAfterFrameMs: number(c[role + 'FrameReadBudgetMs']),
      publicReveals: reveals(c, role), afterFirstMove: movementTail(c, role),
    }
  }
  const actor = seat('actor'), peer = seat('peer')
  if (actor.inputToFreeMs != null && peer.inputToFreeMs != null && bothFree != null)
    assert.ok(Math.max(actor.inputToFreeMs, peer.inputToFreeMs) === bothFree, 'Inconsistent recovery')
  if (ack != null && actor.inputToFreeMs != null) assert.ok(actor.inputToFreeMs >= ack)
  const afterAckAndFrames = ack != null && bothPaint != null ? Math.max(ack, bothPaint) : null
  return {
    action, motion: [0, 1, 2].includes(c.motionIndex) ? ['standard', 'fast', 'off'][c.motionIndex] : null,
    cpuRate: number(c.cpuRate), feedbackMs: number(c.inputToFeedbackFrame),
    firstOpportunity: firstOpportunity(c),
    inputToSendMs: sent, sendToAckMs: elapsed(sent, ack),
    sendToActorRxMs: elapsed(sent, number(c.actorRx)),
    // The ack includes transport and server processing. It is actor-only.
    actorRxToAckMs: elapsed(number(c.actorRx), ack),
    ackToActorFrameMs: actorFrame >= ack ? elapsed(ack, actorFrame) : null,
    actorFrameToLateAckMs: actorFrame < ack ? elapsed(actorFrame, ack) : null,
    engineMs: number(engineMs), persistenceMs: number(persistenceMs),
    actor, peer, inputToBothFramesMs: bothPaint,
    ackToBothFramesMs: elapsed(ack, afterAckAndFrames),
    bothFramesToFreeMs: elapsed(bothPaint, bothFree),
    afterAckAndBothFramesMs: elapsed(afterAckAndFrames, bothFree),
    inputToBothFreeMs: bothFree,
    decision: choice ? { choiceByActor: c.choiceByActor === 1,
      choiceReadyMs: number(c.choiceReadyMs), waitReadyMs: number(c.waitReadyMs) } : null,
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    assert.ok(process.argv.length > 2)
    const runs = process.argv.slice(2).map(file => {
      const rows = JSON.parse(readFileSync(file, 'utf8').replace(/^\uFEFF/, ''))
      assert.ok(Array.isArray(rows) && rows.length > 0)
      return rows.map(pairedRecovery)
    })
    console.log(JSON.stringify(runs, null, 2))
  } catch {
    // JSON parser errors can include snippets of input.
    console.error('Expected one or more valid paired-battle.json files.')
    process.exitCode = 1
  }
}
