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
import {adminApi,authState,platformState,adminSample,PlatformRequestError} from '/src/l12/platform.ts'
import '/src/style.css'
const preparing=location.search.includes('preparing')
const fallback=location.search.includes('fallback')
if(!preparing && !fallback)adminSample.until='2026-12-12'
adminSample.info={season:'demo'}
platformState.account={id:'fixture',permissions:['admin.analytics.read'],permissionVersion:1}
authState.verified=true
const env={samples:240,matches:120,firstWins:82,firstSamples:120,distinctPlayers:59,knownPlayerSamples:240,identifiedMasters:240,timedMatches:120,averageSeconds:733}
const versionScope={appliedEffectVersion:'sample-v1',environment:{matches:120,samples:240,versions:1},groups:[]}
const outcomes={visible:124,eligible:120,draws:1,unfinished:1,insufficient:1,invalid:1,selected:120,excluded:'',reasons:{normal:120,surrender:0,'operation-timeout':0,'total-timeout':0,'disconnect-timeout':0,other:0,unknown:0},afterSamples:240,beforeSamples:240,beforeWins:120,afterWins:120,interrupted:0,selectedInterrupted:0}
const fact={exact:42,inferred:3,partial:2}
const quality={inclusions:400,handKnown:360,handUnknown:28,notStarted:12,bothCount:0,strongCount:0,peak:5,draw:fact,play:fact,activation:fact,settlement:fact}
const data={quality,generated:new Date().toISOString(),scheduled:true,snapshot:'sample',alertCount:1,handCount:1,carriedCount:0,environment:env,versionScope,outcomes,minimum:30,masters:[['S01-01M1',70,44],['S01-04M2',50,16],['S01-03M2',60,24],['S01-02M3',28,14],['S02-05M2',30,20],['S02-06M1',2,2]].map(([masterId,samples,wins])=>({masterId,samples,wins,known:samples,players:Math.min(samples,35),peak:Math.ceil(samples/35)})),
 matchups:[['S01-01M1','S01-04M2',50,34],['S01-04M2','S01-01M1',50,16],['S01-01M1','S01-01M1',20,10],['S02-05M2','S01-03M2',30,20],['S01-03M2','S02-05M2',30,10]].map(([masterId,opponentMasterId,samples,wins])=>({masterId,opponentMasterId,samples,wins})),
 cards:[{cardId:'S01-0109',sampleSize:70,wins:44,gihSamples:35,gnsSamples:35,inHandWinRateDelta:.342857,interval:{low:.02,high:.59},known:70,players:45,peak:2,compared:0,carried:0,unknownHandSamples:0,notStartedSamples:0}],total:1}
