import test from 'node:test'
import assert from 'node:assert/strict'
import { frameGates, pairedRecovery } from './paired-recovery.mjs'

const base = {
  play: 1, decision: 0, plainPlay: 1, motionIndex: 1, cpuRate: 4,
  inputToFeedbackFrame: 17, send: 8, actorRx: 85, actorPublish: 86, ack: 90,
  actorFrame: 100, peerRx: 84, peerPublish: 99, peerFrame: 110, bothPaint: 110,
  actorFree: 120, peerFree: 150, bothFree: 150,
}
const inspect = changes => pairedRecovery({ client: { ...base, ...changes }, engineMs: 10, persistenceMs: 9 })

test('one action retains both seats and the later recovery, without double counting server durations', () => {
  const row = inspect()
  assert.equal(row.motion, 'fast')
  assert.equal(row.action, 'plainPlay')
  assert.equal(row.feedbackMs, 17)
  assert.equal(row.sendToActorRxMs, 77)
  assert.equal(row.actorRxToAckMs, 5)
  assert.equal(row.ackToActorFrameMs, 10)
  assert.equal(row.actorFrameToLateAckMs, null)
  assert.equal(row.peer.publishToFrameMs, 11)
  assert.equal(row.actor.frameToFreeMs, 20)
  assert.equal(row.peer.frameToFreeMs, 40)
  assert.equal(row.actor.gatedMs, null)
  assert.equal(row.peer.publicReveals, null)
  assert.equal(row.inputToSendMs + row.sendToAckMs + row.ackToBothFramesMs + row.afterAckAndBothFramesMs, 150)
})

test('ack after both frames is an overlapping wait, missing stamps stay unknown', () => {
  const late = inspect({ ack: 115 })
  assert.equal(late.actorFrameToLateAckMs, 15)
  assert.equal(late.ackToActorFrameMs, null)
  assert.equal(late.ackToBothFramesMs, 0)
  assert.equal(late.bothFramesToFreeMs, 40)
  assert.equal(late.afterAckAndBothFramesMs, 35)
  const absent = inspect({ ack: undefined, motionIndex: undefined })
  assert.equal(absent.sendToAckMs, null)
  assert.equal(absent.afterAckAndBothFramesMs, null)
  assert.equal(absent.motion, null)
})

test('native frame evidence remains distinct from rounded callback times and displayed pixels', () => {
  assert.equal(inspect({ inputToFeedbackFrame: 100 }).firstOpportunity, null)
  const flags = { sameFeedbackRaf: 1, pendingAtFeedback: 0, ackAtFeedback: 1,
    advancedAtFeedback: 1, slotAvailableAtFeedback: 0, sendToFeedbackBlocked: 0 }
  assert.deepEqual(inspect({ ...flags, inputToFeedbackFrame: 99.9 }).firstOpportunity, {
    sameFrameAsState: true, pending: false, acknowledged: true, revisionAdvanced: true,
    availableSlot: false, sendToFeedbackLongTaskMs: 0, publishToFeedbackLongTaskMs: null,
  })
  const early = inspect({ ...flags, sameFeedbackRaf: 0, pendingAtFeedback: 1,
    advancedAtFeedback: 0, ackAtFeedback: 0, slotAvailableAtFeedback: undefined })
  assert.equal(early.firstOpportunity.sameFrameAsState, false)
  assert.equal(early.firstOpportunity.availableSlot, null)
  assert.throws(() => inspect({ ...flags, pendingAtFeedback: '0' }))
  assert.throws(() => inspect({ ...flags, sendToFeedbackBlocked: -1 }))
})

