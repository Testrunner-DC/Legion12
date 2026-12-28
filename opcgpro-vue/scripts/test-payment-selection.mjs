import assert from 'node:assert/strict'
import * as vue from 'vue'
import * as decisions from '../src/l12/game/board/inlineDecision.ts'
import { importTs } from './memory-sfc.mjs'

const { usePaymentSelection } = importTs('game/board/paymentSelection.ts', { vue, './inlineDecision': decisions })
const resource = vue.ref(null), board = vue.ref(null)
const paid = vue.ref([]), targets = vue.ref([])
let locked = false
const sent = []
const api = usePaymentSelection(resource, board, paid, targets, () => locked,
  (prompt, payload) => sent.push([prompt.promptId, payload.cardInstanceIds]))
let cases = 0
for (const kind of ['resource-payment', 'resource-return', 'target-morale', 'mixed-board-payment']) {
  for (const max of [1, 2]) for (const fixed of [false, true]) for (const busy of [false, true]) {
    const mixed = kind === 'mixed-board-payment'
    const prompt = { promptId: kind, kind, validChoices: ['a', 'temp', 'rune:1', 'skip', 'cancel'],
      minChoose: max, maxChoose: max, data: { choiceMode: kind, lockedChoices: fixed ? 'a' : '' } }
    resource.value = mixed ? null : prompt
    board.value = mixed ? prompt : null
    locked = busy
    const active = mixed ? targets : paid, inactive = mixed ? paid : targets
    inactive.value = ['unrelated']
    active.value = fixed ? ['a'] : []
    assert.equal(api.mixedBoardPayment.value, mixed)
    assert.deepEqual(api.paymentChoiceIds.value, ['a', 'temp', 'rune:1'])
    for (const id of ['cancel', 'skip', 'invalid', 'a', 'temp', 'rune:1']) api.togglePaymentResource(id)
    const expected = busy ? (fixed ? ['a'] : []) : ['a', 'temp'].slice(0, max)
    assert.deepEqual(active.value, expected)
    assert.deepEqual(inactive.value, ['unrelated'])
    api.confirmResourcePayment()
    active.value.length = 0
    assert.deepEqual(sent.splice(0), mixed || busy ? [] : [[kind, expected]])
    if (!busy) {
      api.confirmResourcePayment(true)
      api.cancelResourcePayment()
      assert.deepEqual(sent.splice(0), mixed ? [] : [[kind, ['skip']], [kind, ['cancel']]])
    }
    cases++
  }
}
resource.value = { promptId: 'new', validChoices: ['x'], minChoose: 1, maxChoose: 1 }
board.value = null
locked = false
for (const ids of [[], ['old'], ['x', 'x']]) {
  paid.value = ids
  api.confirmResourcePayment()
}
api.confirmResourcePayment(true)
api.cancelResourcePayment()
assert.deepEqual(sent, [])
paid.value = ['x']
api.togglePaymentResource('x')
assert.deepEqual(paid.value, [])
resource.value = null
assert.deepEqual(api.paymentChoiceIds.value, [])
console.log('Payment selection:', cases, 'combinations plus stale, duplicate, missing and deselection checks passed')
