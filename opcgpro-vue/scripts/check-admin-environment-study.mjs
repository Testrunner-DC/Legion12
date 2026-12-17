import assert from 'node:assert/strict'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
import { siteFixture, checkSite } from './admin-content-fixtures.mjs'
import { comparisonBlock, previousWindow, studyQuery } from '../src/l12/site/environmentScope.ts'

const scope = { from:'2026-09-01',to:'2026-09-07',masterId:'',seasonId:'',minimumSample:30,accountKey:'local-only',
  opponentMasterId:'',initiative:'',effectVersion:'current',excludeOutcomes:'' }
const window = previousWindow(scope,Date.parse('2026-09-08T00:00:00Z'))
assert.deepEqual(window, { from:'2026-08-25',to:'2026-08-31',days:7 })
assert.equal(previousWindow(scope, Date.parse('2026-09-07T23:59:59Z')), null)
assert.equal(previousWindow({...scope,seasonId:'s'}),null)
assert.ok(!('accountKey' in studyQuery(scope)))
const environment = {samples:200,matches:100,knownPlayerSamples:200,distinctPlayers:72,activeDays:7,identifiedMasters:200,
  firstSamples:100,firstWins:54,secondSamples:100,secondWins:46,averageSeconds:830,timedMatches:100}
const report = {environment,outcomes:{selected:100,visible:117,insufficient:0,unfinished:0,excluded:''},
  versionScope:{environment:{matches:100,samples:200,versions:1},groups:[{seasonId:'S1',effectVersion:'v1',rulesVersion:'r1'}]},
  items:[{masterId:'M',participantSamples:110},{masterId:'N',participantSamples:90}]}
const old = {...report, environment:{...environment,firstWins:51,secondWins:49},
  shares:[{masterId:'M',participantSamples:90},{masterId:'N',participantSamples:110}]}
assert.equal(comparisonBlock(report,old,7,30),'')
const beijing = { ...scope, beijing:true, effectVersion:'env:reviewed' }
assert.equal(previousWindow(beijing,Date.parse('2026-09-07T15:59:59Z')),null)
assert.deepEqual(previousWindow(beijing,Date.parse('2026-09-07T16:00:00Z')),window)
assert.equal(studyQuery(beijing).beijing,true)
assert.equal(studyQuery(beijing).effectVersion,'env:reviewed')
const group = (data, versions) => ({...data,versionScope:{
  appliedEffectVersion:'env:reviewed', environment:{...data.versionScope.environment,versions:versions.length},
  groups:versions.map(effectVersion=>({...data.versionScope.groups[0],effectVersion}))
}})
const nowEnv=group(report,['v2','v3']), beforeEnv=group(old,['v1'])
assert.equal(comparisonBlock(nowEnv,beforeEnv,7,30),'')
for(const patch of [
  s=>s.groups[1].rulesVersion=null, s=>s.groups[1].seasonId='S2', s=>s.groups[1].effectVersion='unknown',
  s=>s.groups.pop(), s=>s.appliedEffectVersion='env:other', s=>s.appliedEffectVersion=null,
  s=>s.groups[1].effectVersion=s.groups[0].effectVersion,
]){
  const changed=structuredClone(nowEnv)
  patch(changed.versionScope)
  assert.ok(comparisonBlock(changed,beforeEnv,7,30))
}
for (const dim of ['effectVersion','rulesVersion','seasonId']) {
  const other = structuredClone(old)
  other.versionScope.groups[0][dim] = 'changed'
  assert.ok(comparisonBlock(report,other,7,30))
}
for (const dim of ['knownPlayerSamples','timedMatches','activeDays','identifiedMasters','firstSamples']) {
  const other = structuredClone(old)
  other.environment[dim]--
  assert.ok(comparisonBlock(report,other,7,30))
}
assert.ok(comparisonBlock(report,old,7,201))
const root = path.resolve(import.meta.dirname, '..')
const output = process.env.L12_QA_OUT
assert.ok(output && process.env.L12_VITE_CACHE_DIR)
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const entry = `
import { createApp, h, ref } from 'vue'
import { createRouter, createWebHistory, RouterView } from 'vue-router'
import Panel from '/src/l12/site/AdminEnvironmentOverview.vue'
import { adminApi } from '/src/l12/platform.ts'
import '/src/style.css'
const scope = ref(${JSON.stringify(scope)})
const report = ${JSON.stringify(report)}
const cards = ['甲','乙','丙','丁'].map((nameZh,i)=>({nameZh:'测试'+nameZh,number:i+1+'',id:['M','N','A','B'][i]}))
const group = {key:'全部',samples:110,wins:52,known:107,players:62,peak:14,playerRate:.52,timed:109,
  averageSeconds:826,plays:62,firstPlayTurn:4.5,firstSamples:60,firstWins:31,secondSamples:50,secondWins:21}
window.calls = []
adminApi.masterProjection = async (type, q) => {
  window.calls.push(type)
  if (type==='previous') return ${JSON.stringify(old)}
  return {masterId:q.masterId,focus:q.focusCard,companion:q.companion,all:group,
    opponents:[{...group,key:'非镜像'}],tiers:[{...group,key:'未知'}],days:[{...group,key:'2026-09-01'}],
    versions:[{...group,key:'v1 · S1 · r1'}],combinations:[{...group,key:'AB'}],
    deckCount:1,variants:[{samples:110,wins:52,signature:'main:Ax2',cards:[{cardId:'A',section:'main',quantity:2}]}]}
}
const panel = {render:()=>h(Panel,{report,scope:scope.value,cards,minimum:30,onSelect:masterId=>scope.value={...scope.value,masterId}})}
${siteFixture}
const router=createRouter({history:createWebHistory(),routes:[{path:'/admin',component:panel},{path:'/content',component:Content},{path:'/admin/content/effects/:cardId?',component:Effects}]})
const app=createApp({render:()=>h(RouterView)})
app.use(router)
await router.isReady()
app.mount('#app')
`
const server = await createServer({root,configLoader:'runner',cacheDir:process.env.L12_VITE_CACHE_DIR,
  server:{host:'127.0.0.1',port:0},plugins:[{
    name:'admin-environment-fixture',enforce:'pre',
    resolveId(id){ if(id==='/__environment.js')return id },
    load(id){ if(id==='/__environment.js')return entry },
    configureServer(vite){
      vite.middlewares.use((req,res,next)=>{
        if(req.url!=='/admin' && req.url!=='/content' && req.url!=='/admin/content/effects')return next()
        res.setHeader('Content-Type','text/html')
        res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><link rel="icon" href="data:,"><div id="app" style="display:block;min-width:0;width:100%;padding:10px;box-sizing:border-box"></div><script type="module" src="/__environment.js"></script>')
      })
    }
  }]})
