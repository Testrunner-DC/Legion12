import assert from 'node:assert/strict'
import * as decisions from '../src/l12/game/board/inlineDecision.ts'
import { importTs } from './memory-sfc.mjs'
const { attackOrder, supportCandidates, selectTargetId } = importTs('game/board/combatSelection.ts', {
  './inlineDecision': decisions,
})
let count = 0
for (const attacker of [null, 'a']) for (const legal of [[], ['master'], ['x'], ['master', 'x']]) {
  for (const type of ['master', 'legion']) {
    const target = type === 'master' ? { type } : { type, instanceId: 'x' }
    const valid = attacker && legal.includes(type === 'master' ? 'master' : 'x')
    assert.deepEqual(attackOrder(attacker, legal, target), valid ? { cardInstanceId: 'a', target } : null)
    count++
  }
}
for (const front of [0, 1, 2]) for (let bits = 0; bits < 64; bits++) {
  const field = [[], []], expected = []
  for (let i = 0; i < 3; i++) {
    field[0].push(i === front ? { instanceId: 'target' } : null)
    const state = (bits >> (2 * i)) & 3
    const instanceId = 's' + i
    field[1].push(state ? { instanceId, cannotSupport: state === 3, activeKeywords: state === 2 ? ['协防'] : [] } : null)
    if (state === 2 || (state === 1 && front === i)) expected.push(instanceId)
  }
  assert.deepEqual(supportCandidates(field, 'target'), expected)
  assert.deepEqual(supportCandidates(field, 'missing'), [])
  count++
}
for (const [maxChoose, fixed, ids, id, expected] of [
  [1, '', ['a'], 'b', ['b']], [1, 'a', ['a'], 'a', ['a']], [1, 'a', ['a'], 'b', ['a']],
  [2, 'a', ['a'], 'b', ['a', 'b']], [2, '', ['a', 'b'], 'c', ['a', 'b']], [2, 'a', ['a', 'b'], 'b', ['a']],
]) {
  assert.deepEqual(selectTargetId({ maxChoose, data: { lockedChoices: fixed } }, ids, id), expected)
  count++
}
console.log('Combat selection:', count, 'attack, support and target cases passed')
