import assert from 'node:assert/strict'
import { effectScope, reactive, nextTick } from 'vue'
import { useMobileTrialAbility } from '../src/l12/game/board/trialAbility.ts'

const ability = { id: 'completeTrial', label: '完成试炼', enabled: true }
const trial = () => ({ instanceId: 'second', abilities: [{ id: 'freeMove' }, { ...ability }] })
const cases = {
  seatChanged: state => { state.seat = 1 },
  blocked: state => { state.blocked = true },
  busy: state => { state.busy = true },
  readOnly: state => { state.readOnly = true },
  hidden: (_, card) => { card.hidden = true },
  removed: state => { state.game.players[0].specialZones.trials = [] },
  disabled: (_, card) => { card.abilities[1].enabled = false },
  triggerOnly: (_, card) => { card.abilities[1].triggerOnly = true },
  mutatedId: (_, card) => { card.abilities[1].id = 'different' },
  replaced: state => {
    state.game = { players: [{ playerIndex: 0, specialZones: {
      trials: [{ instanceId: 'second', abilities: [{ ...ability, id: 'different' }] }],
    } }] }
  },
  reordered: state => { state.game.players[0].specialZones.trials = [{instanceId: 'first'}, trial()] },
}
for (const [name, mutate] of Object.entries(cases)) {
  const state = reactive({ readOnly: false, seat: 0, blocked: false, busy: false,
    game: { players: [0,1].map(playerIndex => ({ playerIndex, specialZones: { trials: [trial()] } })) } })
  const calls = []
  const scope = effectScope()
  try {
    const api = scope.run(() => useMobileTrialAbility(state, {
      canInspect: seat => state.seat === seat && !state.blocked,
      canActivate: () => !state.busy,
      activate: (...args) => calls.push(args),
    }))
    const original = state.game.players[0].specialZones.trials[0]
    api.open(0, original)
    const [oldButton] = api.entries.value
    assert.deepEqual(api.entries.value.map(entry => entry.id), ['completeTrial'])
    mutate(state, original)
    // Old DOM can still receive a click before Vue flushes the new snapshot.
    api.activate(oldButton)
    api.activate(oldButton)
    if (name === 'reordered') {
      assert.equal(calls.length, 1)
      assert.equal(calls[0][0], 0)
      assert.equal(calls[0][1], state.game.players[0].specialZones.trials[1])
      assert.equal(calls[0][2], ability.id)
    } else assert.deepEqual(calls, [], name)
    await nextTick()
    if (['readOnly','hidden','removed','reordered'].includes(name)) assert.equal(api.card.value, null, name)
  } finally {
    scope.stop()
  }
}

// A queued callback must never inherit the source of a newly opened dialog.
for (const change of ['card','seat','reopen']) {
  const seats = [0,1].map(playerIndex => ({ playerIndex, specialZones: {
    trials: [trial(), { ...trial(), instanceId: 'third' }],
  } }))
  const state = reactive({ game: { players: seats } })
  const calls = []
  const scope = effectScope()
  try {
    const api = scope.run(() => useMobileTrialAbility(state, {
      canInspect: () => true, canActivate: () => true, activate: (...args) => calls.push(args),
    }))
    api.open(0, seats[0].specialZones.trials[0])
    const old = api.entries.value[0]
    const seat = change === 'seat' ? 1 : 0
    const card = seats[seat].specialZones.trials[change === 'card' ? 1 : 0]
    api.open(seat, card)
    api.activate(old)
    assert.deepEqual(calls, [], change)
    api.activate(api.entries.value[0])
    assert.equal(calls.length, 1)
    assert.equal(calls[0][0], seat)
    assert.equal(calls[0][1].instanceId, card.instanceId)
  } finally { scope.stop() }
}
console.log('Trial ability snapshot transitions passed: ' + (Object.keys(cases).length + 3))
