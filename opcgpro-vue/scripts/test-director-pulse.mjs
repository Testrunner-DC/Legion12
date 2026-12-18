import assert from 'node:assert/strict'
import { directorPulse } from '../src/l12/game/directorPulse.ts'

let time = 0
let serial = 0
const queue = new Map()
globalThis.window = {
  setTimeout(fn, delay) { queue.set(++serial, { fn, due: time + delay }); return serial },
  clearTimeout(id) { queue.delete(id) },
}
globalThis.performance = { now: () => time }
function advance(now) {
  assert.equal(queue.size, 1)
  const [key, job] = [...queue][0]
  assert.ok(job.due <= now)
  queue.delete(key)
  time = now
  job.fn()
}
let frames = 0, polls = 0
const stopFrame = directorPulse(() => frames++, 50)
const stopPoll = directorPulse(() => polls++, 5000)
advance(50)
assert.deepEqual([frames, polls], [1, 0])
advance(21600000)
assert.deepEqual([frames, polls], [2, 1])
stopFrame()
stopFrame()
advance(21605000)
assert.deepEqual([frames, polls], [2, 2])
stopPoll()
assert.equal(queue.size, 0)
const first = directorPulse(() => { first(); second() }, 100)
const second = directorPulse(() => assert.fail('cancelled task ran'), 100)
advance(21605100)
assert.equal(queue.size, 0)
console.log('PASS director pulse single alarm, skipped beats, cancellation and teardown')
