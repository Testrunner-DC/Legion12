import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
import { createServer } from 'vite'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const out = process.env.L12_QA_OUT || 'D:/GPT/Legion12/artifacts/batch302-analytics'
const require = createRequire(import.meta.url)
const { chromium } = require(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
fs.mkdirSync(out, { recursive: true })

const entry = `
import { createApp, h } from 'vue'
import Panel from '/src/l12/site/AdminCardAnalyticsPanel.vue'
import { adminApi } from '/src/l12/platform.ts'
import '/src/style.css'
const coverage={schemaVersion:2,supportedKinds:[],exactFacts:90,inferredFacts:0,partialFacts:0,exactDeckSnapshots:40,inferredDeckSnapshots:0,privateDuringActiveMatch:false,metrics:[],limitations:['合成验证数据；描述性关联不代表因果。']}
const uncertainty={status:'available',method:'wilson',low:.02,high:.14,reason:null}
const makeItem=(cardId,index)=>({cardId,sampleSize:index+9,eligibleSampleSize:100,includedMatches:index,averageQuantity:2,inclusionRate:index/100,wins:Math.ceil(index/2),winRate:.5,winRateConfidence:{low:.35,high:.65},factsLoaded:false,handCoverageSamples:index,unknownHandSamples:7,notStartedSamples:2,exactDrawCoverageSamples:index,gihSamples:index,gihWins:Math.ceil(index*.6),gihWinRate:.6,gihWinRateConfidence:{low:.45,high:.72},gnsSamples:0,gnsWins:0,gnsWinRate:null,gnsWinRateConfidence:null,inHandWinRateDelta:null,inHandWinRateDeltaConfidence:null,baselineWinRate:.42,baselineWinRateConfidence:{low:.3,high:.55},winRateDelta:.08,winRateDeltaConfidence:{low:.02,high:.14},drawnMatches:index,playedMatches:index,drawnSamples:index,playedSamples:index,activatedSamples:index,settledSamples:index,resolvedSamples:index,negatedSamples:0,fizzledSamples:0,activatedCount:index,resolvedCount:index,negatedCount:0,fizzledCount:0,coverage,sampleStructure:{participantSamples:index,distinctMatches:index,distinctPlayers:index,knownPlayerSamples:index,anonymousPlayerSamples:0,maximumPlayerContribution:1,maximumPlayerContributionRate:1/index,dependencyStatus:'available',uncertainty},comparison:{carriedSamples:index,comparisonSamples:index,insufficientStrata:0,excludedIncludedSamples:0,winRate:.42,delta:.08,weighting:'included-sample',uncertainty},usage:{metrics:['draw','play','activation','settlement'].map(metric=>({metric,observedParticipantSamples:index,eventCount:index,exactFacts:index,inferredFacts:0,partialFacts:0,eligibleSamples:index,coverageStatus:'complete'}))}})
const listItems=Array.from({length:23},(_,index)=>makeItem('QA-'+String(index+1).padStart(3,'0'),index+31))
listItems[1]={...listItems[1],gihSamples:29,handCoverageSamples:29,unknownHandSamples:10}
listItems[2]={...listItems[2],handCoverageSamples:undefined,unknownHandSamples:undefined,notStartedSamples:undefined}
listItems[3]={...listItems[3],sampleSize:79,gihSamples:40,gnsSamples:30,gnsWins:12,gnsWinRate:.4,handCoverageSamples:70,inHandWinRateDelta:.2}
listItems[4]={...makeItem('QA-005',20),sampleSize:29,wins:29,winRate:1}
listItems[5]={...makeItem('QA-006',21),sampleSize:30,wins:0,winRate:0}
const currentBuild='l12-engine/2026.12.13+local/1234567890abcdef12345678'
function versions(q,card=false,matches=100,samples=100) {
  const all=q.effectVersion==='all'
  const chosen=all?null:q.effectVersion==='current'?currentBuild:q.effectVersion
  const span={versions:all?2:1,firstUtc:'2026-09-02T10:15:00Z',lastUtc:'2026-09-06T12:30:00Z'}
  const environment={...span,matches,samples}
  const carrying=card?{...span,matches:40,samples:49,firstUtc:'2026-09-03T12:10:00Z'}:null
  const focus=carrying||environment
  const group={effectVersion:chosen||currentBuild,matches:focus.matches,samples:focus.samples,firstUtc:focus.firstUtc,lastUtc:focus.lastUtc,seasonId:'S1',rulesVersion:'R1'}
  return {appliedEffectVersion:chosen,environment,carrying,groups:all?[
    {...group,firstUtc:'2026-09-04T00:00:00Z',matches:focus.matches-10,samples:focus.samples-10},
    {...group,effectVersion:currentBuild.replace('13+local','12+local'),lastUtc:'2026-09-03T18:30:00Z',matches:10,samples:10}
  ]:[group]}
}
window.buildId=currentBuild
window.listCalls=[];window.detailCalls=[]
const endings=(q,card=false)=>({
 visible:107,draws:2,invalid:1,unfinished:1,insufficient:3,eligible:100,selected:q.excludeOutcomes?92:100,
 interrupted:2,selectedInterrupted:q.excludeOutcomes?0:2,excluded:q.excludeOutcomes||'',
 beforeSamples:card?49:100,beforeWins:card?25:54,afterSamples:card?49:(q.excludeOutcomes?92:100),
 afterWins:card?25:(q.excludeOutcomes?51:54),
 reasons:{normal:80,surrender:12,'operation-timeout':5,'total-timeout':0,'disconnect-timeout':3,other:0,unknown:0}
})
adminApi.cardAnalytics=async query=>{window.listCalls.push({...query});const offset=((query.page||1)-1)*(query.limit||20);return {items:listItems.slice(offset,offset+(query.limit||20)),total:listItems.length,page:query.page||1,pageSize:query.limit||20,summary:{versionScope:versions(query,false,endings(query).selected,endings(query).afterSamples),eligibleMatches:endings(query).selected,sampleSize:endings(query).afterSamples,coverage,outcomes:endings(query)}}}
adminApi.cardAnalyticsDetail=async(cardId,query)=>{window.detailCalls.push({cardId,...query});const item=makeItem(cardId,40)
  const activation = item.usage.metrics.find(m => m.metric==='activation')
  const settlement = item.usage.metrics.find(m => m.metric==='settlement')
  Object.assign(item, {factsLoaded:true,activatedSamples:12,activatedCount:24,settledSamples:0,
    resolvedSamples:0,resolvedCount:0,negatedSamples:0,negatedCount:0,fizzledSamples:0,fizzledCount:1})
  Object.assign(activation,{observedParticipantSamples:12,eventCount:24,exactFacts:17,partialFacts:5,inferredFacts:2,
    eligibleSamples:null,coverageStatus:'event-observed-only',participantCoverage:{exact:12,partialOrInferredOnly:6,unknown:31}})
  Object.assign(settlement,{observedParticipantSamples:0,eventCount:1,exactFacts:0,partialFacts:1,inferredFacts:0,
    eligibleSamples:null,coverageStatus:'event-observed-only',participantCoverage:{exact:0,partialOrInferredOnly:1,unknown:48}})
  if(query.masterId && !query.opponentMasterId) {
    item.fizzledCount=0
    Object.assign(settlement,{eventCount:0,partialFacts:0,participantCoverage:{exact:0,partialOrInferredOnly:0,unknown:49}})
  }
  if(query.masterId && query.opponentMasterId) {
    item.settledSamples=3; item.resolvedSamples=3; item.resolvedCount=5
    Object.assign(settlement,{eventCount:6,exactFacts:5,observedParticipantSamples:3,
      participantCoverage:{exact:3,partialOrInferredOnly:1,unknown:45}})
  }
  if(query.effectVersion==='all') {
    delete activation.participantCoverage
    settlement.participantCoverage.unknown=49
  }
  return {versionScope:versions(query,true,endings(query).selected,endings(query).afterSamples),outcomes:endings(query,true),summary:item,handSources:{openingDirect:12,openingDraw:16,exchanged:5,redrawn:4,drawn:11,searched:6,returned:3,generated:2},breakdowns:[{dimension:'season',value:query.seasonId||'all',sampleSize:40,eligibleSampleSize:80,wins:20,winRate:.5,winRateConfidence:{low:.35,high:.65},baselineWinRate:.42,baselineWinRateConfidence:{low:.3,high:.55},winRateDelta:.08,winRateDeltaConfidence:{low:.02,high:.14}}],quantityDistribution:[{quantity:2,sampleSize:40,wins:20,winRate:.5}],turnDistribution:[{turn:2,firstDrawSamples:20,firstPlaySamples:10}],matchups:[],recentMatches:[],coverage}}
createApp({render:()=>h('main',{class:'fixture',style:{width:'100%',minHeight:'100vh'}},[h(Panel)])}).mount('#app')
`

const server = await createServer({ root, configLoader: 'runner', cacheDir: path.join(out, 'vite-cache'), server: { host: '127.0.0.1', port: 0 }, plugins: [{
  name: 'batch302-analytics-fixture',
  resolveId(id) { if (id === '/__batch302__.js') return id },
  load(id) { if (id === '/__batch302__.js') return entry },
  configureServer(vite) { vite.middlewares.use((req, res, next) => {
    if (req.url?.match(/^\/__batch302__(?:\?|$)/)) {
      res.setHeader('Content-Type', 'text/html')
      res.end('<div id="app"></div><script type="module" src="/@vite/client"></script><script type="module" src="/__batch302__.js"></script>')
      return
    }
    next()
  }) },
}] })

let browser
try {
  await server.listen()
  browser = await chromium.launch({ headless: true, channel: 'msedge' })
  const page = await browser.newPage({ viewport: { width: 1440, height: 1000 }, timezoneId: 'America/Los_Angeles' })
  await page.clock.setFixedTime(new Date('2026-10-01T00:30:00Z'))
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    if (url.pathname === '/api/operations/effective-policy') return route.fulfill({
      contentType: 'application/json',
      body: JSON.stringify({ version: 1, season: { id: 'S302', name: '合成赛季', status: 'active', startsAt: '2026-09-01T00:00:00Z' }, disasterCardIds: [], matchModes: [], defaultRoomConfig: { matchModeId: 'ranked', spectating: 'public', handVisibility: 'request', disasterMode: 'season' }, seasonDisasterModeAvailable: true, cardRestrictions: [], defaultPresetDeckIds: [], maintenance: { enabled: false, active: false, entryBlocked: false, status: 'open', message: '', broadcastMessage: '', advanceBroadcastHours: 0, expectedDurationHours: 0 }, announcements: [] }),
    })
    return url.hostname === '127.0.0.1' ? route.continue() : route.abort()
  })
  await page.goto('http://127.0.0.1:' + server.httpServer.address().port + '/__batch302__')
  await page.getByRole('button', { name: '单卡仪表盘', exact: true }).click()
  const showPerformance = async () => {
    await page.getByRole('button', { name: '表现', exact: true }).click()
    await page.getByText('样本可靠性', { exact: true }).waitFor()
  }
  const analyzeButton = page.getByRole('button', { name: '分析卡牌', exact: true })
  await analyzeButton.waitFor()
  assert.equal((await analyzeButton.innerText()).trim(), '分析卡牌', 'single-card picker button must keep only the action label')
  const analyzeGeometry = await analyzeButton.evaluate(button => ({
    height: Math.round(button.getBoundingClientRect().height), align: getComputedStyle(button).alignItems,
    justify: getComputedStyle(button).justifyContent, textAlign: getComputedStyle(button).textAlign,
  }))
  assert.deepEqual(analyzeGeometry, { height: 44, align: 'center', justify: 'center', textAlign: 'center' })
  assert.equal(await page.getByText('选择一张卡查看事实仪表盘').count(), 1, 'single-card view must not auto-select a list row')
  assert.equal(await page.locator('.sample-contract').count(), 0, 'system-style analytics guidance must not occupy a persistent row')
  assert.equal(await page.getByText(/统计单位为.*低于.*统计缓存/).count(), 0, 'implementation and cache guidance must not be shown as persistent copy')
  const peerButtons = await page.locator('.module-tabs button').evaluateAll(buttons => buttons.map(button => ({
    width: Math.round(button.getBoundingClientRect().width), height: Math.round(button.getBoundingClientRect().height),
    align: getComputedStyle(button).alignItems, justify: getComputedStyle(button).justifyContent,
    wrap: getComputedStyle(button).whiteSpace,
  })))
  assert.equal(new Set(peerButtons.map(button => button.width)).size, 1, 'peer tabs must have equal width')
  assert.equal(new Set(peerButtons.map(button => button.height)).size, 1, 'peer tabs must have equal height')
  assert.ok(peerButtons.every(button => button.align === 'center' && button.justify === 'center' && button.wrap === 'normal'), 'peer tabs must align and wrap consistently')

  await analyzeButton.click()
  await page.getByRole('dialog', { name: '选择要分析的卡牌' }).waitFor()
  await page.locator('.single-card-actions').first().getByRole('button', { name: '选择', exact: true }).click()
  await showPerformance()
  assert.match(await page.locator('.hand-status').innerText(), /状态未知 7 份/)
  assert.match(await page.locator('.card-heading').innerText(), /暂无确认未上手样本/)
  assert.equal(await page.locator('.conclusion-strip').getAttribute('data-tone'), 'neutral')
  const help = page.getByRole('button', { name: '上手数据口径', exact: true })
  await help.click()
  const drawer = page.getByRole('dialog', { name: '上手数据口径' })
  assert.equal(await page.getByRole('button', { name: '上手数据口径' }).count(), 1)
  await drawer.screenshot({ path: path.join(out, 'hand-scope.png') })
  await drawer.waitFor()
  assert.match(await drawer.innerText(), /调度前见过/)
  const sources = drawer.getByRole('region', { name: '本卡入手来源' })
  assert.match(await sources.innerText(), /起手直入\s*12/)
  assert.match(await sources.innerText(), /调度换出\s*5/)
  assert.match(await sources.innerText(), /同名生成牌\s*2/)
  await page.keyboard.press('Escape')
  await drawer.waitFor({ state: 'hidden' })
  assert.ok(await help.evaluate(el => document.activeElement === el))
  await page.screenshot({ path: path.join(out, 'single-desktop.png'), fullPage: true })
  const useMetrics = () => page.getByRole('button', { name: '使用', exact: true }).click()
  await useMetrics()
  const effects = page.getByRole('region', { name: '发动与结算观察' })
  const effectButton = effects.getByRole('button', { name: '发动与结算明细' })
  const evidence = page.getByRole('dialog', { name: '发动与结算明细' })
  const settlementReading = effects.locator('[data-metric="settlement"]')
  assert.match(await effects.innerText(), /携带样本 49 份/)
  assert.match(await effects.innerText(), /12 份/)
  assert.match(await settlementReading.innerText(), /仅有部分记录/)
  assert.doesNotMatch(await effects.innerText(), /0 份|失效|%|成功率/)
  assert.equal(await page.locator('.settlement-panel, .usage-panel, .funnel').count(), 0)
  const beforeEvidence = await page.evaluate(() => window.detailCalls.length)
  await effects.screenshot({ path: path.join(out, 'effect-overview.png') })
  await effectButton.click()
  await evidence.waitFor()
  const cells = async (index, row) => (await evidence.locator('table').nth(index).locator('tbody tr').nth(row).locator('td').allTextContents()).map(value => value.trim())
  assert.deepEqual(await cells(0, 0), ['12', '6', '31'])
  assert.deepEqual(await cells(0, 1), ['0', '1', '48'])
  assert.deepEqual(await cells(1, 0), ['17', '5', '2', '24'])
  assert.deepEqual(await cells(2, 2), ['份数未确认', '1 次'])
  assert.doesNotMatch(await evidence.innerText(), /0 份|%/)
  assert.equal(await page.evaluate(() => window.detailCalls.length), beforeEvidence)
  await evidence.screenshot({ path: path.join(out, 'effect-detail.png') })
  await page.keyboard.press('Escape')
  await evidence.waitFor({ state: 'hidden' })
  assert.ok(await effectButton.evaluate(el => document.activeElement === el))

  await page.getByRole('button', { name: '选择使用方主宰', exact: true }).click()
  const minePicker = page.getByRole('dialog', { name: '选择使用方主宰', exact: true })
  await minePicker.waitFor()
  const typeValues = await minePicker.locator('.single-card-filters select').first().locator('option').evaluateAll(options => options.map(option => option.value))
  assert.deepEqual(typeValues, ['all', 'master'], 'shared master picker must narrow only these filter entries')
  const masterName = (await minePicker.locator('.single-card-result-card>b').first().innerText()).trim()
  await minePicker.getByPlaceholder('搜索卡名、编号或效果文字').fill(masterName)
  assert.equal(await minePicker.locator('.single-card-result-card').count(), 1, 'master filter must support real shared search')
  const detailTrigger = minePicker.locator('.single-card-actions').first().getByRole('button', { name: '详情', exact: true })
  await detailTrigger.click()
  await page.getByRole('dialog', { name: masterName, exact: true }).waitFor()
  // Normal pointer interaction must hit the actual close control, without force.
  await page.getByRole('button', { name: '关闭卡牌详情', exact: true }).click()
  await page.getByRole('dialog', { name: masterName, exact: true }).waitFor({ state: 'hidden' })
  assert.equal(await detailTrigger.evaluate(el => el === document.activeElement), true, 'detail close returns focus to its exact picker trigger')
  await minePicker.locator('.single-card-actions').first().getByRole('button', { name: '选择', exact: true }).click()
  await page.waitForFunction(() => Boolean(window.detailCalls.at(-1)?.masterId))
  await page.getByRole('button', { name: '刷新数据' }).click()
  await showPerformance()
  const mineCall = await page.evaluate(() => window.detailCalls.at(-1))
  assert.ok(mineCall.masterId)
  assert.equal(mineCall.opponentMasterId, '')
  await useMetrics()
  assert.match(await settlementReading.innerText(), /未知/)
  assert.doesNotMatch(await settlementReading.innerText(), /0 份|部分/)
  assert.equal(await page.locator('.master-picker-filter').first().locator('.l12-card-image').count(), 1)
  await page.getByRole('button', { name: '选择对方主宰', exact: true }).click()
  const enemyPicker = page.getByRole('dialog', { name: '选择对方主宰', exact: true })
  await enemyPicker.getByPlaceholder('搜索卡名、编号或效果文字').fill(masterName)
  await enemyPicker.locator('.single-card-actions').first().getByRole('button', { name: '选择', exact: true }).click()
  await page.getByRole('button', { name: '刷新数据' }).click()
  await showPerformance()
  const bothCall = await page.evaluate(() => window.detailCalls.at(-1))
  assert.equal(bothCall.masterId, mineCall.masterId)
  assert.equal(bothCall.opponentMasterId, mineCall.masterId)
  await useMetrics()
  assert.match(await settlementReading.innerText(), /3 份/)
  await effectButton.click()
  assert.deepEqual(await cells(0, 1), ['3', '1', '45'])
  assert.deepEqual(await cells(2, 0), ['3 份', '5 次'])
  await evidence.getByRole('button', { name: '关闭' }).click()
  await page.getByRole('button', { name: '清除使用方主宰筛选', exact: true }).click()
  await page.getByRole('button', { name: '刷新数据' }).click()
  await showPerformance()
  const clearedMineCall = await page.evaluate(() => window.detailCalls.at(-1))
  assert.equal(clearedMineCall.masterId, '')
  assert.equal(clearedMineCall.opponentMasterId, mineCall.masterId)
  await page.getByRole('button', { name: '清除对方主宰筛选', exact: true }).click()
  await page.getByLabel('卡效版本', { exact: true }).selectOption('all')
  await page.getByRole('button', { name: '刷新数据' }).click()
  await showPerformance()
  const allVersionCall = await page.evaluate(() => window.detailCalls.at(-1))
  assert.equal(allVersionCall.effectVersion, 'all')
  assert.equal(allVersionCall.masterId, '')
  assert.equal(allVersionCall.opponentMasterId, '')
  await useMetrics()
  assert.equal(await effects.getByText('分组不可用', { exact: true }).count(), 2)
  await effectButton.click()
  assert.deepEqual(await cells(0, 0), ['—', '—', '—'])
  assert.deepEqual(await cells(0, 1), ['—', '—', '—'])
  await page.keyboard.press('Escape')
  assert.equal(await page.locator('.version-note').filter({ hasText: '跨版本描述性观察' }).count(), 1)
  const versionButton = page.getByRole('button', { name: '版本分布' })
  const versionPanel = page.getByRole('dialog', { name: '观察周期与版本分布' })
  await versionButton.click()
  assert.equal(await versionPanel.locator('article').count(), 2)
  assert.match(await versionPanel.innerText(), /排位环境 · 100 局 · 2 个卡效版本/)
  assert.match(await versionPanel.innerText(), /携带该卡 · 40 局 · 49 份/)
  assert.match(await versionPanel.innerText(), /平衡版本未确认/)
  assert.match(await versionPanel.innerText(), /北京时间当日 08:00/)
  assert.match(await versionPanel.innerText(), /2026-09-04 00:00:00/)
  await versionPanel.screenshot({ path: path.join(out, 'version-detail.png') })
  await versionPanel.getByRole('button', { name: '仅看版本 1' }).click()
  await page.waitForFunction(() => window.detailCalls.at(-1)?.effectVersion === window.buildId)
  await page.locator('.version-note').getByText(/单一卡效版本/).waitFor()
  await page.getByLabel('卡效版本', { exact: true }).selectOption('current')

  await page.getByRole('button', { name: '全部', exact: true }).click()
  await page.waitForFunction(() => {
    const query = window.detailCalls.at(-1)
    return query?.effectVersion === 'current' && !query.from && !query.to && !query.seasonId
  })
  await page.getByRole('button', { name: /本赛季 · 合成赛季/ }).click()
  await page.getByRole('button', { name: '刷新数据' }).click()
  await showPerformance()
  const seasonCall = await page.evaluate(() => window.detailCalls.at(-1))
  assert.equal(seasonCall.seasonId, 'S302')
  assert.equal(seasonCall.from, '')
  assert.equal(seasonCall.to, '')

  await page.getByRole('button', { name: '近 7 天', exact: true }).click()
  await page.getByRole('button', { name: '刷新数据' }).click()
  await showPerformance()
  const sevenDayCall = await page.evaluate(() => window.detailCalls.at(-1))
  assert.equal((new Date(sevenDayCall.to + 'T00:00:00') - new Date(sevenDayCall.from + 'T00:00:00')) / 86400000, 6)
  assert.equal(sevenDayCall.seasonId, '')
  assert.equal(sevenDayCall.from, '2026-09-25')
  assert.equal(sevenDayCall.to, '2026-10-01')

  await page.getByRole('button', { name: '卡牌数据清单', exact: true }).click()
  await page.getByText('当前筛选结果').waitFor()
  await page.waitForFunction(() => window.listCalls.length >= 1)
  const firstListCall = await page.evaluate(() => window.listCalls.at(-1))
  assert.equal(firstListCall.page, 1)
  assert.equal(firstListCall.limit, 20)
  assert.equal(firstListCall.sort, 'sample-size')
  assert.equal(await page.locator('.card-row').count(), 20)
  const row = page.locator('.card-row').first()
  assert.match(await row.innerText(), /77\.5%/)
  assert.match(await row.innerText(), /未知 7/)
  const tableRows = page.locator('.card-row')
  assert.equal(await tableRows.nth(4).locator('td').nth(1).innerText(), '—')
  assert.equal(await tableRows.nth(5).locator('td').nth(1).innerText(), '0.0%')
  const minimum = page.getByRole('spinbutton', { name:'最小参赛方样本' })
  await minimum.fill('32')
  await page.waitForFunction(() => window.listCalls.at(-1)?.minimumSample === 32)
  assert.match(await tableRows.first().locator('td').nth(2).innerText(), /^—/)
  assert.match(await tableRows.nth(3).locator('td').nth(3).innerText(), /^—/)
  await minimum.fill('10')
  await page.waitForFunction(() => window.listCalls.at(-1)?.minimumSample === 10)
  await page.getByLabel('卡效版本', { exact: true }).selectOption('all')
  await page.waitForFunction(() => window.listCalls.at(-1)?.effectVersion === 'all')
  await versionButton.click()
  await versionPanel.getByRole('button', { name: '仅看版本 1' }).click()
  await page.waitForFunction(() => window.listCalls.at(-1)?.effectVersion === window.buildId)
  const outcomeButton = page.getByRole('button', { name: '结束原因与筛选' })
  const outcomePanel = page.getByRole('dialog', { name: '结束原因与对局资格' })
  const outcomeStrip = page.getByRole('region', { name: '对局资格' })
  await outcomeButton.click()
  assert.match(await outcomePanel.innerText(), /可分析胜负\s*100/)
  for (const name of ['操作超时','断线超时','准备中断']) await outcomePanel.getByRole('checkbox', { name: new RegExp(name) }).check()
  await outcomePanel.getByRole('button', { name: '应用筛选' }).click()
  await page.getByText('纳入 92 / 100 局').waitFor()
  const exclusions = 'disconnect-timeout,interrupted,operation-timeout'
  assert.equal(await page.evaluate(() => window.listCalls.at(-1).excludeOutcomes), exclusions)
  await outcomeStrip.screenshot({ path: path.join(out, 'outcomes.png') })
  await outcomeButton.click()
  assert.match(await outcomePanel.innerText(), /55\.4%/)
  assert.equal(await outcomePanel.locator('.body').evaluate(el => el.scrollTop), 0, 'reopening must start at the sample denominator')
  await page.setViewportSize({ width: 1440, height: 1280 })
  await outcomePanel.screenshot({ path: path.join(out, 'outcomes-detail.png') })
  await page.setViewportSize({ width: 1440, height: 1000 })
  await page.keyboard.press('Escape')
  assert.ok(await outcomeButton.evaluate(el => document.activeElement === el))
  const downloading = page.waitForEvent('download')
  await page.getByRole('button', { name: '导出 CSV' }).click()
  assert.match((await downloading).suggestedFilename(), /UTC开局日-\d{4}-\d{2}-\d{2}-\d{4}-\d{2}-\d{2}/)
  const csv = fs.readFileSync(await (await downloading).path(), 'utf8')
  const lines = csv.replace(/^\uFEFF/, '').split('\r\n')
  assert.equal(lines.length, 24)
  assert.match(lines[0], /归日口径,查询起日,查询止日/)
  assert.ok(lines.slice(1).every(row => row.includes('UTC 开局日,' + firstListCall.from + ',' + firstListCall.to + ',')))
  assert.match(lines[0], /版本范围,实际卡效版本数,环境最早开局 UTC,环境最晚开局 UTC/)
  const id = await page.evaluate(() => window.buildId)
  assert.ok(lines.slice(1).every(line => line.includes('指定版本 ' + id + ',1,2026-09-02T10:15:00Z,2026-09-06T12:30:00Z,')))
  assert.ok(lines.slice(1).every(l => l.endsWith('排除断线超时、准备中断、操作超时,92')))
  assert.ok(await page.evaluate(keys => window.listCalls.slice(-2).every(c => c.excludeOutcomes === keys), exclusions))
  assert.match(lines[0], /上手胜率差（百分点）.*状态未知,未正式开打,有效覆盖率/)
  assert.deepEqual(lines[1].split(',').slice(4, 13), ['60.0%', '—', '—', '40', '31', '0', '7', '2', '77.5%'])
  assert.equal(lines[5].split(',')[3], '—')
  assert.equal(lines[6].split(',')[3], '0.0%')
  assert.equal(lines[2].split(',')[4], '—')
  assert.equal(lines[3].split(',')[4], '—')
  assert.deepEqual(lines[4].split(',').slice(4, 10), ['60.0%', '40.0%', '+20.0', '79', '40', '30'])
  assert.doesNotMatch(lines[1], /未加载/)
  console.log('CSV bytes', Buffer.byteLength(csv))
  await page.getByRole('button', { name: '下一页', exact: true }).click()
  assert.equal(await page.evaluate(() => window.listCalls.at(-1).page), 2)
  assert.equal(await page.locator('.card-row').count(), 3)
  await page.screenshot({ path: path.join(out, 'list-desktop.png'), fullPage: true })

  await page.setViewportSize({ width: 390, height: 844 })
  assert.ok(await page.locator('.card-table-scroll').evaluate(el => el.scrollWidth > el.clientWidth))
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 2), false)
  await help.click()
  assert.ok(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth && el.getBoundingClientRect().right <= innerWidth))
  assert.equal(await sources.count(), 0, 'list must not show the last selected card’s sources')
  await drawer.getByRole('button', { name: '关闭' }).click()
  await page.getByRole('button', { name: '单卡仪表盘', exact: true }).click()
  await page.getByRole('button', { name: '刷新数据' }).click()
  await showPerformance()
  await help.click()
  await sources.waitFor()
  assert.ok(await drawer.evaluate(el => el.scrollWidth <= el.clientWidth))
  await page.keyboard.press('Escape')
  for (const width of [320, 390]) {
    await page.setViewportSize({ width, height: 844 })
    assert.equal(await page.evaluate(() => window.detailCalls.at(-1).excludeOutcomes), exclusions)
    await versionButton.click()
    await versionPanel.locator('summary').first().click()
    assert.ok(await versionPanel.locator('.body').evaluate(el => el.scrollWidth <= el.clientWidth && el.getBoundingClientRect().right <= innerWidth))
    if (width === 320) await versionPanel.screenshot({ path: path.join(out, 'version-narrow.png') })
    await page.keyboard.press('Escape')
    assert.ok(await versionButton.evaluate(el => document.activeElement === el))
    await outcomeButton.click()
    assert.ok(await outcomePanel.evaluate(el => el.scrollWidth <= el.clientWidth && el.getBoundingClientRect().right <= innerWidth))
    assert.ok(await outcomePanel.locator('.body').evaluate(el => el.scrollWidth <= el.clientWidth))
    if (width === 320) await outcomePanel.screenshot({ path: path.join(out, 'outcomes-narrow.png') })
    await outcomePanel.getByRole('button', { name: '关闭' }).click()
    await useMetrics()
    await effectButton.click()
    assert.ok(await evidence.evaluate(el => el.scrollWidth <= el.clientWidth && el.getBoundingClientRect().right <= innerWidth))
    assert.ok(await evidence.locator('table').evaluateAll(tables => tables.every(t => t.scrollWidth <= t.clientWidth + 1)))
    if (width === 390) await evidence.screenshot({ path: path.join(out, 'effect-narrow.png') })
    await evidence.getByRole('button', { name: '关闭' }).click()
    assert.ok(await effects.evaluate(el => el.scrollWidth <= el.clientWidth))
  }
  const rangeHeights = await page.locator('.range-filter button').evaluateAll(buttons => buttons.map(button => Math.round(button.getBoundingClientRect().height)))
  assert.equal(new Set(rangeHeights).size, 1, 'time-range peer buttons must remain equal height when labels wrap')
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 2)
  assert.equal(overflow, false, 'narrow single-card dashboard must not overflow the page')
  await page.screenshot({ path: path.join(out, 'single-narrow.png'), fullPage: true })
  await outcomeButton.click()
  await outcomePanel.getByRole('button', { name: '清空勾选' }).click()
  await outcomePanel.getByRole('button', { name: '应用筛选' }).click()
  await page.getByText('纳入 100 / 100 局').waitFor()
  assert.equal(await page.evaluate(() => window.detailCalls.at(-1).excludeOutcomes), '')
  assert.deepEqual(errors, [])
  fs.writeFileSync(path.join(out, 'report.json'), JSON.stringify({ detailCalls: await page.evaluate(() => window.detailCalls), listCalls: await page.evaluate(() => window.listCalls), detailCloseInput: 'pointer', pointerDetailCloseVerified: true, focusReturnedToTrigger: true, overflow, errors }, null, 2))
  console.log('BATCH302 analytics full-card/master-only pickers, search/detail-pointer/focus/clear, actual filters, current/all, ranges, sorting, pagination and viewports passed.')
} finally {
  await browser?.close()
  await server.close()
}
