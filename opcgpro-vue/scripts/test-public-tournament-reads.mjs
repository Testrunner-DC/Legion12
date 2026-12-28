import assert from 'node:assert/strict'
import { createPublicTournamentReads } from '../src/l12/platformPublicTournamentReads.ts'

const calls = []
const response = Promise.resolve({})
const api = createPublicTournamentReads((...args) => { calls.push(args); return response })
let count = 0
for (const section of [undefined, 'discover', 'history']) for (const search of ['', '甲 & B']) {
  for (const page of [undefined, 0, 1, 4]) for (const pageSize of [undefined, 24]) {
    const parts = [section && 'section=' + section, search && 'search=%E7%94%B2+%26+B',
      page === undefined ? '' : 'page=' + page, pageSize && 'pageSize=24'].filter(Boolean)
    assert.equal(api.summaries(Object.freeze({ section, search, page, pageSize })), response)
    assert.deepEqual(calls.pop(), ['/api/public/tournaments/summaries' + (parts.length ? '?' + parts.join('&') : '')])
    count++
  }
}
api.summaries({ format: 'a+b', startFrom: '00:00', startTo: '23:59' })
assert.deepEqual(calls.pop(), ['/api/public/tournaments/summaries?format=a%2Bb&startFrom=00%3A00&startTo=23%3A59'])
assert.equal(api.getByCode('A/B #?'), response)
assert.deepEqual(calls.pop(), ['/api/public/tournaments/code/A%2FB%20%23%3F', { cache: 'no-store' }])
assert.deepEqual(calls, [])
const reason = new Error('aborted')
await assert.rejects(createPublicTournamentReads(() => Promise.reject(reason)).getByCode('a'), error => error === reason)
console.log('Public tournaments:', count + 2, 'request cases and cancellation passed')
