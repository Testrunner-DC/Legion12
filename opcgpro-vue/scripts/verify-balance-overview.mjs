import {createServer} from 'vite'
import {chromium} from 'playwright'
import assert from 'node:assert/strict'
import path from 'node:path'
import fs from 'node:fs'
const out=process.env.L12_QA_OUT
if (!out || !process.env.L12_VITE_CACHE_DIR) throw Error('Run through L12 generated storage guards')
const entry = `
import {createApp,h} from 'vue'
import {createMemoryHistory,createRouter} from 'vue-router'
import Page from '/src/l12/site/AdminCardAnalyticsPage.vue'
import {adminApi,authState,platformState,adminSample} from '/src/l12/platform.ts'
import '/src/style.css'
adminSample.until='2026-12-12'
adminSample.info={season:'demo'}
platformState.account={id:'fixture',permissions:['admin.analytics.read'],permissionVersion:1}
authState.verified=true
const env={samples:240,matches:120,firstWins:82,firstSamples:120,distinctPlayers:59,knownPlayerSamples:240,identifiedMasters:240,timedMatches:120,averageSeconds:733}
const versionScope={appliedEffectVersion:'sample-v1',environment:{matches:120,samples:240,versions:1},groups:[]}
const outcomes={selected:120,excluded:'',reasons:{}}
const data={generated:new Date().toISOString(),scheduled:true,snapshot:'sample',alertCount:1,handCount:1,carriedCount:0,environment:env,versionScope,outcomes,minimum:30,masters:[['S01-01M1',70,44],['S01-04M2',50,16],['S01-03M2',60,24],['S01-02M3',28,14],['S02-05M2',30,20],['S02-06M1',2,2]].map(([masterId,samples,wins])=>({masterId,samples,wins,known:samples,players:Math.min(samples,35),peak:3})),
 matchups:[['S01-01M1','S01-04M2',50,34],['S01-04M2','S01-01M1',50,16],['S01-01M1','S01-01M1',20,10],['S02-05M2','S01-03M2',30,20],['S01-03M2','S02-05M2',30,10]].map(([masterId,opponentMasterId,samples,wins])=>({masterId,opponentMasterId,samples,wins})),
 cards:[{cardId:'S01-0109',sampleSize:70,wins:44,gihSamples:35,gnsSamples:35,inHandWinRateDelta:.342857,interval:{low:.02,high:.59},known:70,players:45,peak:2,compared:0,carried:0,unknownHandSamples:0,notStartedSamples:0}],total:1}
adminApi.balanceCards=async (q,group,page,snapshot)=>({items:data.cards,group,page,total:1,snapshot,generated:data.generated})
window.calls=[]
adminApi.balanceOverview=async q=>{
  window.calls.push(q)
  if(window.fail)throw Error('合成读取错误')
  if(window.late)await new Promise(resolve=>window.resume=resolve)
  if(window.empty)return {...data,environment:{...env,matches:0,samples:0},versionScope:{...versionScope,environment:{matches:0,samples:0}},outcomes:{...outcomes,selected:0},masters:[],cards:[],total:0,alertCount:0,handCount:0,carriedCount:0,matchups:[]}
  return data
}
adminApi.cardAnalyticsDetail=async(id,q)=>{window.detail={id,q};return {summary:{...data.cards[0],gihWins:28,gnsWins:16,gihWinRate:.8,gnsWinRate:16/35,handCoverageSamples:70,averageQuantity:2,inclusionRate:70/240,winRate:44/70,eligibleSampleSize:240,includedMatches:60},breakdowns:[],quantityDistribution:[],turnDistribution:[],matchups:[],recentMatches:[],versionScope,outcomes}}
adminApi.masterAnalytics=async q=>{window.master=q;return {selectedMasterId:q.masterId||null,versionScope,outcomes,items:[],matchups:[],trend:[],popularDecks:[]}}
window.revoke=()=>{authState.verified=false;platformState.account=null}
const router=createRouter({history:createMemoryHistory(),routes:[{path:'/',component:Page}]})
createApp({render:()=>h(Page)}).use(router).mount('#app')
`
const server=await createServer({configLoader:'runner',server:{host:'127.0.0.1',port:0},plugins:[{
 name:'balance-fixture',resolveId:id=>id==='/balance-fixture.js'?id:null,load:id=>id==='/balance-fixture.js'?entry:null,
 configureServer(s){s.middlewares.use((req,res,next)=>{
  if(req.url==='/balance-test'){res.setHeader('Content-Type','text/html;charset=utf-8');res.end('<meta name="viewport" content="width=device-width"><style>body{background:#091119;margin:0}#app{padding:12px;max-width:1280px;margin:auto;height:100vh;overflow:auto}</style><div id="app"></div><script type="module" src="/balance-fixture.js"></script>');return}
  next()
 })}
}]})
let browser
try{
 await server.listen()
 browser=await chromium.launch({channel:'msedge',headless:true})
 const page=await browser.newPage(),errors=[]
 page.setDefaultTimeout(12000)
 page.on('pageerror',e=>errors.push(e.message))
 await page.route('**/*',r=>new URL(r.request().url()).hostname==='127.0.0.1'?r.continue():r.abort())
 await page.goto(server.resolvedUrls.local[0]+'balance-test')
 await page.locator('.row').first().waitFor()
 const q=await page.evaluate(()=>window.calls[0])
 assert.equal(q.from,'2026-11-13');assert.equal(q.to,'2026-12-12')
 for(const width of [1440,1024,768,390,320]){
  await page.setViewportSize({width,height:900})
  await page.waitForTimeout(160)
  assert.ok(await page.locator('.balance').evaluate(el=>el.scrollWidth<=el.clientWidth+1),String(width))
  if(width===1440||width===390)await page.screenshot({path:path.join(out,'balance-'+width+'.png')})
 }
 const button=text=>page.getByRole('button',{name:text,exact:true})
 await button('单卡分析').click()
 await page.locator('.cards').first().click()
 await page.waitForFunction(()=>window.detail)
 assert.equal(await page.evaluate(()=>window.detail.q.effectVersion),'sample-v1')
 await button('← 返回平衡性总览').click()
 await button('对阵分析').click()
 await page.locator('.row').first().click()
 await page.waitForFunction(()=>window.master)
 assert.equal(await page.evaluate(()=>window.master.opponentMasterId),'S01-04M2')
 await button('← 返回平衡性总览').click()
 await page.evaluate(()=>window.fail=true);await button('刷新').click()
 await page.getByRole('alert').waitFor()
 await page.evaluate(()=>{window.fail=false;window.empty=true});await button('重试').click()
 await page.getByText(/此范围没有有效排位/).waitFor()
 await page.evaluate(()=>{window.empty=false;window.late=true});await button('近 7 日').click()
 await page.waitForFunction(()=>window.resume)
 await page.evaluate(()=>{window.revoke();window.resume()})
 await page.waitForTimeout(150)
 assert.equal(await page.locator('.stats').count(),0)
 assert.deepEqual(errors,[])
 console.log('BAL-1216 browser: five widths, card and matrix drill-through, retry, empty, revoked stale response passed')
}finally{await browser?.close();await server.close()}
