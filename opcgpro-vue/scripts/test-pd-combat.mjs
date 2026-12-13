import assert from 'node:assert/strict'
import { projectLog } from '../src/l12/game/logViewModel.ts'

// Minimal public receipt shapes from two controlled Okita games. No private choice or card data.
const attack = n => ({
  type: 'attack', sequence: n, causeSequence: n, text: '进攻', playerIndex: 0,
  cards: [{ instanceId: 'a', cardId: 'S02-0403', name: '冲田总司', cardType: 'legion', troops: 3000 }],
  playerCombat: { combatId: 'combat-' + n, eventKind: 'attack', outcomeCode: 'declared' },
})
function game(n, choice, hit, end) {
  const id = 'combat-' + n
  return [
    attack(n),
    { type: 'prompt-resolved', sequence: choice, causeSequence: choice, playerIndex: 0, text: '已完成非公开选择' },
    { type: 'combat-stage', sequence: hit - 1, causeSequence: choice, playerIndex: 1, text: '请选择抵挡或支援' },
    { type: 'damage', sequence: hit, causeSequence: choice, playerIndex: 1, text: '乙 的主宰因冲田总司的进攻失去 1 点血量' },
    { type: 'attack-ended', sequence: end - 1, causeSequence: choice, playerIndex: 0, text: '进攻结束',
      playerCombat: { combatId: id, eventKind: 'attack-ended', outcomeCode: 'completed' } },
    { type: 'defense', sequence: end, causeSequence: end, playerIndex: 1, text: '乙 的主宰受到 1 点伤害',
      playerCombat: { combatId: id, eventKind: 'defense', outcomeCode: 'unblocked', masterDamage: 1 } },
  ]
}
const rows = (events, current, seat = 0, spectating = false) =>
  projectLog(events, seat, ['甲','乙'], spectating, undefined, current)
const combats = (...args) => rows(...args).filter(r => r.kind === 'combat')
const defense = events => combats(events)[0].detail.find(r => r.icon === 'defense')
const cases = [game(36, 50, 56, 58), game(63, 75, 81, 83), game(69, 81, 87, 89)]
const [start, prompt, stage, damage, ended, result] = cases[0]
const id = start.playerCombat.combatId
const effect = { ...damage, sequence: 54, playerCombat: {eventKind: 'master-damage', outcomeCode: 'effect', masterDamage: 1} }

if (process.argv[2] !== 'pending') {
  for (const events of cases) {
    for (const [you,spec] of [[0,false],[1,false],[0,true]]) {
      for (const slice of [events, [...events].reverse().concat(events)]) {
        const projected = rows(slice, undefined, you, spec)
        const combat = projected.find(r => r.kind === 'combat')
        assert.equal(combat.damage, 1)
        assert.equal(combat.detail.find(t => t.icon === 'defense').badges.length, 0, 'duplicate damage after choosing a slot')
        const hits = projected.flatMap(r => [r, ...r.detail ?? []]).filter(r => r.badges?.some(b => b.value === '−1点'))
        assert.deepEqual(hits.map(h => h.sequence), [events[3].sequence])
      }
    }
  }
  assert.equal(defense([...cases[0], effect]).badges.length, 0)
  assert.equal(rows([...cases[0], effect]).flatMap(r => [r,...r.detail ?? []]).filter(r => r.badges?.some(b => b.value === '−1点')).length, 2)
  for (const middle of [
    [], [prompt, stage, effect], [stage, damage], [prompt, damage],
    [prompt, stage, { ...damage, playerIndex: 0 }],
    [prompt, stage, { ...damage, causeSequence: 48 }],
    [prompt, stage, { ...damage, sequence: 59 }],
    [prompt, stage, { ...damage, sequence: 53 }, damage],
    [attack(42), prompt, stage, damage],
    [prompt, { ...stage, causeSequence: 44 }, damage],
    [{ ...prompt, type: 'effect-result' }, stage, damage],
  ]) assert.equal(defense([start, ...middle, ended, result]).badges.length, 1, 'ambiguous/missing receipt must retain defense fallback')
  console.log('PD-02: prompted attack, duplicate delivery, independent effect, missing/ambiguous receipts OK')
}

if (process.argv[2] !== 'damage') {
  for(const [seat,spec] of [[0,false],[1,false],[0,true]]) {
    const project = (events, current = id) => combats(events,current,seat,spec).map(r => r.result)
    assert.deepEqual(project([start, prompt, stage]), ['战斗进行中'])
    assert.deepEqual(project([start, prompt, stage].reverse().concat(start)), ['战斗进行中'])
    assert.deepEqual(project([start], 'combat-99'), ['战斗结果未记录'])
    assert.deepEqual(project([start, ended]), ['战斗结果未记录'])
    assert.deepEqual(project([start, attack(63)], 'combat-63'), ['战斗结果未记录','战斗进行中'])
    assert.deepEqual(project(cases[0]), ['造成伤害'])
    assert.deepEqual(project([...cases[0], attack(63)], 'combat-63'), ['造成伤害','战斗进行中'])
    for (const [eventKind,outcomeCode,title] of [['defense','blocked','完成抵挡'],['attack-aborted','aborted','进攻中止']]) {
      const terminal = { ...result, type:eventKind, playerCombat: {combatId:id,eventKind,outcomeCode} }
      assert.deepEqual(project([start, terminal]), [title])
    }
  }
  assert.equal(combats([start])[0].result,'战斗结果未记录')
  assert.equal(combats([{...start,playerCombat:{eventKind:'attack'}}])[0].result,'战斗结果未记录')
  console.log('PD-03: exact pending id, restored/observer views, old/ended/settled/aborted battles OK')
}
