import assert from 'node:assert/strict'
import { matInteraction } from '../src/l12/game/board/matInteraction.ts'
import { toggleDraft, validChoicesInOrder } from '../src/l12/game/board/promptSelection.ts'

const flags = ['controlled','blocked','readOnly','main','busy','combat','selected','armed','gmTarget','legion','hasRow','counter','opposingInfiltrator']
let seats = 0, drafts = 0
for (let bits = 0; bits < 2 ** flags.length; bits++) {
  const s = Object.fromEntries(flags.map((name, i) => [name, Boolean(bits & (1 << i))]))
  for (const mode of ['play','attack','move','freeMove','cavalryMove']) {
    const state = matInteraction({ ...s, mode })
    const place = s.gmTarget || (!s.busy && !s.combat && s.main && s.controlled && mode === 'play' && s.armed
      && (s.opposingInfiltrator || s.legion || s.counter) && (!s.legion || s.hasRow))
    assert.equal(state.placementMode, !s.blocked && place)
    assert.equal(state.actionsEnabled, !s.blocked && !s.readOnly && s.controlled && s.main && !s.busy)
    assert.equal(state.attackMode, !s.combat && mode === 'attack' && s.selected)
    for (const move of ['move','freeMove','cavalryMove']) assert.equal(state[move + 'Mode'], s.controlled && mode === move)
    seats++
  }
}

const decline = id => ['skip','pass'].includes(id)
const legal = Object.freeze(['a','b','skip','pass'])
for (const a of [...legal,'old']) for (const b of [...legal,'old']) {
  const input = Object.freeze([a,b,a])
  const clean = [a,b].filter((id, i, all) => legal.includes(id) && all.indexOf(id) === i)
  assert.deepEqual(validChoicesInOrder(input, legal), clean)
  for (const max of [0,1,2,3]) for (const id of [...legal,'old']) {
    let expected = [...clean]
    if (legal.includes(id)) {
      if (expected.includes(id)) expected.splice(expected.indexOf(id), 1)
      else if (max === 1 || decline(id)) expected = [id]
      else {
        expected = expected.filter(item => !decline(item))
        if (expected.length < max) expected.push(id)
      }
    }
    assert.deepEqual(toggleDraft(input, legal, max, id, decline), expected)
    drafts++
  }
}
console.log('Seat and prompt transitions:', seats, 'flag combinations and', drafts, 'draft changes')
