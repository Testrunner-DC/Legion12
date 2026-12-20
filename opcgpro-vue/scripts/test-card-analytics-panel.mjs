import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'

const source = readFileSync(new URL('../src/l12/site/AdminCardAnalyticsPanel.vue', import.meta.url), 'utf8')

assert.match(source, /import SingleCardPicker,[\s\S]*from '@\/l12\/SingleCardPicker\.vue'/,
  'analytics must reuse the shared card picker')
assert.match(source, /<SingleCardPicker v-if="pickerOpen"[^>]*@select="chooseCard"/,
  'single-card selection must be wired to the shared picker')
assert.doesNotMatch(source.match(/<SingleCardPicker v-if="pickerOpen"[^>]*>/)?.[0] || '', /allowed-types|:items/,
  'analytics must allow the full catalog rather than narrowing picker card types')

for (const range of ["applyRange('all')", "applyRange('7d')", "applyRange('30d')", "applyRange('season')"])
  assert.ok(source.includes(range), `missing analytics time range: ${range}`)
assert.match(source, /currentSeason\.value\?\.id/,
  'current-season range must use the authoritative operations-policy season id')

assert.match(source, /page: listPage\.value[\s\S]*limit: listPageSize[\s\S]*sort: serverSort\(\)[\s\S]*direction: sortDirection\.value/,
  'list view must delegate sorting and bounded pagination to the server')
assert.doesNotMatch(source, /2000|完整筛选清单|visibleListItems|analyticsListLimit/,
  'list view must not restore full-list retrieval or local pagination')
for (const key of ['name', 'sampleSize', 'inclusionRate', 'winRate', 'gih', 'iwd', 'coverage'])
  assert.ok(source.includes(`setSort('${key}')`), `missing sortable analytics column: ${key}`)

assert.match(source, /activeTab === 'single'/, 'single-card dashboard must remain available')
assert.match(source, /const activeTab = ref<AnalyticsTab>\('list'\)/, 'open the bounded list first')
assert.match(source, /\['表现', '使用', '构筑', '对阵', '历史', '证据'\]/, 'independent detail sections')
assert.match(source, /activeTab === 'list'/, 'sortable card list must be a separate subtab')
assert.match(source, /activeTab === 'master'/, 'master analytics must be a separate subtab')
assert.match(source, /AdminMasterAnalyticsPanel/, 'master analytics subtab must use its dedicated panel')
assert.match(source, /import PagedCollection from '\.\/PagedCollection\.vue'/,
  'long detail breakdowns must use the shared bounded pagination component')
assert.match(source, /onMounted\([\s\S]*activeTab.value === 'list' && initial === listRequest\) void loadAnalytics\(\)/,
  'only an untouched list can load the first server page on mount')
assert.doesNotMatch(source, /onMounted\([\s\S]*await loadAnalytics\(\)/,
  'the startup must not block on full list retrieval')
assert.match(source, /function observedPercent[\s\S]*coverageStatus === 'complete'/,
  'usage-rate enrichment must preserve unknown coverage instead of fabricating zeroes')

assert.match(source, /reason !== 'insufficient-sample'[\s\S]*样本不足/,
  '样本不足必须与"没有这张卡"分开呈现，不能用 404 文案代替')
assert.match(source, /factsLoaded === false[\s\S]*未加载/,
  '列表未读事实时必须标成未加载，不能把 0 当成从未发生')

console.log('card analytics panel contract checks passed')
await import('./test-admin-analytics-request-scope.mjs')