let browser
const errors = []
try {
  await server.listen()
  const origin='http://127.0.0.1:'+server.httpServer.address().port
  browser=await chromium.launch({channel:'msedge',headless:true})
  const page=await browser.newPage()
  page.setDefaultTimeout(7000)
  page.on('pageerror',e=>{ errors.push(e.message); console.error(e.message) })
  await page.route('**/*',r=>r.request().url().startsWith(origin+'/') && !r.request().url().startsWith(origin+'/api/') ? r.continue() : r.abort())
  const click = text=>page.getByRole('button',{name:text}).first().click()
  const fit = async key=>{
    await page.evaluate(()=>window.scrollTo(0,0))
    const overflow=await page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)
    assert.ok(overflow<=1,key+' page overflow '+overflow)
    if(key) await page.screenshot({path:path.join(output,key+'.jpg'),quality:80,fullPage:true})
  }
  for(const width of [1440,390,320]){
    await page.setViewportSize({width,height:900})
    await checkSite(page,origin,fit,width)
    await page.goto(origin+'/admin')
    await page.getByText('排位环境').first().waitFor()
    assert.deepEqual(await page.evaluate(()=>window.calls),[])
    await click('对比前 7 日')
    await page.getByText(/\+3 个百分点/).first().waitFor()
    await fit('overview-'+width)
    await click('环境份额与口径')
    await page.getByText(/\+10 个百分点/).waitFor()
    await click(/测试甲/)
    await click('构筑体系')
    await click(/核对牌表/)
    await page.locator('dialog input').fill('测试分类')
    await click('确认本次归类')
    await page.getByText('体系 · 测试分类',{exact:false}).first().waitFor()
    await click('分层与趋势')
    await click('赛前段位')
    await page.getByText('未知',{exact:true}).waitFor()
    await fit('tiers-'+width)
    await click('组合与节奏')
    const choose = async (slot, name) => {
      const title = '选择卡牌 ' + slot
      await page.getByRole('button', {name:title, exact:true}).click()
      await page.getByRole('dialog', {name:title}).getByTitle('选择测试' + name, {exact:true}).click()
    }
    await choose('A', '丙')
    await choose('B', '丁')
    await click('比较携带组合')
    await page.getByText('同时携带').waitFor()
    await fit('combo-'+width)
    await choose('B', '甲')
    assert.equal(await page.getByText('同时携带').count(),0)
    assert.deepEqual(await page.evaluate(()=>window.calls),['previous','study','study'])
  }
  assert.deepEqual(errors,[])
  console.log('Content, environment, previous windows, identity, coverage, study and combinations passed at 1440, 390 and 320 px')
} finally {await browser?.close(); await server.close()}
