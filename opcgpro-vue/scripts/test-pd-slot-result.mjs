import assert from 'node:assert/strict'
import { playerLogContainsForbiddenTerms, projectLog } from '../src/l12/game/logViewModel.ts'
import { compactRevealReceipt } from '../src/l12/game/publicRevealReceipt.ts'
import { effectResultPresentationText } from '../src/l12/game/effectResultPresentation.ts'

// The generated play reports its failure separately, with no card snapshot.
const source = { cardId: 'S02-0403', name: '冲田总司', instanceId: 'attacker' }
const group = { playerIndex: 0, playerLogGroupId: 'stack-1', playerLogTiming: 'attack', cards: [source] }
const trigger = { ...group, type: 'effect-trigger', sequence: 37, causeSequence: 36, text: '进攻时' }
const failure = {
  sequence: 48, causeSequence: 46, playerIndex: 0, type: 'effect-failed', effectResultStatus: 'failed',
  text: '〈冲田总司〉声明的反击战术覆盖位置已失效；不覆盖、不改选，卡牌保留在原区域',
}
const result = {
  ...group, sequence: 49, causeSequence: 46, type: 'effect-result', effectResultStatus: 'failed',
  text: '〈冲田总司〉的效果未能完成结算', effectAbilityId: 'S02-0403:ability:attack:f4e897276bb153c0',
}
const reason = '所选位置已无法盖伏，卡牌留在原区域'
const events = [trigger, failure, result]
const animation = (list, end = result, card = source) =>
  compactRevealReceipt(end, card, list) ?? effectResultPresentationText(end, card)
function log(list, seat = 0, spectator = false) {
  const rows = projectLog(list, seat, ['甲', '乙'], spectator)
  assert.deepEqual(playerLogContainsForbiddenTerms(rows), [])
  return rows.flatMap(row => [row, ...row.detail ?? []])
    .flatMap(row => row.parts?.map(part => part.text) ?? []).join('')
}
for (const list of [events, [...events].reverse(), [...events, ...events], [failure, result]]) {
  assert.equal(animation(list), reason)
  for (const [seat, spectator] of [[0, false], [1, false], [0, true]]) {
    const text = log(list, seat, spectator)
    assert.equal(text.split(reason).length, 2)
    assert.doesNotMatch(text, /未能完成|失效|切腹仪式|加入手牌/)
  }
}

for (const other of [
  { sequence: 47 }, { causeSequence: 45 }, { causeSequence: undefined }, { playerIndex: 1 },
  { type: 'effect' }, { effectResultStatus: 'declined' },
  { text: failure.text.replace('冲田总司', '李牧') },
  { text: failure.text.replace('反击战术覆盖', '登场') },
  { text: failure.text + '〈未公开牌〉' },
]) {
  const list = [trigger, { ...failure, ...other }, result]
  assert.match(animation(list), /未能完成/)
  assert.match(log(list), /未能完成/)
  assert.doesNotMatch(log(list), /原区域|未公开牌/)
}
for (const change of [
  { effectResultStatus: 'resolved' }, { effectAbilityId: 'other' },
  { playerIndex: 1 }, { cards: [{ ...source, hidden: true }] },
  { cards: [{ ...source, instanceId: 'other' }] }, { causeSequence: 47 },
]) {
  const end = { ...result, ...change }, list = [trigger, failure, end]
  assert.doesNotMatch(log(list), /原区域/)
  assert.doesNotMatch(animation(list, end), /原区域/)
}
assert.match(animation([trigger, result]), /未能完成/)
assert.match(log([trigger, result]), /未能完成/)
assert.doesNotMatch(animation(events, result, { ...source, hidden: true }), /原区域/)
console.log('PD-04 slot failure log and public animation passed')
