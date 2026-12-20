import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { createRequire } from 'node:module'
import vm from 'node:vm'
import { parse, compileScript } from '@vue/compiler-sfc'
import ts from 'typescript'
import * as Vue from 'vue'
import * as analyticsOrder from '../src/l12/site/analyticsOrder.ts'
import * as handMetrics from '../src/l12/site/cardHandMetrics.ts'

// Execute the real script-setup with Vue's reactivity/lifecycle, without a DOM,
// a server, copied request logic, or any real analytics/session data.
const require = createRequire(import.meta.url)
const catalog = ['A', 'B'].map(id => ({ id, number: id, nameZh: `主宰${id}`, cardType: 'master' }))
catalog.push({ id: 'C', number: 'C', nameZh: '合成军团', cardType: 'legion' })
const deferred = () => { let resolve, reject; const promise = new Promise((a, b) => { resolve = a; reject = b }); return { promise, resolve, reject } }
const flush = async () => { for (let i = 0; i < 5; i++) { await Promise.resolve(); await Vue.nextTick() } }
const reportFor = id => ({ selectedMasterId: id || null, items: catalog.filter(c => c.cardType === 'master').map(c => ({ masterId: c.id, participantSamples: 31 })), matchups: [], trend: [], popularDecks: id ? [{ signature: id, samples: 31, wins: 15, winRate: .5, cards: [] }] : [] })
const renderer = Vue.createRenderer({
  createElement: () => ({ children: [] }), createText: () => ({}), createComment: () => ({}),
  insert(child, parent) { parent.children.push(child) }, remove() {}, setText() {}, setElementText() {},
  parentNode: () => null, nextSibling: () => null, patchProp() {},
})
function mount(file, overrides = {}, props = {}) {
  const source = readFileSync(new URL(`../src/l12/${file}`, import.meta.url), 'utf8')
  const { descriptor } = parse(source)
  const script = compileScript(descriptor, { id: file })
  const code = ts.transpileModule(script.content, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  const module = { exports: {} }
  const notices = []
  const platform = {
    adminSample: { revision: '', until: '' }, adminStudyDate: () => new Date(),
    adminApi: {}, getEffectiveOperationsPolicy: async () => ({ season: { id: 'S1', name: '合成赛季' } }),
    platformState: Vue.reactive({ token: 'fixture-admin-token', account: {
      id: 'fixture-admin', username: '分析夹具管理员', role: 'admin', createdAt: '2026-01-01T00:00:00Z', publicHistory: false,
      permissions: ['admin.analytics.read'], permissionVersion: 1,
    } }),
    authState: Vue.reactive({ initialized: true, verified: true, refreshing: false }),
    ...(overrides['@/l12/platform'] || {}),
  }
  const imports = {
    vue: Vue,
    './cardHandMetrics': handMetrics,
    './analyticsOrder': analyticsOrder,
    '../horizontalScrollArrows': { vHorizontalScrollArrows: {} },
    './horizontalScrollArrows': { vHorizontalScrollArrows: {} },
    '@/l12/decks': { loadDeckCatalog: async () => catalog }, './decks': { loadDeckCatalog: async () => catalog, filterableCardCost: c => c.cost ?? null },
    '@/l12/specialAssets': { masterProfileUrl: id => id }, './mobileViewport': { landscapeTeleportTarget: () => 'body' },
    './cardPresentation': { cardTypeFilterKey: value => value, cardTypeLabel: value => value, isHorizontalCardType: () => false },
    './factionPresentation': { factionLabel: value => value, isOfficialFaction: () => true, normalizeFactionKey: value => value },
    ...overrides,
    '@/l12/platform': platform,
  }
  vm.runInNewContext(code, { module, exports: module.exports, require: id => imports[id] ?? (id.endsWith('.vue') ? { default: {} } : require(id)), Date, Map, Set, Error, console }, { filename: file })
  const component = module.exports.default
  component.render = () => null
  const vnode = Vue.h(component, { ...props, onNotice: message => notices.push(message) })
  const root = { children: [] }
  renderer.render(vnode, root)
  return { state: vnode.component.setupState, notices, source, unmount: () => renderer.render(null, root) }
}
async function masterFixture() {
  const calls = []
  const fixture = mount('site/AdminMasterAnalyticsPanel.vue', { '@/l12/platform': {
    adminApi: {
      masterAnalytics: query => { const call = { query, ...deferred() }; calls.push(call); return call.promise },
      cardAnalytics: query => { const call = { query, ...deferred() }; calls.push(call); return call.promise },
    },
    getEffectiveOperationsPolicy: async () => ({ season: { id: 'S1', name: '合成赛季' } }),
  } })
  await flush()
  assert.equal(calls.length, 1)
  calls[0].resolve(reportFor('')); await flush()
  return { ...fixture, calls }
}
const cases = []
async function test(name, run) { try { await run(); cases.push({ name, passed: true }) } catch (error) { cases.push({ name, passed: false, error: error.message.split('\n').slice(0, 4).join(' ') }) } }

await test('master ending filters invalidate prior drilldowns and require the server to echo the applied scope', async () => {
  const f = await masterFixture()
  try {
    f.state.excludeOutcomes = 'interrupted,surrender'
    assert.equal(f.state.report, null)
    f.state.chooseMaster('B')
    assert.equal(f.calls[1].query.excludeOutcomes, 'interrupted,surrender')
    f.calls[1].resolve(reportFor('B')); await flush()
    assert.equal(f.state.appliedScope, null)
    f.state.chooseMaster('B')
    const outcomes = { excluded: 'interrupted,surrender' }
    f.calls[2].resolve({ ...reportFor('B'), outcomes, cards: { summary: { outcomes } } }); await flush()
    assert.equal(f.state.appliedScope.excludeOutcomes, outcomes.excluded)
    f.state.excludeOutcomes = ''
    assert.equal(f.state.report, null)
  } finally { f.unmount() }
})

await test('master A→B→B reply→A reply keeps B report and drilldown', async () => {
  const f = await masterFixture()
  try {
    f.state.chooseMaster('A'); f.state.chooseMaster('B')
    f.calls[2].resolve(reportFor('B')); await flush()
    if (f.state.choosePopularDeck) f.state.choosePopularDeck(f.state.report.popularDecks[0])
    else f.state.popularDeck = f.state.report.popularDecks[0]
    f.calls[1].resolve(reportFor('A')); await flush()
    assert.equal(f.state.report.selectedMasterId, 'B')
    assert.equal(f.state.appliedScope.masterId, 'B')
    assert.equal(f.state.popularDeck.signature, 'B')
    f.state.choosePopularDeck(reportFor('A').popularDecks[0])
    assert.equal(f.state.popularDeck.signature, 'B', 'stale drilldown object must be ignored')
  } finally { f.unmount() }
})
await test('old success/failure/finally cannot clear current loading or emit an error', async () => {
  const f = await masterFixture()
  try {
    f.state.chooseMaster('A'); f.state.chooseMaster('B')
    f.calls[1].resolve(reportFor('A')); await flush()
    assert.equal(f.state.loading, true)
    assert.equal(f.notices.length, 0)
    assert.equal(f.state.report, null)
    f.state.chooseMaster('A'); f.state.chooseMaster('B')
    f.calls[3].reject(new Error('old failure')); await flush()
    assert.equal(f.state.loading, true)
    assert.equal(f.notices.length, 0)
    assert.equal(f.state.report, null)
    f.calls[2].resolve(reportFor('B')); await flush()
    assert.equal(f.state.loading, true, 'older B response cannot revive an ABA scope')
    assert.equal(f.state.report, null)
    f.calls[4].reject(new Error('current failure')); await flush()
    assert.equal(f.state.loading, false)
    assert.equal(f.state.report, null)
    assert.equal(f.state.appliedScope, null)
    assert.deepEqual(f.notices, ['current failure'])
  } finally { f.unmount() }
})
await test('local master sort shares both axes and does not invalidate the report', async () => {
  const f = await masterFixture()
  try {
    f.state.report.items[1].participantSamples = 48
    f.state.masterOrder = 'usage:desc'
    assert.equal(f.state.overview[0].masterId,'B')
    assert.equal(f.state.matrixRows[0].id,'B')
    f.state.masterOrder = 'usage:asc'
    assert.equal(f.state.matrixRows[0].id,'A')
    assert.equal(f.calls.length,1)
  } finally { f.unmount() }
})
await test('master appendix paging preserves filters, ignores late pages and rejects mismatched versions', async () => {
  const f = await masterFixture()
  try {
    const page = {total:24,page:1,items:[],summary:{sampleSize:31,versionScope:{appliedEffectVersion:'v1'}}}
    f.state.chooseMaster('A')
    f.calls[1].resolve({...reportFor('A'),cards:page}); await flush()
    const first = f.state.loadCardPage(2)
    const second = f.state.loadCardPage(1,'coverage:asc')
    assert.equal(f.calls[2].query.masterId,'A')
    assert.equal(f.calls[2].query.page,2)
    assert.equal(f.calls[2].query.limit,20)
    assert.equal(f.calls[2].query.sort,'iwd')
    assert.equal(f.calls[3].query.direction,'asc')
    assert.equal(f.calls[3].query.sort,'coverage')
    f.calls[3].resolve({...page,items:[{cardId:'X'}]}); await second
    f.calls[2].resolve({...page,page:2}); await first
    assert.equal(f.state.appendix.items[0].cardId,'X')
    const wrong = f.state.loadCardPage(2)
    f.calls[4].resolve({...page,page:2,summary:{sampleSize:31,versionScope:{appliedEffectVersion:'v2'}}})
    await wrong
    assert.match(f.state.cardError,/范围已变化/)
    assert.equal(f.state.appendix,null)
    const late = f.state.loadCardPage(2)
    f.state.chooseMaster('B')
    f.calls[5].resolve({...page,page:2}); await late
    assert.equal(f.state.appendix,undefined)
  } finally { f.unmount() }
})
await test('complete scope invalidates pending replies including ABA without another request', async () => {
  for (const change of [s => { s.from = '2026-01-01' }, s => { s.to = '2026-01-31' }, s => { s.opponentMasterId = 'B' }, s => { s.minimumSample = 60 }, s => { s.range = 'season' }, s => { s.effectVersion = 'all' }, s => { s.currentSeason = { id: 'S2', name: '新赛季' } }, s => { s.selectedMasterId = 'B'; s.selectedMasterId = 'A' }]) {
    const f = await masterFixture()
    try {
      f.state.chooseMaster('A'); change(f.state)
      f.calls[1].resolve(reportFor('A')); await flush()
      assert.equal(f.state.report, null)
      assert.equal(f.state.appliedScope, null)
      assert.equal(f.state.loading, false)
    } finally { f.unmount() }
  }
})
await test('unmount invalidates pending request and late mounted bootstrap', async () => {
  const f = await masterFixture()
  f.state.chooseMaster('A'); f.unmount(); f.calls[1].reject(new Error('unmounted')); await flush()
  assert.equal(f.notices.length, 0)
  assert.equal(f.state.report, null)
  const gate = deferred(); let requests = 0
  const late = mount('site/AdminMasterAnalyticsPanel.vue', { '@/l12/platform': { adminApi: { masterAnalytics: async () => { requests++; return reportFor('') } }, getEffectiveOperationsPolicy: () => gate.promise } })
  late.unmount(); gate.resolve({ season: { id: 'S1', name: 'late' } }); await flush()
  assert.equal(requests, 0)
})
await test('master current/all query, truthful sample scope, response selected-master binding', async () => {
  const f = await masterFixture()
  try {
    assert.match(f.source, /v-model="effectVersion"[\s\S]*value="current"[\s\S]*value="all"/)
    f.state.effectVersion = 'all'; f.state.chooseMaster('B')
    assert.equal(f.calls[1].query.effectVersion, 'all')
    f.calls[1].resolve(reportFor('A')); await flush()
    assert.equal(f.state.selected, undefined, 'mismatched response cannot open another master drilldown')
    assert.equal(f.state.report, null)
    assert.equal(f.state.appliedScope, null)
    f.state.chooseMaster('B'); f.calls[2].resolve(reportFor('B')); await flush()
    assert.match(f.state.masterScopeSample, /62 份参赛方样本/)
    assert.match(f.state.masterScopeItems.join(' '), /引擎构建.*卡池/)
    assert.match(f.state.masterScopeItems.join(' '), /跨版本.*观察/)
    assert.equal(f.state.minimum, 30)
    f.state.minimumSample = 32
    f.state.chooseMaster('B')
    assert.equal(f.calls[3].query.minimumSample, 32)
    const scoped = reportFor('B')
    scoped.items[0].winRate = 1
    scoped.items[1] = { ...scoped.items[1], winRate: 0, participantSamples: 32 }
    f.calls[3].resolve(scoped); await flush()
    assert.equal(f.state.matrixRows[0].winRate, null)
    assert.equal(f.state.matrixRows[1].winRate, 0)
    assert.equal(handMetrics.sampledRate(0, 30), '0.0%')
    assert.equal(handMetrics.sampledRate(1, 29), '—')
    assert.equal(handMetrics.sampledRate(1, 30, 31), '—')
  } finally { f.unmount() }
})
await test('two master-only picker entries preserve all/clear, filters, and full analysis catalog', async () => {
  const f = mount('site/AdminCardAnalyticsPanel.vue'); await flush()
  try {
    assert.match(f.source, /v-if="masterPickerTarget"[^>]*:allowed-types="\['master'\]"/)
    assert.doesNotMatch(f.source, /<select v-model="filters\.(masterId|opponentMasterId)"/)
    assert.equal(f.state.masterPickerItems.length, 2)
    for (const field of ['masterId', 'opponentMasterId']) {
      f.state.masterPickerTarget = field
      f.state.chooseMasterFilter({ id: 'C', cardType: 'legion' })
      assert.equal(f.state.filters[field], '')
      f.state.chooseMasterFilter(f.state.masterPickerItems[0])
      assert.equal(f.state.filters[field], 'A')
      assert.equal(f.state.masterPickerTarget, null)
    }
    f.state.clearMasterFilter('masterId')
    assert.equal(f.state.filters.masterId, '')
    assert.equal(f.state.filters.opponentMasterId, 'A')
    assert.equal(f.state.selectedCardId, '')
    const analysisTag = f.source.match(/<SingleCardPicker v-if="pickerOpen"[^>]*>/)?.[0]
    assert.ok(analysisTag); assert.doesNotMatch(analysisTag, /allowed-types|:items/)
    const picker = mount('SingleCardPicker.vue', {}, { items: f.state.masterPickerItems, allowedTypes: ['master'] })
    try { assert.equal(picker.state.available.length, 2); picker.state.query = '主宰B'; assert.equal(picker.state.filtered[0].id, 'B') } finally { picker.unmount() }
  } finally { f.unmount() }
})
await test('F02 independent non-mirror denominator, yesterday, detail to study and return to same environment', async () => {
  const f = await masterFixture()
  try {
    f.state.throughYesterday = true
    f.state.setRange('7d')
    assert.equal(f.calls[1].query.to, new Date(Date.now() - 86400000).toISOString().slice(0, 10))
    assert.equal(Date.parse(f.calls[1].query.to) - Date.parse(f.calls[1].query.from), 6 * 86400000)
    const source = reportFor('')
    source.items[0] = { ...source.items[0], knownPlayerSamples: 80, topPlayerSamples: 30, participantSamples: 96 }
    source.matchups = [
      { masterId: 'A', opponentMasterId: 'B', wins: 14, samples: 20 },
      { masterId: 'A', opponentMasterId: 'X', wins: 4, samples: 10 },
      { masterId: 'A', opponentMasterId: 'A', wins: 33, samples: 66 },
    ]
    f.calls[1].resolve(source); await flush()
    assert.equal(f.state.overview[0].nonMirrorSamples, 30)
    assert.equal(f.state.overview[0].nonMirrorRate, .6)
    assert.equal(f.state.overview[0].concentration, .375)
    assert.match(f.state.overview[0].interval, /42.3%–75.4%/)
    assert.equal(f.state.overview[1].interval, '—')
    assert.equal(f.state.matrixRows.at(-1).id, 'X')
    f.state.chooseMaster('A')
    f.calls[2].resolve(reportFor('A')); await flush()
    f.state.enterStudy(); await flush()
    assert.equal(f.state.inspected, '')
    assert.equal(f.state.appliedScope.masterId, 'A')
    f.state.viewPane('overview'); await flush()
    assert.equal(f.state.appliedScope.masterId, '')
    assert.equal(f.state.overview[0].nonMirrorSamples, 30)
    assert.equal(f.calls.length, 3)
  } finally { f.unmount() }
})
await test('F03 bounded list loads once, same page survives a detail read, mismatched detail blocked', async () => {
  const queries = []
  const f = mount('site/AdminCardAnalyticsPanel.vue', { '@/l12/platform': { adminApi: {
    cardAnalytics: async query => { queries.push(query); return { items: [{ cardId: 'C' }], total: 1 } },
    cardAnalyticsDetail: async () => ({ summary: { cardId: 'A' } }),
  } } })
  try {
    await flush()
    assert.equal(f.state.activeTab, 'list')
    assert.equal(queries.length, 1)
    assert.equal(queries[0].page, 1)
    assert.equal(queries[0].limit, 20)
    f.state.openCard('C'); await flush()
    assert.equal(f.state.detail, null)
    assert.match(f.state.localError, /不匹配/)
    f.state.switchTab('list')
    assert.equal(f.state.page.items[0].cardId, 'C')
    assert.equal(queries.length, 1)
  } finally { f.unmount() }
})
await test('F04 hidden pick groups cannot leak through step drilldown or filters', async () => {
  const ban = { cardId: 'C', step: 0, initiative: 'first', action: 'ban', origin: 'player', opportunities: 20, selections: 3 }
  const pick = { ...ban, action: 'pick', step: 4, origin: 'server-setup-timeout' }
  const f = mount('site/AdminDisasterObservation.vue', { '@/l12/disasterStrategy': {} }, {
    cards: catalog, masterId: 'A', minimum: 30, data: { selectedMasterId: 'A', privatePickGroupsHidden: true, items: [ban, pick] },
  })
  try {
    assert.equal(f.state.rows.length, 1)
    assert.equal(f.state.ratio(ban), '15.0%')
    assert.equal(f.state.result(ban), '—')
    f.state.target = ban
    assert.equal(f.state.sequence.length, 1)
    f.state.origin = 'server-setup-timeout'
    assert.equal(f.state.target, null)
    assert.equal(f.state.rows.length, 0)
  } finally { f.unmount() }
})
await test('F05 archive has no first-row prefetch, splits modes, rejects a late response after closing', async () => {
  const gate = deferred()
  let reads = 0
  const items = ['ranked', 'tournament', 'friendly', 'casual'].map((modeId, i) =>
    ({ matchId: String(i), status: 'completed', modeId, durationSeconds: i * 10, players: [] }))
  const f = mount('site/AdminMatchesPanel.vue', {
    'vue-router': { useRoute: () => ({ query: {} }), useRouter: () => ({}) }, './adminHistory': { useAdminReturn: () => null },
    '@/l12/platform': { hasPermission: () => true, adminApi: {
      matches: async () => ({ items, total: 4 }), match: () => { reads++; return gate.promise },
    } },
  })
  try {
    await flush()
    assert.equal(reads, 0)
    assert.equal(f.state.summaries.length, 2)
    assert.equal(f.state.summaries[0].average, 0)
    assert.equal(f.state.summaries[1].average, 10)
    f.state.selectMatch('0')
    f.state.clearDetail()
    gate.resolve({ summary: items[0] }); await flush()
    assert.equal(f.state.detail, null)
  } finally { f.unmount() }
})
await test('F06 metric groups share one query and new dates invalidate a late response', async () => {
  const gate = deferred()
  let requests = 0
  const f = mount('site/AdminGlobalAnalyticsSummary.vue', {
    '@/l12/platform': { adminApi: { globalAnalytics: () => { requests++; return gate.promise } } },
  })
  try {
    await flush()
    for (const view of f.state.views) f.state.view = view
    assert.equal(requests, 1)
    f.state.from = '2026-01-01'
    gate.resolve({ days: [{ date: '2026-01-02', pageViews: 2 }] }); await flush()
    assert.equal(f.state.report, null)
    assert.equal(f.state.latest, undefined)
  } finally { f.unmount() }
})
await test('sample drawer keeps an empty main deck distinct from an unavailable count', async () => {
  const f = mount('site/AdminSampleSwitch.vue')
  try {
    assert.equal(f.state.mainCountLabel(43), '43 张主牌')
    assert.equal(f.state.mainCountLabel(0), '缺少主牌')
    for (const value of [null, undefined, -1, 0.5]) assert.equal(f.state.mainCountLabel(value), '主牌数量不可用')
  } finally { f.unmount() }
})

for (const result of cases) console.log(`${result.passed ? 'PASS' : 'FAIL'} ${result.name}${result.error ? `: ${result.error}` : ''}`)
assert.equal(cases.filter(result => !result.passed).length, 0, `${cases.length} real analytics component cases`)