test('decision and response stay separate and never include thinking time', () => {
  const prompt = inspect({ plainPlay: 0, choiceByActor: 0, choiceReadyMs: 180, waitReadyMs: 190,
    actorFree: undefined, peerFree: undefined, bothFree: undefined })
  assert.equal(prompt.decision.choiceByActor, false)
  assert.equal(prompt.inputToBothFreeMs, null)
  assert.equal(prompt.peer.frameToFreeMs, null)
  const reply = inspect({ play: 0, plainPlay: 0, decision: 1 })
  assert.equal(reply.action, 'reply')
  assert.equal(reply.inputToBothFreeMs, 150)
  assert.throws(() => inspect({ choiceByActor: 1, choiceReadyMs: 120, waitReadyMs: 120 }))
})

test('gate changes clip at the first frame and capture idle gaps without movement or overlapping costs', () => {
  const inputs = { paint: 100, stop: 120,
    gates: [[88, 1], [102, 3], [104, 0], [109, 4], [115, 0], [123, 1]] }
  const fields = frameGates('actor', inputs)
  assert.deepEqual(fields, { actorFrameGatedMs: 10, actorFrameUngatedMs: 10, actorAfterLastGateMs: 5 })
  assert.equal(inspect(fields).actor.gatedMs, 10)
  assert.deepEqual(frameGates('actor', { ...inputs, waiting: true }), {})
  assert.deepEqual(frameGates('actor', { ...inputs, gates: [] }), { actorFrameGatedMs: 0, actorFrameUngatedMs: 20 })
  assert.throws(() => frameGates('actor', { ...inputs, gates: [[102, 1]] }))
  assert.throws(() => frameGates('actor', { ...inputs, gates: [[109, 1], [102, 0]] }))
})

test('report only observed reading timers, exits and allowlisted gate combinations', () => {
  const row = inspect({ actorReveal0BudgetMs: 300, actorReveal0TimerMs: 308, actorReveal0ExitMs: 10,
    actorReveal1Cancelled: 1, actorTailMs: 32, actorTailPublicAndSequenceMs: 21,
    actorTailNoBoardGateMs: 11, actorTailMaxFrameGapMs: 8, actorTailSensitiveMs: 6,
    token: 'sensitive', peerCard: 'sensitive' })
  assert.deepEqual(row.actor.publicReveals, [{ budgetMs: 300, timerMs: 308, exitMs: 10 }, { cancelled: true }])
  assert.deepEqual(row.actor.afterFirstMove, { totalMs: 32, reasonsMs: { PublicAndSequence: 21, NoBoardGate: 11 } })
  assert.ok(!JSON.stringify(row).toLowerCase().includes('sensitive'))
})

test('reject contradictory samples instead of inventing intervals', () => {
  for (const change of [{ ack: 80 }, { bothFree: 149 }, { send: -1 }, { bothPaint: 105 },
    { actorFrameGatedMs: 5, actorFrameUngatedMs: 10 }, { actorReveal0TimerMs: 20 },
    { actorFree: '120' }, { actorPublish: 120 }, { actorFrameGatedMs: NaN }])
    assert.throws(() => inspect(change))
})

test('clip a completed reading budget to the seat clock, excluding fade and timer drift', () => {
  const trace = { revealOrigin: 1000, paint: 1020, stop: 1070, gates: [[1010, 2], [1065, 0]],
    reveals: [{ phase: 'started', at: 10, budget: 40 }, { phase: 'elapsed', at: 55 },
      { phase: 'released', at: 65 }] }
  const fields = frameGates('peer', trace)
  assert.equal(fields.peerFrameReadBudgetMs, 30)
  assert.equal(fields.peerFrameGatedMs, 45)
  assert.equal(fields.peerAfterLastGateMs, 5)
  assert.equal(inspect({ ...fields, peerFrame: 100, bothPaint: 100 }).peer.publicReadBudgetAfterFrameMs, 30)
  assert.equal(frameGates('peer', { ...trace, revealOrigin: undefined }).peerFrameReadBudgetMs, undefined)
  trace.reveals.splice(1, 1)
  assert.equal(frameGates('peer', trace).peerFrameReadBudgetMs, undefined)
})
