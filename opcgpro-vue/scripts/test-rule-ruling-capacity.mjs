import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
import { parse } from '@vue/compiler-sfc'
import { computed, nextTick, ref } from 'vue'

const read = name => readFileSync(new URL('../src/l12/' + name, import.meta.url), 'utf8')
function run(source, environment) {
  const js = ts.transpileModule(source, {
    compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.CommonJS },
  }).outputText
  return new Function(...Object.keys(environment), js)(...Object.values(environment))
}
const data = {}
run(read('data/ruleCenterData.ts'), {
  exports: data, require: () => ({ QA_ENTRIES: [], RULE_BLOCKS: [] }),
})
const rows = Array.from({ length: 10_000 }, (_, index) => ({
  ...data.BUILT_IN_RULINGS[0], id: 'RULE-' + index, question: '测试裁定 ' + index, answer: '说明',
  status: index % 2 ? 'pending' : 'published', cardIds: [], productIds: [], sourceIds: [], supersedes: [],
}))
const draft = data.serializeRulingDocument(rows)
assert(draft.includes('测试裁定') && !draft.includes('\n'))
assert.equal(data.withPendingRulingSeeds(data.parseRulingDocument(draft)).length, 10_000)
assert.throws(() => data.serializeRulingDocument([...rows, rows[0]]), /10000/)
const large = rows.map(row => ({ ...row, answer: '甲'.repeat(200) }))
assert.throws(() => data.serializeRulingDocument(large), /8 MiB/)

const calls = []
const summary = { id: 'history-1', action: 'rule-item-publish', sourceBatchId: 'rules.rulings/entries/RULE-2' }
const adminApi = {
  getContent: async key => key === 'rules.rulings'
    ? { draftValue: draft, publishedValue: data.serializeRulingDocument(rows.filter(row => row.status === 'published')), version: 8 }
    : { draftValue: '{}', publishedValue: '{}', version: 3 },
  contentBatches: async query => {
    calls.push(query)
    if (query.summaryOnly) return [summary]
    assert.equal(query.batchId, summary.id)
    return [{ ...summary, items: [{ previousValue: '{}', publishedValue: draft }] }]
  },
}
const source = parse(read('site/AdminRuleRulingsPanel.vue')).descriptor.scriptSetup.content
const ui = run(source + `
  return { load, readFailure, selectWorkspace, workspaceCounts, documentType, rulingQuery, rulingPage,
    activeRulingItems, togglePublishQueue, pendingPublishCount, revealDraftItem, showHistoryItem,
    historyDetails, ruleHistory, removeRuling, entries }
`, {
  exports: {}, defineEmits: () => () => {}, document: { getElementById: () => null },
  require: () => ({
    ...data, ref, computed, nextTick, onMounted: () => {}, adminApi, loadDeckCatalog: async () => [],
    cardProductsForIds: () => [], loadSiteMediaReferences: async () => [],
    useActionGate: () => ({}), useAdminRiskAction: () => ({}),
  }),
})
await ui.load()
assert.equal(ui.readFailure.value, '')
assert.deepEqual(calls, [], 'History must not load with the editors')
assert.equal(ui.workspaceCounts.value.drafts, 5000)
assert.equal(ui.workspaceCounts.value.published, 5000)
ui.documentType.value = 'ruling'
assert.equal(ui.activeRulingItems.value.length, 40)
ui.rulingPage.value = 125
assert.equal(ui.activeRulingItems.value.at(-1).index, 9999)
ui.rulingQuery.value = 'RULE-9997'
assert.equal(ui.activeRulingItems.value.length, 1)
ui.removeRuling(ui.activeRulingItems.value[0].index)
assert.equal(ui.entries.value[9997].id, 'RULE-9998')
await ui.revealDraftItem('RULE-9999')
assert.equal(ui.activeRulingItems.value.at(-1).item.id, 'RULE-9999')
for (let i = 0; i < 501; i++) ui.togglePublishQueue('rules.rulings', 'entries', 'RULE-' + i)
assert.equal(ui.pendingPublishCount.value, 500)
ui.togglePublishQueue('rules.rulings', 'entries', 'RULE-1')
assert.equal(ui.pendingPublishCount.value, 499)

ui.selectWorkspace('history')
await nextTick()
assert.deepEqual(calls, [{ summaryOnly: true }])
const batch = ui.ruleHistory.value[0]
const opened = { currentTarget: { open: true } }
await ui.showHistoryItem(batch, opened)
await ui.showHistoryItem(batch, opened)
assert.equal(calls.length, 2)
assert.equal(ui.historyDetails.value[batch.id].after, '测试裁定 2')
assert(!JSON.stringify(ui.historyDetails.value).includes('RULE-9999'))
const site = parse(read('site/AdminSiteContentPanel.vue')).descriptor.scriptSetup.content
assert(site.includes('await adminApi.contentBatches({ summaryOnly: true })'))
const inspector = run(site.slice(site.indexOf('let historyRequest = 0'), site.indexOf('function dismiss()')) +
  'return { showBatch, batchDetail }', {
  ref, adminApi: { contentBatches: async query => {
    calls.push(query)
    return [{ id: 'site-1', items: [{ key: 'rules.notice', publishedValue: '公告' }] }]
  } },
})
const siteBatch = { id: 'site-1' }
await inspector.showBatch(siteBatch, { currentTarget: { open: false } })
await inspector.showBatch(siteBatch, opened)
await inspector.showBatch(siteBatch, opened)
assert.deepEqual(calls.slice(2), [{ batchId: 'site-1' }])
assert.equal(inspector.batchDetail('site-1', 'rules.notice').publishedValue, '公告')
assert.equal(inspector.batchDetail('site-1', 'rules.rulings'), undefined)
console.log('10,000 rulings, UTF-8 size, pagination, cross-page edits, queue bound and both on-demand histories passed')
