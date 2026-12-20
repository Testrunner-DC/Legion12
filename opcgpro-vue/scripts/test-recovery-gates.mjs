import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { observeRecoveryGates, recoveryBreakdown } from './measure-recovery-gates.mjs'

const board = readFileSync(new URL('../src/l12/game/GameBoard.vue', import.meta.url), 'utf8')
const transformed = observeRecoveryGates(board, (source, marker, patch) => {
  assert.equal(source.split(marker).length, 2)
  return source.replace(marker, patch)
})
assert.match(transformed, /pairedGates\.push/)
assert.doesNotMatch(board, /pairedGates/)

const trace = {
  stages: { ReleaseSlot0P20: 10, ReleaseSlot1P10: 32, ReleaseSlot2P20: 50 },
  gates: [[2, 24], [11, 16], [12, 18], [30, 16], [39, 24], [51, 0], [70, 1]],
  frames: [5, 15, 25, 40, 53, 60], published: 1, stop: 60,
}
const result = recoveryBreakdown('peer', trace)
assert.deepEqual(result, {
  peerTailMs: 50, peerTailAfterLastMoveMs: 10, peerTailMaxFrameGapMs: 15,
  peerTailMovementAndSequenceMs: 13, peerTailSequenceMs: 10,
  peerTailPublicAndSequenceMs: 18, peerTailNoBoardGateMs: 9,
})
for (const skip of [{ stages: { ReleaseSlot1P10: 20 } }, { choice: true }, { waiting: true }])
  assert.deepEqual(recoveryBreakdown('peer', { ...trace, ...skip }), {})
for (const fail of [{ gates: [[1, 1]] }, { gates: [[10, 0], [9, 0]] }, { gates: [[1, 256]] },
  { stages: { ReleaseSlot0P20: 61 } }, { published: 11 }])
  assert.throws(() => recoveryBreakdown('actor', { ...trace, ...fail }))
for (const [bit, reason] of ['Hidden','Public','Dice','Movement','Sequence','Combat','Pending','Suspended'].entries()) {
  const sample = recoveryBreakdown('actor', { ...trace, gates: [[5, 1 << bit], [55, 0]] })
  assert.equal(sample['actorTail' + reason + 'Ms'], 45)
  assert.equal(sample.actorTailNoBoardGateMs, 5)
}
console.log('Recovery gates passed: overlap, two movements, eight gates, three exclusions and five invalid samples')
