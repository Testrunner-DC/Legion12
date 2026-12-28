import assert from 'node:assert/strict'
import { importTs } from './memory-sfc.mjs'

// Each module is compiled and executed in isolation. No platform state,
// application router, Vue stores, or additional imports are supplied.
const { matInteraction } = importTs('game/board/matInteraction.ts')
const { toggleDraft } = importTs('game/board/promptSelection.ts')
const { createPlayerReads, createAccountReputationRead } = importTs('platformPlayerReads.ts')
const { createGameReentryController } = importTs('gameReentry.ts')

// New seat consumer, including an observer and a GM target on a different seat.
const seat = Object.freeze({ blocked:false, readOnly:false, main:true, busy:false, combat:false, mode:'play',
  selected:true, armed:true, gmTarget:false, legion:true, hasRow:true, counter:false, opposingInfiltrator:false })
const seats = [0,1,2,3].map(i => matInteraction({ ...seat, controlled:i === 2, gmTarget:i === 3 }))
assert.deepEqual(seats.map(s => s.actionsEnabled), [false,false,true,false])
assert.deepEqual(seats.map(s => s.placementMode), [false,false,true,true])

// Two consumers interpret the same new sentinel differently. No new prompt
// kind or business rule is registered in the game.
const choices = Object.freeze(['a','b','test-only'])
const draft = Object.freeze(['b'])
assert.deepEqual(toggleDraft(draft, choices, 2, 'test-only', id => id === 'test-only'), ['test-only'])
assert.deepEqual(toggleDraft(draft, choices, 2, 'test-only', () => false), ['b','test-only'])

const calls = []
const first = createPlayerReads(path => { calls.push(path); return Promise.resolve('first') })
const second = createPlayerReads(() => Promise.reject(new Error('second')))
const admin = createAccountReputationRead(path => { calls.push(path); return Promise.resolve('admin') })
await assert.rejects(second.statistics(), /second/)
assert.equal(await first.statistics('30d'), 'first')
assert.equal(await admin('测试/1'), 'admin')
assert.deepEqual(calls, ['/api/me/statistics?range=30d',
  '/api/admin/accounts/%E6%B5%8B%E8%AF%95%2F1/tournament-reputation?page=1&pageSize=20'])

// A delayed consumer must not subscribe or navigate after disposal.
let release
const ready = new Promise(resolve => { release = resolve })
let started
const loading = new Promise(resolve => { started = resolve })
const reentry = createGameReentryController(() => { started(); return ready })
const update = reentry.update({ status:'online', recoveryPhase:'snapshot-acknowledged', connectionGeneration:1,
  game:{ matchId:'local', revision:1 }, leavingRoom:false })
await loading
reentry.dispose()
const unexpected = () => calls.push('late router call')
release({ currentRoute:unexpected, afterEach:unexpected, enterGame:unexpected })
await update
assert.equal(calls.length, 2)
console.log('Isolated extension checks passed: seats, selection policy, scoped reads and delayed navigation')
