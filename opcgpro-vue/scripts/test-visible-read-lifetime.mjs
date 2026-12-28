import assert from 'node:assert/strict'
import { createVisibleResourceRead } from '../src/l12/visibleResourceRead.ts'

const flush = async () => { for (let i = 0; i < 6; i++) await Promise.resolve() }
let cases = 0
for (const staleError of [false, true]) for (const end of ['refresh', 'hide', 'direct', 'dispose']) {
  const pending = [], writes = []
  let visible = true
  const reads = createVisibleResourceRead({
    visible: () => visible,
    invalidate: () => {},
    async load() {
      const current = reads.beginRead()
      try {
        const value = await new Promise((resolve, reject) => pending.push({ resolve, reject }))
        if (current()) writes.push(value)
      } catch {
        if (current()) writes.push('error')
      } finally {
        if (current()) writes.push('done')
      }
    },
  })
  reads.request()
  await flush()
  assert.equal(pending.length, 1)
  let waiter
  if (end === 'hide') { visible = false; reads.request() }
  if (end === 'refresh') waiter = reads.refresh()
  if (end === 'direct') {
    const first = reads.beginRead(), last = reads.beginRead()
    assert.equal(first(), false)
    assert.equal(last(), true)
  }
  if (end === 'dispose') reads.dispose()
  staleError ? pending[0].reject(Error('late')) : pending[0].resolve('late')
  await flush()
  assert.deepEqual(writes, [])
  if (end === 'hide') {
    assert.equal(pending.length, 1)
    visible = true
    reads.wake()
    await flush()
  }
  if (end === 'hide' || end === 'refresh') {
    assert.equal(pending.length, 2)
    pending[1].resolve('fresh')
    await flush()
    assert.deepEqual(writes, ['fresh', 'done'])
    if (waiter) assert.equal(await waiter, true)
  } else assert.equal(pending.length, 1)
  reads.dispose()
  assert.equal(reads.beginRead()(), false)
  cases++
}
console.log('Read lifetime:', cases, 'late success/error, refresh, visibility, direct reload and disposal cases passed')
