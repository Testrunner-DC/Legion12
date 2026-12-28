import assert from 'node:assert/strict'
import * as decisions from '../src/l12/game/board/inlineDecision.ts'
import { importTs } from './memory-sfc.mjs'
const { moraleState, moraleResourceLabel, isBlackLotusMorale } = importTs('game/board/moraleDecision.ts', { './inlineDecision': decisions })
let cases = 0
for (const kind of ['normal', 'black-lotus', 'god']) for (const tapped of [false, true]) {
  for (const lock of [undefined, 0, 4, 5, 6]) for (const next of [false, true]) {
    const card = { resourceType: kind, isGodPower: kind === 'god', tapped, cannotUntapAtNextReset: next,
      cannotUntapUntilRound: lock, cardId: 'S02-0010' }
    const activity = tapped ? '休整' : '活跃'
    const label = kind === 'black-lotus' ? '黑色莲花（' + activity + '）' : activity + (kind === 'god' ? '神力' : '士气')
    const suffix = next ? '；下个重置阶段无法转为活跃' : lock >= 5 ? '；重置阶段无法转为活跃' : ''
    assert.equal(isBlackLotusMorale(card), kind === 'black-lotus')
    assert.equal(moraleState(card), (tapped ? 'rested-' : 'active-') + (kind === 'god' ? 'god-power' : 'morale'))
    assert.equal(moraleResourceLabel(card, 5), label + suffix)
    cases++
  }
}
console.log('Resource labels:', cases, 'kind, activity, expiry and next-reset checks passed')
