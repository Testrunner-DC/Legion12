import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
import { createServer } from 'vite'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const out = process.env.L12_QA_OUT || path.join(root, 'artifacts', 'batch-b-data-analytics')
const require = createRequire(import.meta.url)
const { chromium } = require(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
fs.mkdirSync(out, { recursive: true })

const entry = `
import { createApp, h, ref } from 'vue'
import GlobalPanel from '/src/l12/site/AdminGlobalDataPanel.vue'
import MasterPanel from '/src/l12/site/AdminMasterAnalyticsPanel.vue'
import { adminApi } from '/src/l12/platform.ts'
import '/src/style.css'
const coverage={schemaVersion:1,supportedKinds:[],exactFacts:100,inferredFacts:0,partialFacts:0,exactDeckSnapshots:80,inferredDeckSnapshots:0,privateDuringActiveMatch:false,metrics:[],limitations:[]}
const card={cardId:'S01-0101',sampleSize:80,eligibleSampleSize:120,includedMatches:40,averageQuantity:2,inclusionRate:.66,wins:48,winRate:.6,winRateConfidence:{low:.49,high:.70},handCoverageSamples:80,unknownHandSamples:0,notStartedSamples:0,exactDrawCoverageSamples:80,gihSamples:40,gihWins:26,gihWinRate:.65,gihWinRateConfidence:{low:.49,high:.78},gnsSamples:40,gnsWins:18,gnsWinRate:.45,gnsWinRateConfidence:{low:.31,high:.60},inHandWinRateDelta:.2,inHandWinRateDeltaConfidence:{low:.01,high:.38},drawnMatches:40,playedMatches:30,drawnSamples:40,playedSamples:30,activatedSamples:20,settledSamples:20,resolvedSamples:18,negatedSamples:1,fizzledSamples:1,activatedCount:20,resolvedCount:18,negatedCount:1,fizzledCount:1,coverage}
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
window.masterCalls=[]
const globalReport=()=>({fromDate:'2026-09-01',toDate:'2026-09-30',days:Array.from({length:30},(_,i)=>({date:'2026-09-'+String(i+1).padStart(2,'0'),dailyActiveUsers:i===0?0:20+i,weeklyActiveUsers:80+i,monthlyActiveUsers:150+i,dailyMatches:12+i,weeklyMatches:90+i,monthlyMatches:300+i,averageOnline:5.2,peakOnline:12,peakOnlineAt:'2026-09-23T12:30:00Z',newUsers:2,returningUsers:18+i,pageViews:200+i*3})),pageVisitMethod:'primary-account-v1',pageViews:[['cards','图鉴',2400,311],['battle','对战',1800,221],['decks','牌库',1200,110],['news','资讯',800,null],['home','主页',600,90],['replays','对局记录',300,85],['other','其他',205,17]].map(([key,name,views,uniqueVisitors])=>({key,name,views,uniqueVisitors}))})
adminApi.globalAnalytics=async()=>{
  const report=globalReport()
  if (window.caseName !== 'legacy') {
    const counts = (matches,entries,accounts,activeAccounts,activeEntries) => ({matches,entries,accounts,activeAccounts,activeEntries})
    for(const d of report.days) {
      const n=d.dailyMatches
      const active = d.dailyActiveUsers > 0
      d.participation={
        total:counts(n,2*n,4,active?2:0,active?n:0),
        ranked:counts(n-2,2*(n-2),3,active?2:0,active?n-2:0),
        tournament:counts(2,4,2,active?1:0,active?2:0)
      }
    }
    const last=report.days.at(-1)
    last.dailyActiveUsers=50
    last.returningUsers=48
    const previous=report.days.at(-2)
    previous.participation.total=counts(previous.dailyMatches,null,null,null,null)
    previous.participation.tournament=counts(2,null,null,null,null)
    const idle=report.days.at(-3)
    idle.dailyMatches=0
    idle.participation={total:counts(0,0,0,0,0),ranked:counts(0,0,0,0,0),tournament:counts(0,0,0,0,0)}
  }
  report.retentionThrough='2026-09-29'
  const row=(date,cohort,nextDayRetained,day7Retained)=>({
    date:'2026-09-'+date,cohort,nextDayRetained,day7Retained,
    nextDayRate:nextDayRetained==null?null:nextDayRetained*100/cohort,
    day7Rate:day7Retained==null?null:day7Retained*100/cohort,
  })
  report.registrationRetention=[row(22,100,20,0),row(28,100,20,null),row(29,50,null,null)]
  report.retention=[row(21,80,20,8),row(22,80,20,null),row(27,80,24,null),row(30,45,null,null)]
  if (window.caseName==='legacy') delete report.retentionThrough
  if (window.caseName==='none') {
    report.retention=[]
    report.registrationRetention=[row(30,35,null,null)]
  }
  if(window.caseName==='legacy') delete report.pageVisitMethod
  if(window.caseName==='partial') report.pageViews.pop()
  if(window.caseName==='none'){report.pageViews=[];for(const d of report.days)d.pageViews=0}
  if(window.caseName==='failed') throw Error('测试读取失败')
  if(window.caseName==='delayed') await new Promise(resolve=>{window.resolveOld=resolve})
  return report
}
adminApi.masterAnalytics=async query=>(window.masterCalls.push({...query}),{versionScope:query.masterId?null:versions(query,false,109,218),items:[{masterId:'S01-0001',participantSamples:120,distinctMatches:60,distinctDecks:8,usageRate:.55,deckShare:.5,wins:68,winRate:.567,winRateConfidence:{low:.48,high:.65},averageDurationSeconds:510,firstSamples:60,firstWinRate:.58,secondSamples:60,secondWinRate:.55},{masterId:'S01-0002',participantSamples:98,distinctMatches:49,distinctDecks:6,usageRate:.45,deckShare:.5,wins:47,winRate:.48,winRateConfidence:{low:.38,high:.58},averageDurationSeconds:470,firstSamples:49,firstWinRate:.51,secondSamples:49,secondWinRate:.45}],matchups:[{masterId:'S01-0001',opponentMasterId:'S01-0002',samples:60,wins:34,winRate:.567},{masterId:'S01-0002',opponentMasterId:'S01-0001',samples:60,wins:26,winRate:.433}],trend:query.masterId?Array.from({length:14},(_,i)=>({date:'2026-09-'+String(i+1).padStart(2,'0'),samples:30+i,wins:17+i,winRate:(17+i)/(30+i)})):[],selectedMasterId:query.masterId||null,popularDecks:query.masterId?[{signature:'qa',samples:42,wins:25,winRate:.595,cards:[{cardId:'S01-0101',quantity:3,section:'main'},{cardId:'S01-0102',quantity:2,section:'main'}]}]:[],cards:query.masterId?{items:[card],total:1,page:1,pageSize:20,summary:{versionScope:versions(query,false,60,120),eligibleMatches:60,sampleSize:120,coverage}}:null})
const App={setup(){const view=ref('global');return()=>h('main',{style:{minHeight:'100vh',background:'#071016',padding:'12px'}},[h('nav',[h('button',{onClick:()=>view.value='global'},'全局数据'),h('button',{onClick:()=>view.value='master'},'主宰数据')]),view.value==='global'?h(GlobalPanel):h(MasterPanel)])}}
createApp(App).mount('#app')
`
const server = await createServer({ root, configLoader: 'runner', cacheDir: path.join(out, 'vite-cache'), server: { host: '127.0.0.1', port: 0 }, plugins: [{
  name: 'batch-b-analytics-fixture', resolveId(id) { if (id === '/__batch_b__.js') return id },
  load(id) { if (id === '/__batch_b__.js') return entry },
  configureServer(vite) { vite.middlewares.use((req, res, next) => {
    if (req.url?.match(/^\/__batch_b__(?:\?|$)/)) { res.setHeader('Content-Type', 'text/html'); res.end('<div id="app"></div><script type="module" src="/@vite/client"></script><script type="module" src="/__batch_b__.js"></script>'); return }
    next()
  }) },
}] })

let browser
try {
  await server.listen()
  browser = await chromium.launch({ headless: true, channel: 'msedge' })
  for (const width of [1280, 390, 320]) {
    const page = await browser.newPage({ viewport: { width, height: 900 }, timezoneId: 'Asia/Shanghai' })
    await page.clock.setFixedTime(new Date('2026-09-30T20:30:00Z'))
    const errors = []; page.on('pageerror', error => errors.push(error.message))
    await page.route('**/*', route => {
      const url = new URL(route.request().url())
      if (url.pathname === '/api/operations/effective-policy') return route.fulfill({ contentType: 'application/json', body: JSON.stringify({ season: { id: 'S1', name: '测试赛季' } }) })
      return url.hostname === '127.0.0.1' ? route.continue() : route.abort()
    })
    await page.goto('http://127.0.0.1:' + server.httpServer.address().port + '/__batch_b__')
    await page.getByRole('heading', { name: '全局数据' }).waitFor()
    const tab = name => page.getByRole('navigation', { name: '全局数据视图' }).getByRole('button', { name, exact: true }).click()
    await page.getByRole('heading', { name: 'DAU趋势' }).waitFor()
    assert.equal(await page.locator('.metric-switch button').count(), 11, 'all actual daily metric sequences must be switchable')
    assert.equal(await page.locator('.bars article').first().getAttribute('data-zero'), 'true', 'a real zero must remain distinct from missing data')
    await page.getByRole('button', { name: 'PV', exact: true }).click()
    assert.match(await page.locator('.bars').getAttribute('aria-label'), /PV逐日趋势，单位次/)
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 2), false)
    await page.screenshot({ path: path.join(out, 'global-' + width + '.png'), fullPage: true })
    await tab('对局参与')
    const participation = page.getByRole('region', { name: '排位与赛事参与度' })
    assert.deepEqual(await participation.locator('dd').allTextContents(), ['41 / 82','4','4.0%','96.0%','0.82'])
    assert.equal(await participation.evaluate(el => el.scrollWidth <= el.clientWidth), true)
    const openGames = participation.getByRole('button',{name:'模式与逐日明细'})
    await participation.screenshot({path:path.join(out, 'participation-summary-'+width+'.png')})
    await openGames.click()
    const games = page.getByRole('dialog',{name:'排位与赛事逐日明细'})
    const daily = games.locator('tbody tr')
    assert.match(await daily.nth(1).innerText(), /身份缺失/)
    assert.match(await daily.nth(2).innerText(), /0\.0%[\s\S]*100\.0%/)
    assert.match(await daily.last().innerText(), /无日活基数/)
    await games.getByRole('button',{name:'排位',exact:true}).click()
    assert.match(await daily.first().innerText(), /39 \/ 78[\s\S]*4\.0%[\s\S]*0\.78/)
    assert.doesNotMatch(await daily.nth(1).innerText(), /身份缺失/)
    await games.getByRole('button',{name:'赛事',exact:true}).click()
    assert.match(await daily.first().innerText(), /2 \/ 4[\s\S]*2\.0%[\s\S]*0\.04/)
    assert.equal(await games.locator('nav button').count(),3)
    await games.locator('summary').click()
    assert.ok(await games.locator('.body').evaluate(el => el.scrollWidth <= el.clientWidth && el.getBoundingClientRect().right <= innerWidth))
    await games.screenshot({path:path.join(out, 'participation-'+width+'.png')})
    await page.keyboard.press('Escape')
    assert.ok(await openGames.evaluate(el => document.activeElement === el))
    await tab('用户与留存')
    const retention = page.getByRole('region', { name: '注册留存与活跃回访' })
    const matrix = retention.getByRole('table', { name: '近期留存与回访' }).locator('td')
    assert.deepEqual(await matrix.allTextContents(), [
      '20.0%20 / 1002026-09-28','0.0%0 / 1002026-09-22',
      '30.0%24 / 802026-09-27','10.0%8 / 802026-09-21',
    ])
    assert.ok(await retention.evaluate(el => el.scrollWidth <= el.clientWidth))
    assert.ok(await retention.locator('table.latest tbody th').evaluateAll(cells => cells.length === 2 && cells.every(el => {
      const r = document.createRange()
      r.selectNodeContents(el)
      return r.getClientRects().length === 1
    })))
    await retention.screenshot({ path: path.join(out, 'retention-' + width + '.png') })
    const openRetention = retention.getByRole('button', { name: '逐日明细与口径' })
    await openRetention.click()
    const panel = retention.getByRole('dialog', { name: '逐日留存与回访' })
    const grid = panel.getByRole('table', { name: '注册留存逐日明细' })
    assert.match(await grid.locator('tbody tr').nth(1).innerText(), /观察中/)
    assert.match(await grid.locator('tbody tr').nth(1).innerText(), /2026-10-06/)
    await panel.getByRole('button', {name:'活跃回访'}).click()
    assert.match(await panel.getByRole('table').locator('tbody tr').nth(8).innerText(), /记录不足/)
    assert.ok(await panel.locator('.body').evaluate(el => el.scrollWidth <= el.clientWidth))
    await panel.screenshot({ path: path.join(out, 'retention-detail-' + width + '.png') })
    await page.keyboard.press('Escape')
    assert.ok(await openRetention.evaluate(el => document.activeElement === el))
    await tab('页面访问')
    const visits = page.getByRole('region', { name: '主要页面访问量' })
    const rows = visits.getByRole('table', { name: '页面浏览量前五名' }).locator('tbody tr')
    assert.equal(await rows.count(), 6)
    assert.deepEqual(await rows.first().locator('th,td').allTextContents(), ['图鉴','2,400','311','32.9%'])
    assert.deepEqual(await rows.last().locator('th,td').allTextContents(), ['其余页面','505','—','6.9%'])
    assert.equal(await rows.nth(3).locator('td').nth(1).textContent(), '—')
    await visits.screenshot({ path: path.join(out, 'visits-' + width + '.png') })
    const details = visits.getByRole('button', { name: '全部页面与口径' })
    await details.click()
    const sheet = page.getByRole('dialog', { name: '全部页面与访问口径' })
    assert.equal(await sheet.getByRole('table', { name: '全部主页面' }).locator('tbody tr').count(), 7)
    assert.match(await sheet.innerText(), /共 7,305 次浏览/)
    assert.ok(await sheet.locator('.body').evaluate(el => el.scrollWidth <= el.clientWidth && el.getBoundingClientRect().right <= innerWidth))
    await sheet.screenshot({ path: path.join(out, 'visits-detail-' + width + '.png') })
    await page.keyboard.press('Escape')
    assert.ok(await details.evaluate(el => document.activeElement === el))
    if (width === 1280) {
      const reload = page.getByRole('button', { name: '查询', exact: true })
      for (const state of ['legacy','partial','none']) {
        await page.evaluate(s => { window.caseName = s }, state)
        await reload.click()
        await visits.getByText(state === 'none' ? /暂无页面访问/ : /暂不展示排名/).waitFor()
        assert.equal(await rows.count(), 0)
        assert.equal(await details.count(), state === 'none' ? 1 : 0)
        if (state === 'legacy') {
          await tab('用户与留存')
          assert.match(await retention.innerText(), /暂不展示留存率/)
          await tab('对局参与')
          assert.match(await participation.innerText(), /缺少模式记录/)
          assert.ok((await participation.locator('dd').allTextContents()).every(v=>!/[0-9]/.test(v)))
          await tab('运营')
          await page.getByRole('button',{name:'日对局',exact:true}).click()
          assert.equal(await page.locator('.bars article[data-missing="true"]').count(), 30)
          await page.getByRole('button', { name:'逐日明细', exact:true }).click()
          assert.equal(await page.locator('.history .row').nth(1).locator('span').nth(2).innerText(),'—')
          await page.keyboard.press('Escape')
          await tab('页面访问')
        }
        if (state === 'none') {
          await tab('用户与留存')
          assert.match(await matrix.first().innerText(), /观察中/)
          assert.match(await matrix.last().innerText(), /无基数/)
          assert.doesNotMatch(await retention.innerText(), /0\.0%/)
          await tab('页面访问')
        }
      }
      await page.evaluate(() => { window.caseName = 'delayed' })
      await reload.click()
      await page.waitForFunction(() => !!window.resolveOld)
      assert.equal(await visits.count(), 0)
      await page.evaluate(() => {
        window.caseName = 'partial'
        document.querySelector('.analytics-summary form').requestSubmit()
      })
      await visits.getByText(/暂不展示排名/).waitFor()
      await page.evaluate(() => window.resolveOld())
      await page.evaluate(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))))
      assert.equal(await rows.count(), 0)
      await page.evaluate(() => { window.caseName = 'failed' })
      await reload.click()
      await page.getByText(/测试读取失败/).waitFor()
      assert.equal(await visits.count(), 0)
    }
    await page.getByRole('button', { name: '主宰数据' }).click()
    await page.getByRole('heading', { name: '主宰总览' }).waitFor()
    await page.waitForFunction(() => window.masterCalls.length > 0)
    const range = await page.evaluate(() => window.masterCalls.at(-1))
    assert.equal(range.from, '2026-09-01')
    assert.equal(range.to, '2026-09-30')
    await page.getByLabel('卡效版本', { exact: true }).selectOption('all')
    await page.locator('.version-note').getByText(/跨版本描述性观察/).waitFor()
    await page.getByRole('button', { name: '版本分布' }).click()
    await page.getByRole('button', { name: '仅看版本 1' }).click()
    await page.waitForFunction(() => window.masterCalls.at(-1)?.effectVersion === window.buildId)
    await page.locator('.master-list>button').first().click()
    await page.getByRole('heading', { name: '热门构筑' }).waitFor()
    assert.ok(await page.evaluate(() => window.masterCalls.at(-1)?.effectVersion === window.buildId))
    assert.match(await page.locator('.version-note').innerText(), /60 局/)
    assert.match(await page.locator('.master-cards article').first().innerText(), /有效覆盖率 100\.0%/)
    assert.match(await page.locator('.master-cards strong').first().innerText(), /上手胜率差 \+20\.0\s*百分点/)
    await page.locator('.master-cards').getByRole('button', { name: '上手数据口径' }).click()
    await page.getByRole('dialog', { name: '上手数据口径' }).waitFor()
    await page.keyboard.press('Escape')
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 2), false)
    await page.screenshot({ path: path.join(out, 'master-' + width + '.png'), fullPage: true })
    await page.keyboard.press('Escape')
    const threshold = page.getByRole('spinbutton', {name:'最低样本'})
    await threshold.fill('61')
    await threshold.press('Enter')
    await threshold.blur()
    await page.getByRole('button',{name:'刷新',exact:true}).click()
    await page.waitForFunction(() => window.masterCalls.at(-1)?.minimumSample === 61)
    await page.locator('.master-list>button').first().click()
    await page.locator('.master-cards strong').first().waitFor()
    assert.match(await page.locator('.master-cards strong').first().innerText(), /上手胜率差 —/)
    assert.match(await page.locator('.trend-bars article').first().innerText(), /—/)
    assert.match(await page.locator('.popular article').first().innerText(), /42 份 · 胜率 —/)
    await page.getByRole('button',{name:'全宽查看对阵矩阵'}).click()
    assert.match(await page.locator('.matrix-cell[data-master-id="S01-0001"][data-opponent-master-id="S01-0002"]').innerText(), /—/)
    await page.getByRole('button',{name:'环境与主宰',exact:true}).click()
    assert.match(await page.locator('.master-list>button').first().innerText(), /— \/ —/)
    assert.deepEqual(errors, [])
    await page.close()
  }
  console.log('Batch B global/master analytics viewports and drill-down passed.')
} finally { await browser?.close(); await server.close() }
