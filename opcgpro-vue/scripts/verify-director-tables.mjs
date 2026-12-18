// Use the same guarded D/E environment as scripts/verify-l12-director.ps1.
import assert from 'node:assert/strict'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
const { L12_QA_OUT: out, L12_VITE_CACHE_DIR: cache } = process.env
assert.ok(process.env.L12_DIRECTOR_GUARDED === '1' && [out, cache].every(p => p && path.isAbsolute(p)))
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const entry = `
import { createApp, h, ref } from 'vue'
import '/src/style.css'
import '/src/l12/site/uiSystem.css'
import { authState, platformState, tournamentApi } from '/src/l12/platform.ts'
import Tables from '/src/l12/game/DirectorTables.vue'
import { bestTable, tableScores } from '/src/l12/game/directorTableInfo.ts'
import * as d from '/src/l12/game/directorTournament.ts'
platformState.account = {id:'owner', role:'user'}
authState.verified = true
const matches = Array.from({length:10}, (_, i) => ({
  id:'m'+i, table:i+1, playerAAccountId:'p'+i, playerBAccountId:'q'+i,
  playerAName:['北辰','临江','木棉','梅雨','朝歌','明月','祝融','暮春','游园','日落'][i],
  playerBName:['长河','香雪','黄昏','小楼','牧野','阿云','兰陵','小满','晴川','晨光'][i],
  status:'waiting', canSpectate:false
}))
Object.assign(matches[1],{status:'running',canSpectate:true})
matches[2].playerAAccountId='owner'
matches[3].playerBAccountId=undefined
matches[3].playerBName=''
matches[4].status='completed'
matches[5].status='running'
matches[6].paused=true
matches[7].readyA=matches[7].readyB=true
const round = {id:'r1',number:5,status:'running',matches}
const item = {id:'t1',code:'C1',version:1,status:'running',organizerAccountId:'owner',name:'十二军团邀请赛',rounds:[round]}
item.visibility='public';item.registrationVisibility='public'
item.rules={deckVisibility:'always'}
item.participants=matches.flatMap((m,i)=>[m.playerAAccountId,m.playerBAccountId].filter(Boolean).map((accountId,side)=>({accountId,
  deck:{masterId:'S01-'+['01M1','02M1','04M2','03M1','01M2','03M2','02M3','04M1'][(i*2+side)%8]}})))
item.finalSwissStandings=item.participants.map((p,i)=>({accountId:p.accountId,rank:i+1,roundNumber:4,
  wins:4-Math.floor(i/4),losses:Math.floor(i/4),draws:0,byes:0}))
const clean=ref(false)
const f=window.qa={ d,bestTable,tableScores,matches,round,item,clean,platformState,authState,count:0,exits:0 }
tournamentApi.getByCode = async code => {
  if(code!==item.code) throw Error('Unexpected code')
  f.count++
  if(f.failure) throw { status:f.failure }
  const snapshot = structuredClone(item)
  if(f.hold) await new Promise(resolve=>{f.release=resolve})
  return snapshot
}
d.startDirectorTournament(structuredClone(item), matches[0])
f.app=createApp({setup(){
  f.host=d.useDirectorTournament()
  return ()=>h(Tables, {clean:clean.value, onSelect:m=>{d.directorTarget.value=m.id}, onExit:()=>f.exits++, onRefresh:f.host.refresh})
}})
f.app.mount('#root')
`
const server=await createServer({
  root:path.resolve(import.meta.dirname,'..'), configLoader:'runner', cacheDir:cache,
  server:{host:'127.0.0.1',port:0,hmr:false},
  plugins:[{name:'director-table-check',
    resolveId(id){if(id==='/tables.js')return id},
    load(id){if(id==='/tables.js')return entry},
    configureServer(s){s.middlewares.use((req,res,next)=>{
      if(req.url!=='/tables')return next()
      res.setHeader('Content-Type','text/html;charset=utf-8')
      res.end('<div id="root" style="position:fixed;inset:0"></div><script type="module" src="/tables.js"></script>')
    })}
  }]
})
let browser
try {
  await server.listen()
  const origin='http://127.0.0.1:'+server.httpServer.address().port
  browser=await chromium.launch({channel:process.env.L12_BROWSER_CHANNEL || 'chrome',headless:true})
  const page=await browser.newPage({viewport:{width:1280,height:720},serviceWorkers:'block'})
  const errors=[]
  page.on('pageerror', e=>errors.push(e.message))
  page.setDefaultTimeout(8000)
  await page.routeWebSocket(/.*/, s=>s.close())
  await page.route('**/*',r=>{
    const u=new URL(r.request().url())
    return u.origin===origin && !u.pathname.startsWith('/api/') ? r.continue() : r.abort()
  })
  await page.clock.install()
  await page.goto(origin+'/tables')
  await page.waitForSelector('.director-tables')
  const hit = label=>page.getByRole('button',{name:label,exact:true}).click()
  const desk = i=>page.locator('[data-match-id="m'+i+'"]')
  assert.deepEqual(await page.evaluate(()=>[qa.host.allowed.value,qa.host.ready.value,qa.count,qa.host.tables.value.map(m=>m.id)]),[true,false,1,['m0','m1','m6','m7','m8','m9']])
  assert.equal(await page.locator('.table-card').count(),9)
  for (const i of [2,3,4,5]) assert.ok(await desk(i).isDisabled())
  await desk(1).click()
  assert.ok(await page.evaluate(()=>qa.host.ready.value))
  await desk(0).click()
  await desk(0).getByText('杨戬',{exact:true}).waitFor()
  await page.evaluate(()=>Promise.all([...document.images].map(img=>img.decode())))
  assert.match(await desk(0).innerText(),/第1名/)
  assert.match(await desk(0).innerText(),/4胜 0负/)
  assert.deepEqual(await page.evaluate(()=>{
    const m=qa.matches.map(m=>({...m,canSpectate:true,status:'running'}))
    const scores=qa.tableScores(qa.item)
    const pick=(list,byNumber=false,s=scores)=>qa.bestTable(list,s,byNumber)?.table
    const low={...m[8],table:1}, high={...m[0],table:7}
    return [pick([low,high]),pick([low,high],true),pick([low,high],false,new Map()),
      pick([low,{...high,paused:true}]),pick([low,{...high,canSpectate:false}]),pick([{...high,table:8},high])]
  }),[7,1,1,1,1,7])
  assert.ok(await page.evaluate(()=>[...document.querySelectorAll('.table-card')].every(e=>e.scrollHeight<=e.clientHeight+1)))
  await page.screenshot({path:path.join(out,'tables-director.jpg'),quality:92})
  assert.deepEqual(await page.evaluate(()=>{
    const event=structuredClone(qa.item)
    const a=event.rounds[0].matches[0]
    Object.assign(a,{status:'completed',result:'player-b'})
    event.rounds.unshift({number:4,stage:'swiss',matches:[{...a}]})
    const score=qa.tableScores(event).get(a.playerAAccountId)
    return [score.wins,score.losses,score.rank]
  }),[4,1,1])
  await hit('下一页')
  assert.ok(await desk(9).isVisible())
  await hit('上一页')
  await hit('返回')
  assert.equal(await page.evaluate(()=>qa.exits),1)
  await page.evaluate(()=>qa.clean.value=true)
  assert.equal(await page.locator('button').count(),0)
  await desk(1).click()
  assert.equal(await page.evaluate(()=>qa.d.directorTarget.value),'m0')
  await page.screenshot({path:path.join(out,'tables-clean.jpg'),quality:92})
  await page.evaluate(async()=>{qa.item.rules.deckVisibility='private';await qa.host.refresh()})
  assert.equal(await desk(0).locator('img').count(),0)
  assert.doesNotMatch(await desk(0).innerText(),/杨戬/)
  await page.evaluate(async()=>{qa.item.registrationVisibility='staff';await qa.host.refresh()})
  assert.doesNotMatch(await desk(0).innerText(),/北辰|长河|第1名|4胜/)
  await page.evaluate(()=>{qa.item.version=2;Object.assign(qa.matches[0],{status:'running',canSpectate:true})})
  await page.clock.fastForward(5100)
  await page.waitForFunction(()=>qa.host.ready.value)
  await page.clock.fastForward(3100)
  assert.ok(await desk(9).isVisible())
  await page.evaluate(async()=>{qa.item.version=1;qa.matches[0].status='completed';await qa.host.refresh()})
  assert.ok(await page.evaluate(()=>qa.host.ready.value))
  await page.evaluate(async()=>{qa.item.version=3;qa.failure=503;await qa.host.refresh()})
  assert.deepEqual(await page.evaluate(()=>[qa.host.ready.value,!!qa.host.error.value]),[false,true])
  await page.evaluate(async()=>{qa.failure=0;qa.hold=true;void qa.host.refresh()})
  await page.waitForFunction(()=>!!qa.release)
  await page.evaluate(()=>{
    qa.hold=false
    qa.item.version=4
    qa.round.status='completed'
    window.dispatchEvent(new Event('l12-resource-tournaments'))
    qa.release()
  })
  await page.waitForFunction(()=>qa.d.directorTournament.value.version===4)
  assert.equal(await page.locator('.lead h2').innerText(),'等待下一轮配对')
  assert.deepEqual(await page.evaluate(()=>[qa.host.ready.value,qa.host.tables.value.length]),[false,0])
  await page.evaluate(async()=>{
    qa.item.version=5
    qa.item.rounds.push({id:'r2',number:6,status:'pending',matches:[{...qa.matches[9],id:'new',table:1}]})
    qa.clean.value=false
    await qa.host.refresh()
  })
  assert.deepEqual(await page.evaluate(()=>[qa.host.round.value.number,!!qa.host.selected.value,qa.host.tables.value.length]),[6,false,1])
  await page.locator('[data-match-id="new"]').click()
  assert.equal(await page.evaluate(()=>qa.d.directorTarget.value),'new')
  await page.setViewportSize({width:390,height:844})
  await page.waitForFunction(()=>!qa.host.allowed.value)
  assert.equal(await page.evaluate(()=>qa.d.startDirectorTournament(qa.item,qa.item.rounds.at(-1).matches[0])),false)
  await page.setViewportSize({width:1280,height:720})
  await page.waitForFunction(()=>qa.host.allowed.value)
  assert.deepEqual(await page.evaluate(()=>{
    const output=[]
    qa.platformState.account.id='guest'
    output.push(qa.d.canStayDirector(qa.item,true),qa.host.allowed.value)
    qa.platformState.account.role='admin'
    output.push(qa.d.canStayDirector(qa.item,true),qa.host.allowed.value)
    qa.authState.verified=false
    output.push(qa.d.canStayDirector(qa.item,true))
    Object.assign(qa.platformState.account,{id:'owner',role:'user'})
    qa.authState.verified=true
    return output
  }),[false,false,true,false,false])
  await page.evaluate(async()=>{qa.item.organizerAccountId='changed';await qa.host.refresh()})
  assert.equal(await page.evaluate(()=>qa.host.allowed.value),false)
  const before=await page.evaluate(()=>{qa.app.unmount();qa.d.stopDirectorTournament();return qa.count})
  await page.clock.fastForward(11000)
  assert.deepEqual(await page.evaluate(()=>[qa.count,qa.d.directorTarget.value,qa.d.directorTournament.value]),[before,'',null])
  assert.deepEqual(errors,[])
  console.log('PASS: staging, eligibility, selection, clean feed, pagination, polling, stale reads, retry, round transition, identity, viewport, teardown')
} finally {await browser?.close();await server.close()}
