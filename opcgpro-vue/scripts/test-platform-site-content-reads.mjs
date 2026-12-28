import assert from 'node:assert/strict'
import { createSiteContentReads } from '../src/l12/platformSiteContentReads.ts'

// The expected paths must not use the production encoder. One call, no request overrides.
const calls = []
const response = Promise.resolve(Object.freeze({}))
const { articleApi, siteContentApi } = createSiteContentReads((...args) => {
  calls.push(args)
  return response
})
let checks = 0
function check(result, path) {
  assert.equal(result, response)
  assert.deepEqual(calls.splice(0), [[path]])
  checks++
}
for (const category of [undefined, '', '城 & 军团'])
  for (const search of [undefined, '', 'a+b /?=文'])
    for (const limit of [undefined, 0, 1, 100])
      for (const kind of [undefined, 'news', 'product', 'video']) {
        const query = Object.freeze({category, search, limit, kind})
        const fields = [
          category ? 'category=%E5%9F%8E+%26+%E5%86%9B%E5%9B%A2' : '',
          search ? 'search=a%2Bb+%2F%3F%3D%E6%96%87' : '',
          limit === undefined ? '' : 'limit=' + limit,
          kind ? 'kind=' + kind : '',
        ].filter(Boolean)
        const suffix = fields.length ? '?' + fields.join('&') : ''
        check(articleApi.list(query), '/api/articles' + suffix)
        check(articleApi.summaries(query), '/api/articles/summaries' + suffix)
      }
check(articleApi.list(), '/api/articles')
check(articleApi.summaries(), '/api/articles/summaries')
check(articleApi.get('a/b +文?'), '/api/articles/by-key/a%2Fb%20%2B%E6%96%87%3F')
check(articleApi.list({kind:'video', limit:0}), '/api/articles?kind=video&limit=0')
check(siteContentApi.home(), '/api/site/home')
check(siteContentApi.homeSummary(), '/api/site/home-summary')
check(siteContentApi.categories(), '/api/site/categories')
for (const kind of ['news','product','video']) check(siteContentApi.categories(kind), '/api/site/categories?kind=' + kind)
const failure = new Error('cancelled')
const cancelled = createSiteContentReads(() => Promise.reject(failure))
await assert.rejects(cancelled.articleApi.summaries(), error => error === failure)
console.log('Public site reads: ' + checks + ' exact calls, response identity and cancellation passed')
