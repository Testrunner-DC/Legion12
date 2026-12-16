// Run through scripts/verify-l12-director.ps1 so generated artifacts stay in governed storage.
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
const root = path.resolve(import.meta.dirname, '..')
const { L12_QA_OUT: out, L12_VITE_CACHE_DIR: cache } = process.env
assert.ok(process.env.L12_DIRECTOR_GUARDED === '1' && [out,cache].every(p => p && path.isAbsolute(p)))
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const source = fs.readFileSync(path.join(root, 'scripts/verify-batch253-visual.mjs'), 'utf8')
const fixture = source.split('const entry = `')[1].split('const isPicker=')[0]
assert.ok(fixture.includes('l12State.game'))
const entry = fixture + `
import { authState } from '/src/l12/platform.ts'
import { directorViewport, useDirectorAccess } from '/src/l12/directorAccess.ts'
import '/src/l12/motion.css'
import '/src/l12/site/uiSystem.css'
function sample(id){return card(catalog.find(c=>c.id==='S01-'+id), 'fixture-'+id)}
Object.assign(l12State, {director:true, spectating:true, status:'online', connectionIssue:'none'})
const g=l12State.game
Object.assign(g,{activeDisaster:sample('DS08'),disasterValue:7,phase:'Main',round:8,activePlayer:0,firstPlayer:0,
  directorTable:{name:'十二军团邀请赛',round:3,table:1},recentEvents:[]})
for (const [i,p] of g.players.entries()){
 const m=sample(i?'02M1':'01M1')
 p.name=i?'长河':'北辰'
 p.faction=m.faction
 Object.assign(p.master,{masterName:m.name,masterId:m.cardId,hp:i?4:7,maxHp:i?8:10})
 p.relic=sample(i?'0215':'0117')
 p.field=(i?[['0207','0203','0206'],['0202','0204','0201']]:[['0106','0103','0107'],['0101','0102','0105']]).map(r=>r.map(sample))
}
window.fixture={g, directorViewport, platformState, authState}
const app=createApp({setup(){window.fixture.access=useDirectorAccess();return ()=>h(GamePage)}})
app.use(createRouter({history:createMemoryHistory(), routes:[]}))
app.mount('#app')
`
const server = await createServer({ root, configLoader:'runner', cacheDir:cache,
  server:{host:'127.0.0.1',port:0,hmr:false},
  plugins:[{name:'director-local',
    resolveId(id){if(id==='/director-test.js')return id},
    load(id){if(id==='/director-test.js')return entry},
    configureServer(s){s.middlewares.use((req,res,next)=>{
      if(!req.url?.startsWith('/director-test?'))return next()
      res.setHeader('Content-Type','text/html;charset=utf-8')
      res.end('<div id="app"></div><script type="module" src="/director-test.js"></script>')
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
  await page.routeWebSocket(/.*/, s=>s.close())
  await page.route('**/*', r=>{
    const u=new URL(r.request().url())
    if (u.origin!==origin) return r.abort()
    if (u.pathname.startsWith('/api/')) return r.fulfill({json:[]})
    if (u.pathname.startsWith('/card-assets/')) {
      const base=process.env.L12_DIRECTOR_ART
      if (!base) return r.abort()
      const file=path.resolve(base,decodeURIComponent(u.pathname.slice(13)))
      if(file.startsWith(base+path.sep)&&fs.existsSync(file)&&fs.statSync(file).isFile()) return r.fulfill({path:file})
      return r.abort()
    }
    return r.continue()
  })
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
  page.setDefaultTimeout(9000)
  await page.waitForSelector('.director .tools')
  assert.deepEqual(await page.evaluate(()=>{
    const {access,authState,platformState}=window.fixture
    const match={status:'running',canSpectate:true,playerAAccountId:'a',playerBAccountId:'b'}
    const table={organizerAccountId:'host'}
    const results=[]
    for(const [id,role,verified] of [['ref','player',true],['host','player',true],['other','admin',true],['a','admin',true],['host','player',false]]){
      platformState.account={id,role}
      authState.verified=verified
      results.push([access.canDirect(table,match),access.publicDirector.value])
    }
    return results
  }),[[false,false],[true,false],[true,true],[false,true],[false,false]])
  await page.keyboard.press('f')
  assert.equal(await page.locator('.tools,.commander-zone,.resource-zone,.l12-hand,.mat-piles').count(),0)
  assert.deepEqual(await page.evaluate(()=>[[1280,720,'auto'],[1280,720,'on'],[844,390,'off'],[1024,768,'off'],[1920,1080,'off'],[720,1280,'off']].map(v=>window.fixture.directorViewport(...v))),[true,false,false,false,true,false])
  for(const [width,height] of [[1280,720],[1366,768],[1600,900],[1920,1080],[1920,1200],[2560,1080]]){
    await page.setViewportSize({width,height})
    await page.waitForTimeout(180)
    assert.equal(await page.locator('.director .row').count(),12)
    assert.equal(await page.locator('.formation-slot .card-tile').count(),12)
    assert.equal(await page.locator('.hero .portrait + .relic').count(),2)
    const result=await page.evaluate(()=>{
      const bad=[]
      for(const e of document.querySelectorAll('#desk,.hero,.row,.info,.weather,.formation,.stat,.identity b')){
        if(e.scrollWidth>e.clientWidth+2||e.scrollHeight>e.clientHeight+2)bad.push(e.className)
      }
      const box=e=>e.getBoundingClientRect()
      for(const half of document.querySelectorAll('.formation')){
        const slots=Array.from(half.querySelectorAll('.formation-slot'))
        for(const slot of slots){
          const rect=box(slot),card=box(slot.querySelector('.card-tile'))
          if (card.left<rect.left-1||card.right>rect.right+1||card.top<rect.top-1||card.bottom>rect.bottom+1)bad.push('card')
          if(parseFloat(getComputedStyle(slot.querySelector('.card-power')).fontSize)<13)bad.push('power')
        }
        const seat=Number(half.closest('[data-player-index]').dataset.playerIndex)
        const columns=[...new Set(slots.map(e=>box(e).x))].sort((a,b)=>a-b)
        const rows=[...new Set(slots.map(e=>box(e).y))].sort((a,b)=>a-b)
        const side=document.querySelectorAll('#desk aside')[seat]
        if(columns.length!==2||rows.length!==3)bad.push('dimensions')
        for(let row=0;row<2;row++) for(let col=0;col<3;col++){
          const slot=slots.find(e=>box(e).x===columns[seat===0?1-row:row]&&box(e).y===rows[col])
          const card=window.fixture.g.players[seat].field[row][col]
          if(slot?.querySelector('.card-tile')?.dataset.cardInstanceId!==card.instanceId
            ||!side.querySelectorAll('.row')[row*3+col].innerText.includes(card.name)) bad.push(card.name)
        }
      }
      return bad
    })
    assert.deepEqual(result,[],String(width)+' '+JSON.stringify(result))
    console.log('director layout',width,height)
  }
  for(const mask of [0,1,2,3]){
    await page.evaluate(mask=>{
      const {g}=window.fixture
      window.fixture.relics ??= g.players.map(p=>p.relic)
      g.players.forEach((p,i)=>{p.relic=mask & (1<<i) ? window.fixture.relics[i] : null})
    },mask)
    await page.waitForFunction(mask=>Array.from(document.querySelectorAll('#desk aside')).every((side,i)=>
      side.querySelectorAll('.hero .portrait + .relic').length===Number(!!(mask & (1<<i)))),mask,{timeout:2000})
    assert.equal(await page.locator('#desk .relic').count(),Number(!!(mask&1))+Number(!!(mask&2)))
    assert.equal(await page.locator('.director .row').count(),12)
  }
  await page.setViewportSize({width:1280,height:720})
  await page.waitForTimeout(400)
  await page.screenshot({path:path.join(out,'director-live.jpg'),quality:94})
  for(const selector of ['.formation-slot','.portrait','.relic','.weather']){
    await page.locator(selector).first().click()
    await page.waitForSelector('.spot')
    await page.keyboard.press('Escape')
  }
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.players[1].relic=null
    g.players[0].field[0][1].tapped=true
    g.players[0].field[1][1]=null
    g.players[1].field[1][0]={hidden:true,instanceId:'covered',cardId:'',name:'不可公开'}
    g.pendingDefense={attackerPlayer:0,attackerInstanceId:g.players[0].field[0][1].instanceId,
      target:{type:'master'},stage:'DefenseChoice',attackValue:6000}
  })
  await page.waitForSelector('.attack-connection-layer')
  assert.equal(await page.locator('.side-opponent .formation-slot[data-tutorial-row="1"][data-tutorial-slot="0"] .covered-card-back').count(),1)
  assert.equal(await page.locator('.hero .relic').count(),1)
  assert.equal(await page.locator('.row.empty').count(),1)
  assert.equal(await page.locator('.row').count(),12)
  assert.ok(!(await page.locator('#desk').innerText()).includes('不可公开'))
  await page.waitForTimeout(200)
  await page.screenshot({path:path.join(out,'director-attack.jpg'),quality:94})
  await page.evaluate(()=>{window.fixture.g.activeDisaster=null})
  assert.match(await page.locator('.weather').innerText(),/尚未揭示/)
  await page.setViewportSize({width:844,height:390})
  await page.waitForSelector('#desk',{state:'detached'})
  assert.deepEqual(errors,[])
  console.log('Director: 6 wide layouts, 4 relic arrangements, detail, concealed slot, relic, master attack and mobile exit passed')
}finally{await browser?.close();await server.close()}