adminApi.balanceLab=async(q,o)=>{
 const s={n:50,wins:32,players:20},e={n:0,wins:0,players:0}
 const master='S01-01M1',id='S01-0109',a=[s,e,s,s]
 const test={players:0,samples:0,plus:0,minus:0,delta:null,q:null}
 const m={master,all:s,first:s,second:e,rest:s,popular:e,known:50,peak:4,withoutOne:s,withoutThree:s,
   decks:1,topDeck:50,deckSamples:50,breadth:1,equal:.64,matched:0,variants:[{score:s,cards:{[id]:3}}]}
 return {generated:data.generated,hot:[master],scope:240,selected:50,matches:50,versions:1,missing:0,mirrors:10,tiers:[],
   masters:[m],cards:[{id,master,buckets:a,withoutOne:a,carry:test,third:test}],combos:[],
   plans:o.plans.map(()=>({total:s,decks:1,replacements:50,breakdown:[]})),
   details:o.details?{total:s,covered:0,disasterCoverage:0,usage:[],curves:[],outcomes:[],disasters:[],survival:[]}:null}
}
const requestCards=adminApi.balanceCards
adminApi.balanceCards=async(q,group,page,snapshot,order,signal)=>{
 window.cardRequest={group,page,snapshot,order}
 window.pageScope=q
 if(q.masterId)return requestCards(q,group,page,snapshot,order,signal)
 return {items:data.cards,group,page,total:1,snapshot,generated:data.generated,
   eligibleSamples:240,cardCount:1,commonCount:0,alertCount:1,handCount:1,carriedCount:0}
}
adminApi.balanceVersions=async(q,page)=>{
 window.versionScope=q
 return {page,total:11,items:Array.from({length:page===1?10:1},(_,i)=>({
  effectVersion:'sample-v'+((page-1)*10+i+1),environment:'env:dec',samples:44,matches:22,
  firstUtc:'2026-12-02T13:00:00Z',lastUtc:'2026-12-03T17:00:00Z',rulesVersion:'r',seasonId:'s'
 }))}
}
const score=(n=40,wins=22)=>({n,wins})
window.slices=[]
adminApi.balanceResearch=async (q,group,page,snapshot,order)=>{
 window.slices.push({q,group,page,snapshot,order})
 if(window.badStudy)throw Error('观察整理中')
 if(group==='research') return {
  tempo:{matches:120,timed:118,median:472,short:8,long:2,mirrors:10,roundSamples:118,averageRound:6,rounds:[{round:6,n:118}],concessions:12,known:9,early:3},
  masters:data.masters.map((m,i)=>{
    const base=score(m.samples,m.wins)
    const split=i===0?score(35,24):score(m.samples/2,Math.ceil(m.wins/2))
    const head=i===0?score():split
    return {...m,score:base,nonMirror:i===0?score(50,34):base,first:split,second:score(m.samples-split.n,m.wins-split.wins),
      playerRate:m.wins/m.samples,variants:i===0?3:2,head,rest:score(m.samples-head.n,m.wins-head.wins),
      opponents:1,top:i===0?'S01-04M2':'S01-01M1',contribution:i===0?34:m.wins,favored:0,unfavored:0,qualified:0}
  }).sort((a,b)=>b.samples-a.samples),
  variants:13,cards:60,combinations:1
 }
 if(group.startsWith('source:'))return {masterId:group.slice(7),opponents:[{masterId:'S01-04M2',score:score(50,34),first:score(25,19),second:score(25,15)}],tiers:[{label:'未知',score:score(70,44)}],core:[{id:'S01-0109',...score(),copies:80}],headCards:['S01-0109']}
 const items=group==='builds'?[{masterId:'S01-01M1',score:score(),players:8,seconds:481,cards:[{cardId:'S01-0109',section:'main',quantity:2}],opponents:[]}]:
   group==='combinations'?[{masterId:'S01-01M1',pair:{a:'S01-0109',b:'S01-0108',both:score(40,31),onlyA:score(),onlyB:score(),neither:score(),gap:.225}}]:
   [{id:'S01-0109',...score(),masters:1}]
 return {items,total:group==='card-trends'?11:1,page}
}
window.calls=[]
adminApi.balanceOverview=async(q,signal)=>{
  window.lastSignal=signal
  if (location.search.includes('same-point')) {
    const masters = data.masters.map(m => ({...m, samples:40, wins:20, known:40}))
    const ranks = location.search.includes('mixed') ? [0,1,1,2,3,4] : [0,0,0,0,0,0]
    const matchups = masters.flatMap((m,i) => masters.filter(o => m !== o).map(o => ({
      masterId:m.masterId, opponentMasterId:o.masterId, samples:8, wins:4 + Math.sign(ranks[masters.indexOf(o)] - ranks[i]),
    })))
    return {...data, masters, matchups}
  }
  if(window.storageBusy)throw new PlatformRequestError('暂时无法保存',503,'storage_unavailable','test-busy')
  window.calls.push(q)
  if(preparing && Date.parse(q.to)-Date.parse(q.from)===29*86400000)
    throw new PlatformRequestError('等待下一次整理',503,'balance_preparing','fixture')
  if(window.fail)throw Error('合成读取错误')
  if(window.late)await new Promise(resolve=>window.resume=resolve)
  if(window.empty)return {...data,environment:{...env,matches:0,samples:0},versionScope:{...versionScope,environment:{matches:0,samples:0}},outcomes:{...outcomes,visible:0,eligible:0,invalid:0,draws:0,unfinished:0,insufficient:0,selected:0},masters:[],cards:[],total:0,alertCount:0,handCount:0,carriedCount:0,matchups:[]}
  if(q.seasonId)return {...data,scheduled:false,outcomes:{...outcomes,excluded:q.excludeOutcomes}}
  if(preparing)return {...data,previous:true,through:'2026-12-10'}
  if(fallback && q.latest)return {...data,through:'2026-12-12',fallbackFrom:'sample-v12',
   versionScope:{...versionScope,appliedEffectVersion:'env:dec'},
   daily:[{day:'2026-12-12',matches:120,firstSamples:120,firstWins:82}]}
  if(q.effectVersion==='all')return {...data,scheduled:false,versionScope:{...versionScope,appliedEffectVersion:null}}
  if(q.effectVersion!=='environment')return {...data,scheduled:false,versionScope:{...versionScope,appliedEffectVersion:q.effectVersion==='current'?'sample-v12':q.effectVersion}}
  return data
}
adminApi.cardAnalyticsDetail=async(id,q)=>{window.detail={id,q};return {summary:{...data.cards[0],gihWins:28,gnsWins:16,gihWinRate:.8,gnsWinRate:16/35,handCoverageSamples:70,averageQuantity:2,inclusionRate:70/240,winRate:44/70,eligibleSampleSize:240,includedMatches:60},breakdowns:[],quantityDistribution:[],turnDistribution:[],matchups:[],recentMatches:[],versionScope:{...versionScope,appliedEffectVersion:q.effectVersion==='all'?null:q.effectVersion},outcomes:{...outcomes,excluded:q.excludeOutcomes}}}
adminApi.masterAnalytics=async q=>{
  window.master=q
  const cards = location.search.includes('same-point') ? {items:[],total:0,summary:{versionScope,outcomes}} : undefined
  return {selectedMasterId:q.masterId||null,versionScope,outcomes,items:[],matchups:[],trend:[],popularDecks:[],cards}
}
window.revoke=()=>{authState.verified=false;platformState.account=null}
const router=createRouter({history:createMemoryHistory(),routes:[{path:'/',component:Page}]})
createApp({render:()=>h(Page)}).use(router).mount('#app')
`
const server=await createServer({configLoader:'runner',server:{host:'127.0.0.1',port:0},plugins:[{
 name:'balance-fixture',resolveId:id=>id==='/balance-fixture.js'?id:null,load:id=>id==='/balance-fixture.js'?entry:null,
 configureServer(s){s.middlewares.use((req,res,next)=>{
  if(req.url?.split('?')[0]==='/balance-test'){res.setHeader('Content-Type','text/html;charset=utf-8');res.end('<meta name="viewport" content="width=device-width"><style>body{background:#091119;margin:0}#app{padding:12px;max-width:1280px;margin:auto;height:100vh;overflow:auto}</style><div id="app"></div><script type="module" src="/balance-fixture.js"></script>');return}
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
 // Use the real URL builder for the master query, including the resolved environment and dates.
 const masterReads=[]
 await page.route(/\/analytics\/cards\?/,async r=>{
   const q=Object.fromEntries(new URL(r.request().url()).searchParams)
   masterReads.push(q)
   const {masterId,group}=q
   const quiet=masterId==='S01-04M2', common=group==='common'
   const item={cardId:'S01-0109',sampleSize:60,wins:45,gihSamples:30,gnsSamples:30,
     gihWinRate:1,gnsWinRate:.5,inHandWinRateDelta:.5,interval:{low:.18,high:.75},
     known:60,players:30,peak:2,carried:60,compared:40,excluded:0,comparisonWinRate:.25,delta:.5,
     unknownHandSamples:0,notStartedSamples:0}
   const staple={...item,cardId:'S01-0108',sampleSize:100,wins:55,gihSamples:0,gnsSamples:0,known:100,
     unknownHandSamples:100,carried:0,compared:0,excluded:100,delta:null,comparisonWinRate:null,inHandWinRateDelta:null}
   const items=quiet && group==='alerts'?[]:common||quiet?[staple]:group==='all'?[item,staple]:[item]
   await r.fulfill({json:{items,group,masterId,page:Number(q.slice),total:items.length,snapshot:'selected',
     generated:new Date().toISOString(),eligibleSamples:100,cardCount:quiet?1:2,commonCount:1,
     alertCount:quiet?0:1,handCount:quiet?0:1,carriedCount:quiet?0:1}})
 })
 const assets=process.env.L12_QA_CARD_ASSETS
 const manifest=assets && JSON.parse(fs.readFileSync(path.resolve(assets,'card-assets.manifest.json'),'utf8'))
 if(assets)await page.route('**/card-assets/**',r=>{
   const u=new URL(r.request().url())
   const file=path.resolve(assets,decodeURIComponent(u.pathname.slice('/card-assets/'.length)))
   if(u.hostname!=='127.0.0.1'||!file.startsWith(path.resolve(assets)+path.sep))return r.abort()
   return r.fulfill({path:file})
 })
 const checkArt=async (container,id)=>{
   const card=page.locator(container+' [data-card="'+id+'"]').first()
   await card.scrollIntoViewIfNeeded()
   const img=card.locator('picture img')
   await img.waitFor()
   if(!manifest)return
   const expected=manifest.cards[id].variants.thumbWebp
   await card.evaluate((node,src)=>new Promise((resolve,reject)=>{
     let tries=0
     const verify=()=>{
       const image=node.closest('[data-card]')?.querySelector('img')
       if(image?.naturalWidth>0 && image.currentSrc.includes(src))return resolve()
       if(++tries>80)return reject(Error(src+' not loaded '+image?.currentSrc))
       setTimeout(verify,50)
     }
     verify()
   }),expected)
 }
 // A mixed plot must not move the target when its list appears on hover.
 await page.setViewportSize({width:1440,height:900})
 await page.goto(server.resolvedUrls.local[0]+'balance-test?same-point&mixed')
 const mixedPoint = page.locator('.plot .grouped')
 await mixedPoint.waitFor()
 await page.mouse.move(0,0)
 await mixedPoint.evaluate(el => el.closest('.plot').scrollIntoView({block:'center',behavior:'instant'}))
 const box = await mixedPoint.boundingBox()
 const x = box.x + box.width/2, y = box.y + box.height/2
 await page.mouse.move(x,y)
 await page.locator('.point-choices').waitFor()
 assert.ok(Math.abs((await mixedPoint.boundingBox()).y - box.y) < 1)
 assert.equal(await mixedPoint.innerText(), '2')
 const choicesAtPoint = page.locator('.point-choices [data-card]')
 const idsAtPoint = () => choicesAtPoint.evaluateAll(nodes => nodes.map(n => n.dataset.card).sort())
 assert.deepEqual(await idsAtPoint(), ['S01-03M2', 'S01-04M2'])
 await page.mouse.click(x,y)
 await page.waitForFunction(() => document.activeElement?.matches('.point-choices button'))
 // The same marker also covers two neighbouring centres at this viewport.
 assert.deepEqual(await idsAtPoint(), ['S01-01M1', 'S01-02M3', 'S01-03M2', 'S01-04M2'])
 assert.equal(await page.locator('.point-choices').getAttribute('aria-label'), '位置相近的主宰')
 // Distinct masters may have identical usage and non-mirror win rates.
 await page.goto(server.resolvedUrls.local[0]+'balance-test?same-point')
 const marker = page.locator('.plot button.grouped')
 await marker.waitFor()
 assert.equal(await marker.textContent(), '6')
 const choices = page.locator('.point-choices button')
 const ids = await choices.locator('[data-card]').evaluateAll(cards => cards.map(card => card.dataset.card))
 assert.equal(new Set(ids).size, 6)
 for (const [index, id] of ids.entries()) {
   await page.setViewportSize(index % 2 ? {width:390,height:844} : {width:1440,height:900})
   await marker.click()
   await page.waitForFunction(() => document.activeElement?.matches('.point-choices button[aria-pressed=true]'))
   const choice = choices.nth(index)
   await page.evaluate(() => { window.master = null })
   if (index % 2) { await choice.focus(); await page.keyboard.press('Enter') }
   else await choice.click()
   await page.waitForFunction(() => window.master)
   assert.equal(await page.evaluate(() => window.master.masterId), id)
   await page.locator('.master-drawer[open]').waitFor()
   assert.equal(await page.getByText(/版本与请求不一致|查询不一致/).count(), 0)
   await page.keyboard.press('Escape')
   await page.locator('.master-drawer[open]').waitFor({state:'hidden'})
   await page.locator('.balance-back').click()
   await page.waitForFunction(() => document.activeElement?.closest('.point-choices'))
   assert.equal(await choice.getAttribute('aria-pressed'), 'true')
   assert.ok(await choice.evaluate(button => document.activeElement === button))
 }
 await page.setViewportSize({width:1280,height:720})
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
 assert.equal(await page.evaluate(()=>window.slices.length),0)
 await button('禁限研究').click()
 const lab=page.locator('section.lab')
 await lab.getByText(/实际主牌/).waitFor()
 for(const width of [1280,320]){
   await page.setViewportSize({width,height:900})
   for(const text of ['环境','张数','构筑与组合','方案','历史复盘','战报与天灾']){
     await lab.getByRole('button',{name:text,exact:true}).click()
     assert.ok(await lab.evaluate(el=>el.scrollWidth<=el.clientWidth+1),text+' '+width)
   }
 }
 await lab.getByLabel(/细查同时携带组/).check()
 assert.equal(await lab.getByRole('button',{name:/导出复盘/}).isDisabled(),true)
 await button('重新计算').click()
 await lab.getByText(/战报覆盖 0/).waitFor()
 const [file]=await Promise.all([page.waitForEvent('download'),lab.getByRole('button',{name:/导出复盘/}).click()])
 assert.match(fs.readFileSync(await file.path(),'utf8'),/固定样本/)
 await page.evaluate(()=>window.revoke())
 await lab.waitFor({state:'detached'})
 console.log('BAL14 tabs, responsive, requery, export, revocation passed')
 await page.goto(server.resolvedUrls.local[0]+'balance-test')
 await page.locator('.row').first().waitFor()
 await button('主宰分析').click()
 await page.locator('.research button.line').first().click()
 await page.getByText(/开局前段位/).waitFor()
 await page.getByText(/按玩家等权/).waitFor()
 assert.equal(await page.evaluate(()=>window.slices.at(-1).group),'source:S01-01M1')
 await button('单卡热度').click()
 await button('下一页').click()
 await page.getByText(/第 2\/2 页/).waitFor()
 await page.getByLabel('单卡热度排序指标').selectOption('win-rate')
 await page.waitForFunction(()=>window.slices.at(-1).order?.direction==='desc')
 assert.deepEqual(await page.evaluate(()=>window.slices.at(-1).order),{sort:'win-rate',direction:'desc'})
 assert.equal(await page.evaluate(()=>window.slices.at(-1).page),1)
 await button('单卡热度切换为升序').click()
 await page.waitForFunction(()=>window.slices.at(-1).order?.direction==='asc')
 await checkArt('.research','S01-0109')
 await button('构筑与组合').click()
 await page.getByText('查看完整构筑').waitFor()
 assert.equal(await page.locator('.research .deck-cards').count(),0)
 await page.getByText('查看完整构筑').click()
 await checkArt('.research .deck-cards','S01-0109')
 await page.getByLabel('完整构筑排序指标').selectOption('players')
 await page.waitForFunction(()=>window.slices.at(-1).order?.sort==='players')
 await button('双卡候选 · 1').click()
 await page.getByText(/同时带/).waitFor()
 assert.deepEqual(await page.evaluate(()=>window.slices.at(-1).order),{})
 await page.getByLabel('双卡候选排序指标').selectOption('gap')
 await page.waitForFunction(()=>window.slices.at(-1).order?.sort==='gap')
 await checkArt('.research','S01-0109')
 await checkArt('.research','S01-0108')
 await checkArt('.research','S01-01M1')
 await page.locator('.research').screenshot({path:path.join(out,'pair-320.png')})
 await button('环境与节奏').click()
 await page.getByText(/投降回合未知 3 局/).waitFor()
 assert.ok(await page.evaluate(()=>window.slices.every(x=>x.snapshot==='sample')))
 await page.evaluate(()=>window.badStudy=true)
 await button('单卡热度').click()
 await page.getByText(/观察整理中/).waitFor()
 await page.evaluate(()=>window.badStudy=false)
 await button('重试观察').click()
 await page.locator('.research button.line').first().waitFor()
 for(const width of [320,390,768,1024,1440]){
  await page.setViewportSize({width,height:900})
  for(const tab of ['主宰分析','单卡热度','构筑与组合','环境与节奏']){
   await button(tab).click()
   if(tab==='主宰分析')await page.locator('.research button.line').first().click()
   await page.waitForTimeout(90)
   assert.ok(await page.locator('.research').evaluate(el=>el.scrollWidth<=el.clientWidth+1),tab+' '+width)
   if(tab==='主宰分析' && [390,1440].includes(width)){
    assert.doesNotMatch(await page.locator('.research').innerText(),/(?:头部构筑|单人最高) (?:1[1-9]\d|10[1-9])\./)
    await page.setViewportSize({width,height:3100})
    await page.locator('.research').screenshot({path:path.join(out,'research-'+width+'.png')})
    await page.setViewportSize({width,height:900})
   }
  }
 }
 await page.setViewportSize({width:320,height:900})
 await button('单卡分析').click()
 await page.getByLabel('单卡对照排序指标').selectOption('coverage')
 await button('单卡对照切换为升序').click()
 await page.waitForFunction(()=>window.cardRequest?.order?.direction==='asc')
 assert.deepEqual(await page.evaluate(()=>window.cardRequest.order),{sort:'coverage',direction:'asc'})
 await checkArt('.cards','S01-0109')
 await page.locator('.cards').first().click()
 const evidence=page.getByRole('dialog',{name:'单卡对照依据'})
 await evidence.getByRole('button',{name:'查看单卡详情 ↗'}).click()
 await page.waitForFunction(()=>window.detail)
 assert.equal(await page.evaluate(()=>window.detail.q.effectVersion),'sample-v1')
 await button('← 返回平衡性总览').click()
 await button('主宰分析').click()
 await button('查看杨戬构筑单卡').click()
 const study=page.locator('.card-study')
 await study.getByText('杨戬 · 有效参赛 100 份').waitFor()
 const scoped=masterReads.at(-1)
 assert.equal(scoped.masterId,'S01-01M1')
 assert.equal(scoped.group,'alerts')
 assert.equal(scoped.effectVersion,'sample-v1')
 assert.equal(scoped.view,'balance')
 assert.equal(scoped.prepared,undefined)
 assert.equal(scoped.snapshot,undefined)
 assert.ok(scoped.fromUtc && scoped.toUtc)
 const row=study.locator('.cards').first()
 assert.match(await row.innerText(),/双项同向/)
 assert.match(await row.innerText(),/60.0%/)
 await button('全部达标卡').click()
 await study.locator('.cards').nth(1).waitFor()
 for(const width of [1440,1024,768,390,320]){
   await page.setViewportSize({width,height:900})
   assert.ok(await study.evaluate(el=>el.scrollWidth<=el.clientWidth+1),'master cards '+width)
   if([390,1440].includes(width))await study.screenshot({path:path.join(out,'master-cards-'+width+'.png')})
 }
 await page.getByLabel('单卡对照排序指标').selectOption('delta')
 await button('单卡对照切换为升序').click()
 await row.click()
 assert.equal(masterReads.at(-1).direction,'asc')
 assert.equal(masterReads.at(-1).sort,'delta')
 assert.equal(masterReads.at(-1).masterId,'S01-01M1')
 await evidence.getByText('40 份 · 25.0%').waitFor()
 await evidence.getByText(/单人最高/).waitFor()
 assert.ok(await evidence.evaluate(el=>el.scrollWidth<=el.clientWidth+1))
 await evidence.screenshot({path:path.join(out,'master-evidence-320.png')})
 await evidence.getByRole('button',{name:'查看单卡详情 ↗'}).click()
 await page.waitForFunction(()=>window.detail?.q.masterId==='S01-01M1')
 assert.equal(await page.evaluate(()=>window.detail.q.effectVersion),'sample-v1')
 await button('← 返回平衡性总览').click()
 await study.getByText('杨戬 · 有效参赛 100 份').waitFor()
 await button('高收录缺对照 · 1').click()
 await study.getByText(/常用程度不能证明强度/).waitFor()
 await checkArt('.cards','S01-0108')
 await button('选择使用方主宰').click()
 const picker=page.getByRole('dialog',{name:'选择使用方主宰'})
 await picker.getByRole('searchbox').fill('须佐之男')
 await picker.locator('[data-choice-id="S01-04M2"] .single-card-actions').getByRole('button',{name:'选择',exact:true}).click()
 await study.getByText(/可比样本不足/).waitFor()
 await button('查看全部达标卡').click()
 await study.locator('.cards').first().waitFor()
 assert.equal(masterReads.at(-1).masterId,'S01-04M2')
 await button('清除使用方主宰').click()
 await study.getByText('全部主宰 · 有效参赛 240 份').waitFor()
 assert.equal(await page.evaluate(()=>window.cardRequest.snapshot),'sample')
 await button('主宰分析').click()
 await button('杨戬的重点单卡').click()
 await study.getByText('杨戬 · 有效参赛 100 份').waitFor()
 await button('清除使用方主宰').click()
 await study.getByText('全部主宰 · 有效参赛 240 份').waitFor()
 console.log('Master card scope, drawer, picker, sort, low evidence and return passed')
 await button('对阵分析').click()
 await page.getByLabel('主宰矩阵双轴排序指标').selectOption('samples')
 await button('主宰矩阵双轴切换为升序').click()
 const axis=part=>page.locator('.table-box '+part+' th [data-card]').evaluateAll(nodes=>nodes.map(n=>n.dataset.card))
 assert.deepEqual(await axis('thead'),await axis('tbody'))
 assert.equal((await axis('thead'))[0],'S02-06M1')
 assert.equal(await page.locator('.table-box td img').count(),0)
 await page.getByLabel('主宰矩阵双轴排序指标').selectOption('')
 const cell=page.locator('.table-box td button').first()
 await cell.click()
 await button('复核此对阵 ↗').waitFor()
 assert.ok(await page.locator('.balance').evaluate(el=>el.scrollWidth<=el.clientWidth+1))
 await page.locator('.row').first().click()
 await page.waitForFunction(()=>window.master)
 assert.equal(await page.evaluate(()=>window.master.opponentMasterId),'S01-04M2')
 await button('← 返回平衡性总览').click()
 await page.locator('.stats').waitFor()
 const before=await page.evaluate(()=>window.calls.length)
 await page.evaluate(()=>{
   const click=name=>Array.from(document.querySelectorAll('.balance .head button')).find(b=>b.textContent.trim()===name).click()
   for(const name of ['近 7 日','近 30 日','近 7 日','近 30 日','近 7 日'])click(name)
 })
 await page.waitForFunction(n=>window.calls.length>n,before)
 await page.locator('.stats').waitFor()
 assert.equal(await page.evaluate(()=>window.calls.length),before+1)
 await page.evaluate(()=>window.storageBusy=true)
 await button('刷新').click()
 await page.getByText(/刷新失败，仍显示上次成功读取的结果/).waitFor()
 assert.equal(await page.locator('.stats').count(),1)
 assert.match(await page.getByRole('alert').innerText(),/test-busy/)
 await page.evaluate(()=>{window.storageBusy=false;window.fail=true});await button('刷新').click()
 await page.getByRole('alert').waitFor()
 await page.evaluate(()=>{window.fail=false;window.empty=true});await button('重试').click()
 await page.getByText(/此范围没有有效排位/).waitFor()
 await page.evaluate(()=>{window.empty=false;window.late=true});await button('近 7 日').click()
 await page.waitForFunction(()=>window.resume)
 await page.evaluate(()=>{window.revoke();window.resume()})
 await page.waitForTimeout(150)
 assert.equal(await page.locator('.stats').count(),0)
 assert.equal(await page.evaluate(()=>window.lastSignal.aborted),true)
 console.log('PEAK five period changes issued one read, transient refresh retained, revocation aborted')
 await page.goto(server.resolvedUrls.local[0]+'balance-test?preparing')
 await page.getByText(/当前显示已整理的近 7 日/).waitFor()
 assert.equal(await button('近 7 日').getAttribute('aria-pressed'),'true')
 assert.equal(await page.evaluate(()=>window.calls.length),2)
 assert.equal(await page.evaluate(()=>window.calls.every(q=>q.latest)),true)
 await page.getByText(/当前显示上一期，统计截至 2026-12-10/).waitFor()
 await page.getByText(/每日北京时间 05:00/).waitFor()
 await page.getByText(/2026-12-04 至 2026-12-10/).first().waitFor()
 await button('重新查看近 30 日').click()
 await page.getByText(/等待下一次整理/).waitFor()
 assert.equal(await page.evaluate(()=>window.calls.length),3)
 assert.equal(await button('近 30 日').getAttribute('aria-pressed'),'true')
 await page.goto(server.resolvedUrls.local[0]+'balance-test?fallback')
 await page.getByText(/已显示最近有样本的环境/).waitFor()
 assert.equal(await page.evaluate(()=>window.calls[0].beijing),true)
 assert.equal(await page.locator('.daily button').count(),30)
 await button('样本质量与口径 ›').click()
 const quality=page.getByRole('dialog',{name:'样本质量与口径',exact:true})
 await quality.getByText(/历史事实覆盖/).waitFor()
 assert.ok(await quality.locator('.body').first().evaluate(el=>el.scrollWidth<=el.clientWidth+1))
 await page.screenshot({path:path.join(out,'quality-320.png')})
 await quality.getByRole('button',{name:'关闭',exact:true}).click()
 await button('单卡分析').click()
 await page.waitForFunction(()=>window.pageScope?.effectVersion==='env:dec')
 assert.equal(await page.evaluate(()=>window.pageScope.frozen),true)
 assert.equal(await page.evaluate(()=>Boolean(window.pageScope.latest)),false)
 await button('重点关注').click()
 await button('样本质量与口径 ›').click()
 await quality.getByLabel('最低携带份数').fill('15')
 await quality.getByRole('button',{name:'应用门槛'}).click()
 await page.waitForFunction(()=>window.calls.at(-1)?.minimumSample===15)
 assert.equal(await page.evaluate(()=>window.calls.at(-1).effectVersion),'env:dec')
 const versions=page.getByRole('dialog',{name:'选择平衡环境',exact:true})
 await page.getByRole('button',{name:/^版本 · /}).click()
 await versions.getByRole('button',{name:'下一页'}).click()
 await versions.getByText('构建 sample-v11',{exact:true}).waitFor()
 assert.ok(await versions.locator('.body').evaluate(el=>el.scrollWidth<=el.clientWidth+1))
 await page.screenshot({path:path.join(out,'versions-320.png')})
 await versions.getByRole('button',{name:'仅此构建'}).click()
 await page.waitForFunction(()=>window.calls.at(-1).effectVersion==='sample-v11')
 await page.getByRole('button',{name:/^版本 · /}).click()
 await versions.getByRole('button',{name:'全部已记录版本'}).click()
 await page.getByText(/跨版本结果仅供描述/).waitFor()
 assert.equal(await page.evaluate(()=>window.calls.at(-1).closed),false)
 await button('样本质量与口径 ›').click()
 await quality.getByLabel('最低携带份数').fill('10')
 await quality.getByRole('button',{name:'应用门槛'}).click()
 await page.getByText(/最多复用 3 分钟/).waitFor()
 assert.equal(await page.evaluate(()=>window.calls.at(-1).closed),true)
 await button('单卡分析').click()
 await page.waitForFunction(()=>window.pageScope?.effectVersion==='all')
 await page.locator('.cards').first().click()
 await evidence.getByRole('button',{name:'查看单卡详情 ↗'}).click()
 await page.waitForFunction(()=>window.detail?.q.effectVersion==='all')
 assert.equal(await page.evaluate(()=>window.detail.q.beijing),true)
 await button('← 返回平衡性总览').click()
 await button('今日实时').click()
 await page.getByText(/当日尚未结束/).waitFor()
 assert.equal(await page.evaluate(()=>{const q=window.calls.at(-1);return q.from===q.to && q.beijing && !q.latest}),true)
 await page.getByRole('button',{name:/^版本 · /}).click()
 await page.evaluate(()=>window.revoke())
 await page.waitForTimeout(90)
 assert.equal(await page.locator('dialog[open]').count(),0)
 await page.goto(server.resolvedUrls.local[0]+'balance-test')
 await page.locator('.row').first().waitFor()
 await button('本赛季').click()
 await page.waitForFunction(()=>window.calls.at(-1)?.seasonId==='demo')
 await button('样本质量与口径 ›').click()
 await button('结束原因与筛选').click()
 await page.locator('.outcome-strip [value="surrender"]').check()
 await button('应用筛选').click()
 await page.waitForFunction(()=>window.calls.at(-1)?.excludeOutcomes==='surrender')
 await button('主宰分析').click()
 await button('杨戬的重点单卡').click()
 await row.click()
 assert.equal(masterReads.at(-1).seasonId,'demo')
 assert.equal(masterReads.at(-1).fromUtc,undefined)
 assert.equal(masterReads.at(-1).toUtc,undefined)
 assert.equal(masterReads.at(-1).excludeOutcomes,'surrender')
 await evidence.getByRole('button',{name:'查看单卡详情 ↗'}).click()
 await page.waitForFunction(()=>window.detail?.q.seasonId==='demo')
 assert.equal(await page.evaluate(()=>window.detail.q.masterId),'S01-01M1')
 assert.equal(await page.evaluate(()=>window.detail.q.excludeOutcomes),'surrender')
 await button('← 返回平衡性总览').click()
 await row.click()
 await evidence.waitFor()
 await page.evaluate(()=>window.revoke())
 await evidence.waitFor({state:'detached'})
 assert.equal(await study.count(),0)
 console.log('Master cards retained season and outcome exclusions into detail and cleared on revocation')
 assert.deepEqual(errors,[])
 console.log('Card ordering / synchronized axes / lazy builds / '+(assets?'real thumb mapping':'card identity')+' passed')
 console.log('BAL-1217 browser passed with five widths, fallback, version pages, quality, all versions, today, matrix, retry and revocation')
}finally{await browser?.close();await server.close()}
