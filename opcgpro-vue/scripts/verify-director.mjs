// Run through scripts/verify-l12-director.ps1 so generated artifacts stay in governed storage.
import { verifyCommentary } from './verify-director-commentary.mjs'
import { verifyAir } from './verify-director-air.mjs'
import { verifyBroadcast } from './verify-director-live.mjs'
import { verifyDirectorDraft } from './verify-director-draft.mjs'
import { verifyStudio, verifyRelay, verifyRelaySoak, relayEntry, relayMock } from './verify-director-studio.mjs'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
// Force the director's fallback branches in a modern browser. Invalidating the
// native units catches a missing style transform instead of silently using cqw.
async function verifyLegacySource(page) {
  const result = await page.evaluate(() => {
    const styles = [...document.querySelectorAll('style[data-vite-dev-id*="/game/Director"]')]
    const snapshot = () => [...document.querySelectorAll(
      '#desk,.hero .portrait,.hero .relic,.formation-slot>.card-tile,.card-power,.row .meter'
    )].map(node => {
      const {x,y,width,height} = node.getBoundingClientRect()
      return [x,y,width,height,parseFloat(getComputedStyle(node).fontSize)]
    })
    const freeze = document.createElement('style')
    freeze.textContent = '.director * { animation:none!important; transition:none!important }'
    document.head.append(freeze)
    const normal = snapshot()
    const original = styles.map(style => style.textContent)
    try {
      styles.forEach((style,i) => {
        style.textContent = original[i].replace(/(\d)(cqw|cqh|dvh)\b/g,'$1unsupported')
      })
      const legacy = snapshot()
      const changed = legacy.flatMap((box,i) => box.some((v,j) => Math.abs(v-normal[i][j]) > 1)
        ? [{index:i,normal:normal[i],box}] : [])
      return {basis:getComputedStyle(document.querySelector('.director')).getPropertyValue('--dir-cqw'),changed}
    } finally {
      styles.forEach((style,i) => { style.textContent = original[i] })
      freeze.remove()
    }
  })
  // Restoring the original stylesheet restarts the side-rail entrance animation.
  await page.evaluate(() => Promise.all([...document.querySelectorAll('.director .row')]
    .flatMap(row => row.getAnimations().map(animation => animation.finished))))
  assert.ok(result.basis, 'legacy OBS branch did not activate')
  assert.deepEqual(result.changed, [], 'OBS geometry differs from native layout')
}

const root = path.resolve(import.meta.dirname, '..')
const { L12_QA_OUT: out, L12_VITE_CACHE_DIR: cache } = process.env
assert.ok(process.env.L12_DIRECTOR_GUARDED === '1' && [out,cache].every(p => p && path.isAbsolute(p)))
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const source = fs.readFileSync(path.join(root, 'scripts/verify-batch253-visual.mjs'), 'utf8')
const fixture = source.split('const entry = `')[1].split('const isPicker=')[0]
assert.ok(fixture.includes('l12State.game'))
const entry = fixture + `
import { directorTournament } from '/src/l12/game/directorMode.ts'
import { authState } from '/src/l12/platform.ts'
import { audioPreferences } from '/src/l12/audioPreferences.ts'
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
 p.hand=(i?['0203','0207','0206','0204','0202']:['0103','0106','0105','0102','0107','0104','0101','0103']).map((key,j)=>({...sample(key),instanceId:'h'+i+'-'+j}))
 p.handCount=p.hand.length
 p.field=(i?[['0207','0203','0206'],['0202','0204','0201']]:[['0106','0103','0107'],['0101','0102','0105']]).map(r=>r.map(sample))
}
if(params.has('demo')) for(const player of g.players) {
 const source=player.field.flat()
 player.hand=Array.from({length:13},(_,i)=>({...source[(i+1)%6],instanceId:'demo-'+player.playerIndex+'-'+i}))
 player.handCount=player.hand.length
 player.field[0][1]=null
}
// Public declaration fixtures follow the engine's first-card source and grouped log fields.
const tactic=card(catalog.find(c=>c.cardType==='tactic' && c.id.startsWith('S01-01') && !c.isCounterTactic),'spell-1')
const counter=card(catalog.find(c=>c.cardType==='tactic' && c.isCounterTactic) || catalog.find(c=>c.cardType==='tactic' && c.id.startsWith('S01-02')),'spell-2')
function cue(name) {
 const put=(type,side,source,attrs={})=>g.recentEvents.push({sequence:++g.revision,type,playerIndex:side,
   cards:[{...source}],text:source.name,...attrs})
 const left=g.players[0],right=g.players[1]
 switch(name) {
   case 'tactic':
     put('play',0,tactic,{playerLogGroupId:'play-1'})
     put('effect-activation',0,tactic,{playerLogGroupId:'play-1',effectResultStatus:'declared',effectText:tactic.effectText})
     break
   case 'counter': put('effect-response',1,{...counter,isCounterTactic:true},{effectResultStatus:'declared'});break
   case 'ability': put('effect-activation',0,left.field[1][1],{playerLogTiming:'active',effectResultStatus:'declared'});break
   case 'relic': put('effect-activation',1,right.relic,{effectResultStatus:'declared'});break
   case 'weather':
     put('disaster',0,g.activeDisaster)
     put('effect-trigger',undefined,g.activeDisaster,{effectText:g.activeDisaster.effectText})
     break
   case 'skip':
     put('effect-activation',1,right.relic,{effectResultStatus:'failed'})
     put('effect-result',0,tactic)
     put('draw',1,counter)
     put('counter-set',1,counter)
     put('effect-response',1,{...counter,hidden:true})
     put('play',1,{...counter,instanceId:right.hand[0].instanceId})
     break
   case 'instant': put('attack',0,left.field[0][0],{cards:[left.field[0][0],right.field[0][0]]});break
   case 'damage':right.master.hp--;put('damage',0,left.field[0][0],{text:'主宰受到 1 点伤害'});break
 }
}
window.fixture={directorTournament,cue,g,sample, directorViewport, platformState, authState, audioPreferences, l12State}
${relayEntry}
const app=createApp({setup(){window.fixture.access=useDirectorAccess();return ()=>h(relay?Relay:GamePage)}})
app.use(createRouter({history:createMemoryHistory(), routes:[]}))
app.mount('#app')
`
const server = await createServer({ root, configLoader:'runner', cacheDir:cache,
  server:{host:'127.0.0.1',port:process.argv.includes('--commentary')?Number(process.env.L12_CAST_PORT||0):0,strictPort:true,hmr:false},
  optimizeDeps:{noDiscovery:true,include:['vue','vue-router','zustand/vanilla']},
  plugins:[relayMock,{name:'director-local',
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
  page.context().setDefaultTimeout(10000)
  const errors=[]
  page.on('pageerror', e=>{errors.push(e.message); console.error(e.message)})
  await page.routeWebSocket(/.*/, s=>s.close())
  const route=r=>{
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
  }
  await page.context().route('**/*',route)
  if(process.argv.includes('--commentary')) await verifyCommentary(page,origin,out)
  else if(!process.argv.includes('--air-only')) {
    await verifyBroadcast(page,origin,out,route)
    if(!process.argv.includes('--combat-only') && !process.argv.includes('--live-only')) await verifyDirector()
  }
  if(!process.argv.includes('--commentary') && !process.argv.includes('--combat-only') && !process.argv.includes('--live-only')) await verifyAir(browser,origin,out,route)
  assert.deepEqual(errors,[])
  async function verifyDirector(){
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
  page.setDefaultTimeout(9000)
  await page.waitForSelector('.director .tools')
  assert.deepEqual(await page.evaluate(()=>{
    const {access,authState,platformState}=window.fixture
    const match={status:'running',canSpectate:true,playerAAccountId:'a',playerBAccountId:'b'}
    const table={organizerAccountId:'host',visibility:'public'}
    const results=[]
    for(const [id,role,verified,status,disabled,directorGranted,deleted] of [
      ['ref','player',true,'pending'],['host','player',true],['other','admin',true],
      ['a','admin',true],['host','player',false],['visitor','player',true,'approved'],
      ['visitor','player',true,'none'],['visitor','player',true,'approved',true],
      ['b','player',true,'approved',false,true],['visitor','player',false,'approved',false,true],
      ['visitor','player',true,'none',false,true],['host','player',true,'approved',false,true],
      ['visitor','player',true,'none',true,true],['visitor','admin',true,'none',false,true,true],
    ]){
      platformState.account={id,role,tournamentEligibilityStatus:status,disabled,directorGranted,deleted}
      authState.verified=verified
      results.push([access.canDirect(table,match),access.canDirect({...table,visibility:'code'},match),
        access.canDirectPublic('ranked'),access.canDirectPublic('friendly'),access.canDirectPublic('casual'),
        access.canDirect(table,{...match,canSpectate:false}),access.canDirect(table,{...match,status:'completed'})])
    }
    return results
  }),[
    [false,false,false,false,false,false,false],[true,true,false,false,false,false,false],
    [true,true,true,true,true,false,false],[false,false,true,true,true,false,false],
    [false,false,false,false,false,false,false],[false,false,false,false,false,false,false],
    [false,false,false,false,false,false,false],[false,false,false,false,false,false,false],
    [false,false,true,true,true,false,false],[false,false,false,false,false,false,false],
    [true,false,true,true,true,false,false],[true,true,true,true,true,false,false],
    [false,false,false,false,false,false,false],[false,false,false,false,false,false,false],
  ])
  // Inspect the actual start frame, including which side of the 16:9 crop the card crosses.
  async function entersFrom(selector,edge) {
    const ok=await page.locator(selector).first().evaluate((el,edge)=>{
      const desk=document.querySelector('#desk').getBoundingClientRect()
      const animation=el.getAnimations().find(a=>/row-in|panel-in|spot-in/.test(a.animationName))
      if(!animation)return 'missing animation on '+el.className
      const time=animation.currentTime
      animation.currentTime=0
      const start=el.getBoundingClientRect()
      animation.currentTime=time
      const outside=edge==='left'?start.right<=desk.left+1:edge==='right'?start.left>=desk.right-1:start.bottom<=desk.top+1
      return outside || [edge,el.className,start.toJSON()]
    },edge)
    assert.equal(ok,true,JSON.stringify(ok))
  }
  async function checkRest(target,side,slot,rested) {
    const mat=side?'opponent':'my'
    const tile=target.locator('.side-'+mat+' .formation-slot[data-tutorial-row="0"][data-tutorial-slot="'+slot+'"] > .card-tile')
    const row=target.locator(side?'aside.r .row':'aside:not(.r) .row').nth(slot)
    assert.equal(await row.locator('.unit-name small').innerText(),rested?'休整':'活跃')
    assert.equal(await tile.evaluate(e=>e.classList.contains('tapped')),rested)
    const box=await tile.boundingBox()
    assert.ok(box && (rested?box.width>box.height:box.width<box.height))
    assert.ok(await tile.isVisible())
  }
  // A single 16:9 capture rectangle must survive F, including fractional CSS pixels.
  async function checkFrame(width,height,clean){
    const frame=await page.locator('#desk').boundingBox()
    const w=Math.min(width,height*16/9), h=w*9/16
    for(const [key,value] of Object.entries({x:(width-w)/2,y:(height-h)/2,width:w,height:h})){
      assert.ok(Math.abs(frame[key]-value)<0.1,JSON.stringify({width,height,clean,frame,key,value}))
    }
    assert.equal(await page.locator('#desk .tools').count(),clean?0:1)
    assert.deepEqual(await page.evaluate(()=>{
      const desk=document.querySelector('#desk').getBoundingClientRect()
      const invalid=[]
      for(const e of document.querySelectorAll('#desk .tools, .tools button, #desk .log, #desk .weather, #desk .row, #desk .spot')){
        const r=e.getBoundingClientRect()
        if(r.left<desk.left-1||r.right>desk.right+1||r.top<desk.top-1||r.bottom>desk.bottom+1||
          e.scrollHeight>e.clientHeight+1||e.scrollWidth>e.clientWidth+1)invalid.push([e.className,r.toJSON(),e.clientWidth,e.scrollWidth,e.clientHeight,e.scrollHeight,e.innerText.slice(0,30)])
      }
      const tools=document.querySelector('#desk .tools')
      if(tools && tools.getBoundingClientRect().top<document.querySelector('#desk .log').getBoundingClientRect().bottom-0.1)
        invalid.push('overlap')
      return invalid
    }),[])
    return page.locator('#desk .formation-slot, #desk .portrait, #desk .weather').evaluateAll(nodes=>
      nodes.map(e=>e.getBoundingClientRect().toJSON()))
  }
  const brand=page.locator('#desk .score img')
  await brand.evaluate(img=>img.decode())
  await page.waitForTimeout(370)
  assert.equal(await brand.evaluate(img=>new URL(img.currentSrc).pathname),'/favicon.png')
  await checkFrame(1280,720,false)
  await verifyDirectorDraft(page,out)
  await verifyStudio(page,out)
  await page.keyboard.press('f')
  assert.equal(await page.locator('.tools,.commander-zone,.resource-zone,.l12-hand,.mat-piles').count(),0)
  assert.deepEqual(await page.evaluate(()=>[[1280,720,'auto'],[1280,720,'on'],[844,390,'off'],[1024,768,'off'],[1920,1080,'off'],[720,1280,'off']].map(v=>window.fixture.directorViewport(...v))),[true,false,false,false,true,false])
  for(const [width,height] of [[1280,720],[1366,768],[1600,900],[1920,1080],[1920,1200],[2560,1080],[1537,875]]){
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
      const sides=[...document.querySelectorAll('#desk aside')]
      const center=box(document.querySelector('#desk')).left+box(document.querySelector('#desk')).right
      for(const selector of ['.portrait','.relic','.life','.row .meter','.row .pos','.row .l12-card-image']){
        const opposite=sides[1].querySelectorAll(selector)
        sides[0].querySelectorAll(selector).forEach((e,i)=>{
          const a=box(e), b=box(opposite[i])
          if(Math.abs(a.left+b.right-center)>1||Math.abs(a.top-b.top)>1)bad.push('mirror '+selector)
        })
      }
      for(const row of document.querySelectorAll('#desk .row')){
        const bar=box(row.querySelector('.meter')), portrait=box(row.querySelector('.l12-card-image'))
        if(bar.top<box(row.querySelector('.unit-name')).bottom||bar.bottom>box(row).bottom||
          (bar.left<portrait.right && bar.right>portrait.left))bad.push('meter overlap')
      }
      for(const e of document.querySelectorAll('#desk .meter')){
        if(e.scrollWidth>e.clientWidth+1||e.scrollHeight>e.clientHeight+1)bad.push('meter text')
      }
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
    const layout=await checkFrame(width,height,true)
    assert.ok(await page.evaluate(()=>{
      const frame=document.querySelector('#desk').getBoundingClientRect()
      const piles=[...document.querySelectorAll('.flight-anchor')]
      return piles.length===6 && piles.every(n=>{
        const r=n.getBoundingClientRect()
        const x=(r.x+r.width/2-frame.x)/frame.width, y=(r.y+r.height/2-frame.y)/frame.height
        const left=n.dataset.directorOwner==='0'?x:1-x
        const zone=n.dataset.directorAnchor
        return Math.abs(r.width/r.height-5/7)<.002 && Math.abs(left-(zone==='graveyard'?.29:.2))<.002 &&
          Math.abs(y-({hand:.74,library:.46,graveyard:1.01})[zone])<.002
      })
    }),'mirrored virtual zone positions')
    if(width===2560) await page.screenshot({path:path.join(out,'ultrawide.jpg'),quality:93})
    await page.keyboard.press('f')
    assert.deepEqual(await checkFrame(width,height,false),layout)
    if(width===1920 && height===1200) await page.screenshot({path:path.join(out,'controls.jpg'),quality:93})
    await page.getByRole('button',{name:'净画面 F'}).click()
    assert.deepEqual(await checkFrame(width,height,true),layout)
    if ([1280,1920,2560].includes(width)) await verifyLegacySource(page)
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
    await entersFrom('.spot',selector==='.weather'?'top':'left')
    await page.waitForTimeout(350)
    await page.locator('.spot img').evaluate(img=>img.decode())
    if(selector==='.weather') await page.screenshot({path:path.join(out,'disaster.jpg'),quality:93})
    await checkFrame(1280,720,true)
    await page.keyboard.press('Escape')
    await page.waitForSelector('.spot',{state:'detached'})
  }
  // Simulate authorized, live updates. The two hands must never appear on their own.
  const overlay=page.locator('.hand-panel:not(.reveal-leave-active)')
  assert.equal(await overlay.count(),0)
  assert.equal(await page.locator('.row .meter').count(),12)
  const play=async (target,side)=>target.evaluate(side=>{
    const {g}=window.fixture
    const player=g.players[side]
    const played=player.hand.shift()
    player.handCount=player.hand.length
    player.field[0][1]=played
    g.activePlayer=side
    g.revision++
    g.recentEvents=[...g.recentEvents,{sequence:g.revision,type:'play',originZone:'hand',playerIndex:side,
      cards:[played],text:player.name+' 打出 '+played.name}]
    return played.name
  },side)
  await page.evaluate(()=>document.activeElement?.blur())
  async function checkSource(side) {
    const cut=page.locator('.cut:not(.reveal-leave-active)')
    assert.equal(await cut.count(),1)
    const actual=await cut.evaluate(panel=>{
      const rail=panel.closest('aside')
      const style=getComputedStyle(panel)
      return [Number(rail.dataset.playerIndex),panel.querySelector('.caption span').textContent,
        style.getPropertyValue('--c')===getComputedStyle(rail).getPropertyValue('--c'),
        style.getPropertyValue('--bg')===getComputedStyle(rail).getPropertyValue('--bg')]
    })
    assert.deepEqual(actual,[side,side?'长河':'北辰',true,true])
  }
  const a=await play(page,0)
  await page.waitForSelector('aside:not(.r) .cut')
  await entersFrom('aside:not(.r) :nth-child(2 of .row:not(.roster-leave-active))','left')
  await entersFrom('aside:not(.r) .cut','left')
  await page.waitForTimeout(1150)
  assert.equal(await page.locator('aside:not(.r) .cut .strip strong').innerText(),a)
  assert.equal(await page.locator('aside.r .cut').count(),0)
  await checkSource(0)
  assert.equal(await overlay.count(),0)
  await page.screenshot({path:path.join(out,'cut.jpg'),quality:94})
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.players[0].field[0][1].troops=2000
    g.players[1].field[1][1].troops=10000
  })
  await page.waitForSelector('aside.r .row .meter.boosted')
  await page.waitForSelector('aside:not(.r) .row .meter.weakened')
  const meter=page.locator('aside:not(.r) .row .meter.weakened i').first()
  await page.waitForTimeout(450)
  assert.ok(await meter.evaluate(e=>e.getBoundingClientRect().width<e.parentElement.getBoundingClientRect().width*.6))
  await page.waitForSelector('.cut',{state:'detached'})
  await page.screenshot({path:path.join(out,'strength.jpg'),quality:95})
  const bar=page.locator('aside.r .row').nth(4).locator('.meter')
  async function checkStrength(current,base,reverse=true){
    const side=reverse?bar:page.locator('aside:not(.r) .row').nth(1).locator('.meter')
    await page.evaluate(([current,base,reverse])=>{
      const unit=window.fixture.g.players[+reverse].field[+reverse][1]
      Object.assign(unit,{troops:current,displayBaseTroops:base})
    },[current,base,reverse])
    await page.waitForTimeout(410)
    const actual=await side.evaluate(e=>{
      const outer=e.getBoundingClientRect(), extra=e.querySelector('.extra').getBoundingClientRect()
      return {text:e.querySelector('strong').textContent,bonus:e.querySelector('.delta')?.textContent,
        ratio:extra.width/e.clientWidth,edge:Math.min(Math.abs(extra.left-outer.left),Math.abs(extra.right-outer.right)),
        overflow:e.scrollWidth>e.clientWidth+1||e.scrollHeight>e.clientHeight+1,
        boosted:e.classList.contains('boosted'),weakened:e.classList.contains('weakened')}
    })
    assert.equal(actual.overflow,false)
    assert.equal(actual.boosted,current>base)
    assert.equal(actual.weakened,current<base)
    assert.equal(actual.text.split(' ')[0],String(current))
    if(current>base && current<1000000)assert.equal(actual.bonus,'+'+(current-base))
    assert.ok(actual.edge<2 && Math.abs(actual.ratio-(current>base?(current-base)/current:0))<.01)
  }
  for(const value of [10000,6500,3000,1500,0])await checkStrength(value,3000)
  await checkStrength(9000,9000)
  await checkStrength(5000,0)
  await checkStrength(2147483647,3000)
  await checkStrength(10000,3000)
  await checkStrength(12000,6000,false)
  await checkStrength(2000,6000,false)
  const b=await play(page,1)
  await page.waitForSelector('aside.r .cut')
  await entersFrom('aside.r :nth-child(2 of .row:not(.roster-leave-active))','right')
  await entersFrom('aside.r .cut','right')
  await page.waitForTimeout(650)
  assert.equal(await page.locator('aside.r .cut .strip strong').innerText(),b)
  await checkSource(1)
  await page.screenshot({path:path.join(out,'cut-right.jpg'),quality:94})
  await page.keyboard.press('Shift+1')
  await page.keyboard.press('Shift+2')
  await entersFrom('aside:not(.r) .hand-panel','left')
  await entersFrom('aside.r .hand-panel','right')
  await page.waitForTimeout(650)
  assert.equal(await overlay.count(),2)
  assert.equal(await page.locator('.cut').count(),0)
  assert.deepEqual(await overlay.evaluateAll(nodes=>nodes.filter(e=>{
    const r=e.getBoundingClientRect(), rail=e.parentElement.getBoundingClientRect()
    return Math.abs(r.top-rail.top)>1||Math.abs(r.bottom-rail.bottom)>1||e.scrollHeight>e.clientHeight+1
  }).map(e=>e.className)),[])
  await page.screenshot({path:path.join(out,'hands.jpg'),quality:94})
  for (const count of [1,4,6,7,12,15]) {
    await page.evaluate(count=>{
      for(const player of window.fixture.g.players){
        const source=player.field.flat().filter(Boolean)
        player.hand=Array.from({length:count},(_,i)=>({...source[i%source.length],instanceId:'hand-'+player.playerIndex+'-'+i}))
        player.handCount=count
      }
    },count)
    // A change in either visible hand revokes that side's previous take.
    await page.waitForSelector('.hand-panel',{state:'detached'})
    assert.equal(await page.locator('.spread button').count(),0)
    await page.keyboard.press('Shift+1')
    await page.keyboard.press('Shift+2')
    await page.waitForTimeout(600)
    assert.equal(await page.locator('.spread button').count(),2*count)
    assert.deepEqual(await page.locator('.spread').evaluateAll(nodes=>nodes.flatMap(e=>{
      const r=e.getBoundingClientRect(), bad=[]
      for(const b of e.querySelectorAll('button')){
        const rect=b.getBoundingClientRect()
        const hit=document.elementFromPoint(rect.left+5,rect.top+rect.height*.4)
        if(rect.width<81.5||rect.height<114||rect.left<r.left-1||rect.right>r.right+1||
          rect.top<r.top-1||rect.bottom>r.bottom+1||!b.contains(hit)||b.innerText.trim()) bad.push([rect.toJSON(),b.innerText])
      }
      return bad
    })),[])
    if(count===12)await page.screenshot({path:path.join(out,'hands-12.jpg'),quality:96})
  }
  await page.locator('aside:not(.r) .spread button').last().click()
  assert.equal(await page.locator('.hand-panel .large').count(),1)
  await page.locator('.hand-panel .large').click()
  assert.equal(await page.locator('.spread button').count(),30)
  await page.evaluate(()=>{window.fixture.g.players[1].hand[0].hidden=true})
  await page.waitForSelector('aside.r .hand-panel',{state:'detached'})
  assert.equal(await page.locator('aside:not(.r) .hand-panel .spread button').count(),15)
  await page.keyboard.press('Escape')
  assert.equal(await overlay.count(),0)
  await page.keyboard.press('Shift+1')
  await page.keyboard.press('f')
  assert.equal(await overlay.count(),0)
  await page.keyboard.press('f')
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.recentEvents.push({sequence:++g.revision,type:'enter',playerIndex:0,cards:[{...g.players[0].field[0][1],hidden:true}]})
  })
  await page.waitForTimeout(120)
  assert.equal(await page.locator('.cut').count(),0)
  await page.evaluate(()=>{window.fixture.audioPreferences.animation='off'})
  await play(page,0)
  await page.waitForTimeout(120)
  assert.equal(await page.locator('.cut').count(),0)
  await page.evaluate(()=>{window.fixture.audioPreferences.animation='standard'})
  await page.keyboard.press('Shift+2')
  await page.evaluate(()=>{window.fixture.l12State.status='offline'})
  await page.waitForSelector('#desk',{state:'detached'})
  await page.evaluate(()=>{window.fixture.l12State.status='online'})
  await page.waitForSelector('#desk')
  assert.equal(await page.locator('.cut,.hand-panel').count(),0)
  const sendCue=(target,name)=>target.evaluate(name=>window.fixture.cue(name),name)
  await sendCue(page,'skip')
  await page.waitForTimeout(360)
  assert.equal(await page.locator('.cut,.storm').count(),0)
  await sendCue(page,'ability')
  await page.waitForSelector('aside:not(.r) .cut')
  assert.equal(await page.locator('.row.hot').count(),1)
  assert.equal(await page.locator('.cut .caption b').innerText(),'军团效果')
  await checkSource(0)
  await sendCue(page,'tactic')
  await page.waitForTimeout(460)
  assert.equal(await page.locator('.cut .caption b').innerText(),'主动战术')
  await checkSource(0)
  assert.equal(await page.locator('.cut .strip b').count(),0)
  await sendCue(page,'counter')
  await page.waitForTimeout(460)
  assert.equal(await page.locator('aside.r .cut .caption b').innerText(),'反击战术')
  await checkSource(1)
  await page.screenshot({path:path.join(out,'counter.jpg'),quality:94})
  await sendCue(page,'weather')
  await page.waitForTimeout(420)
  assert.equal(await page.locator('.cut').count(),0)
  assert.equal(await page.locator('.storm').count(),1)
  await page.keyboard.press('Escape')
  await page.waitForTimeout(370)
  await sendCue(page,'relic')
  await page.waitForSelector('aside.r .relic.lit')
  assert.equal(await page.locator('.cut .caption b').innerText(),'圣物效果')
  await checkSource(1)
  console.log('Director: own rail, edge and palette for both deployments, ability, tactic, counter and relic passed')
  await sendCue(page,'instant')
  await page.waitForTimeout(380)
  assert.equal(await page.locator('.dueling .row.hot').count(),2)
  assert.equal(await page.locator('.cut').count(),0)
  await page.keyboard.press('Shift+1')
  await sendCue(page,'weather')
  await sendCue(page,'tactic')
  await page.waitForTimeout(380)
  assert.equal(await page.locator('.cut,.storm').count(),0)
  assert.equal(await page.locator('.hand-panel').count(),1)
  await page.keyboard.press('Escape')
  await page.waitForTimeout(380)
  assert.equal(await page.locator('.cut,.storm,.hand-panel').count(),0)
  await sendCue(page,'damage')
  await page.waitForSelector('aside.r .portrait .hit')
  await page.waitForTimeout(870)
  assert.equal(await page.locator('.hit').count(),0)
  await page.evaluate(()=>{window.fixture.audioPreferences.animation='fast'})
  await sendCue(page,'tactic')
  await sendCue(page,'relic')
  await page.waitForTimeout(400)
  assert.equal(await page.locator('.cut .caption b').innerText(),'主动战术')
  await page.locator('.cut').click()
  await page.waitForTimeout(410)
  assert.equal(await page.locator('.cut .caption b').innerText(),'圣物效果')
  await page.locator('.cut').click()
  await page.waitForTimeout(310)
  assert.equal(await page.locator('.cut').count(),0)
  await page.evaluate(()=>{window.fixture.audioPreferences.animation='standard';document.activeElement?.blur()})
  await page.keyboard.press('Space')
  await sendCue(page,'ability')
  await page.waitForTimeout(370)
  assert.equal(await page.locator('.cut').count(),0)
  await page.keyboard.press('Space')
  await page.waitForTimeout(380)
  assert.equal(await page.locator('.cut').count(),0)
  console.log('Director: declaration priority, duplicate grouping, attack, master damage, concealment and manual override passed')
  console.log('Director: both cuts, meter, hand overlays up to 15 per side, concealed and motion-off events, reconnect passed')
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.players[1].relic=null
    g.players[0].field[0][1].tapped=true
    g.players[0].field[1][1]=null
    g.players[1].field[1][0]={hidden:true,instanceId:'covered',cardId:'',name:'不可公开'}
    g.pendingDefense={attackerPlayer:0,attackerInstanceId:g.players[0].field[0][1].instanceId,
      target:{type:'master'},stage:'DefenseChoice',attackValue:g.players[0].field[0][1].troops}
  })
  await page.waitForSelector('.attack-connection-layer')
  assert.equal(await page.locator('.side-opponent .formation-slot[data-tutorial-row="1"][data-tutorial-slot="0"] .covered-card-back').count(),1)
  assert.equal(await page.locator('.hero .relic').count(),1)
  await page.waitForSelector('.roster-leave-active')
  assert.ok(await page.locator('.roster-leave-active picture').evaluateAll(list=>list.length>0 && list.every(n=>n.style.backgroundImage.includes('url('))))
  assert.equal(await page.locator('.roster .row:not(.roster-leave-active)').count(),12)
  await page.waitForSelector('.roster-leave-active',{state:'detached'})
  assert.equal(await page.locator('.row.empty').count(),1)
  assert.equal(await page.locator('.row').count(),12)
  assert.ok(!(await page.locator('#desk').innerText()).includes('不可公开'))
  await page.waitForTimeout(200)
  await page.screenshot({path:path.join(out,'director-attack.jpg'),quality:94})
  const arrow=page.locator('.attack-connection-core')
  const pathBefore=await arrow.getAttribute('d')
  assert.ok(pathBefore)
  await page.keyboard.press('f')
  await checkFrame(1280,720,false)
  assert.equal(await arrow.getAttribute('d'),pathBefore)
  await page.keyboard.press('f')
  await checkFrame(1280,720,true)
  assert.equal(await arrow.getAttribute('d'),pathBefore)
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.pendingDefense=null
    g.revision++
    g.activeDisaster=null
  })
  await page.waitForSelector('.attack-connection-layer',{state:'detached'})
  await page.waitForTimeout(700)
  await checkRest(page,0,1,true)
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.players[0].field[0][1].tapped=false
    g.revision++
  })
  await page.waitForTimeout(800)
  await checkRest(page,0,1,false)
  console.log('Director: off-screen entries, settled attack and reset passed')
  assert.match(await page.locator('.weather').innerText(),/尚未揭示/)
  await page.setViewportSize({width:844,height:390})
  await page.waitForSelector('#desk',{state:'detached'})
  await page.setViewportSize({width:1280,height:720})
  await verifyRelay(page,origin,out)
  await verifyRelaySoak(page,origin,out)
  assert.deepEqual(errors,[])
  if(process.env.L12_DIRECTOR_DEMO==='1') await recordDemo(browser,origin,route)
  async function recordDemo(browser,origin,route) {
    const size={width:1280,height:720}
    const demo=await browser.newPage({viewport:size,serviceWorkers:'block',recordVideo:{dir:out,size}})
    const video=demo.video()
    const failures=[]
    demo.on('pageerror',e=>failures.push(e.message))
    await demo.routeWebSocket(/.*/,s=>s.close())
    await demo.route('**/*',route)
    await demo.goto(origin+'/director-test?spectator=1&morale=6&active=3&demo')
    await demo.waitForSelector('#desk .tools')
    await demo.keyboard.press('f')
    await demo.evaluate(()=>{window.fixture.g.phase='DisasterPreparation'})
    await demo.waitForTimeout(60)
    await demo.evaluate(()=>{window.fixture.g.phase='Mulligan'})
    await demo.waitForSelector('.slate h1')
    await demo.waitForTimeout(3300)
    await demo.evaluate(()=>{window.fixture.g.phase='Main'})
    await demo.waitForTimeout(1300)
    for(const side of [0,1]){
      await play(demo,side)
      await demo.waitForSelector(side===0?'aside:not(.r) .cut':'aside.r .cut')
      await demo.waitForTimeout(1350)
      if(side===0) await demo.screenshot({path:path.join(out,'entry.jpg'),quality:95})
      await demo.waitForSelector('.cut',{state:'detached'})
    }
    for(const [name,file] of [['ability','ability'],['relic','relic'],['tactic','tactic'],['weather','storm']]){
      await sendCue(demo,name)
      await demo.waitForSelector(name==='weather'?'.storm':'.cut',{timeout:3500})
      await demo.waitForTimeout(950)
      await demo.screenshot({path:path.join(out,file+'.jpg'),quality:95})
      if(name!=='weather') {
        const result=await demo.locator('.cut .large').evaluate(box=>{
          const rect=box.querySelector('picture').getBoundingClientRect()
          return {clipped:!!box.querySelector('p')||box.scrollHeight>box.clientHeight+1,
            distorted:Math.abs(rect.width/rect.height-5/7)>.02}
        })
        assert.deepEqual(result,{clipped:false,distorted:false},name)
      }
      await demo.waitForTimeout(1550)
      await demo.keyboard.press('Escape')
      await demo.waitForTimeout(480)
    }
    // Mirror the public attack fact and authoritative state. Ending defense does not untap the attacker.
    await checkRest(demo,0,0,false)
    await demo.evaluate(()=>{
      const {g}=window.fixture
      const attacker=g.players[0].field[0][0],defender=g.players[1].field[0][0]
      g.activePlayer=0
      g.round++
      g.phase='Defense'
      attacker.tapped=true
      g.pendingDefense={attackerPlayer:0,attackerInstanceId:attacker.instanceId,
        target:{type:'legion',instanceId:defender.instanceId},stage:'DefenseChoice',attackValue:attacker.troops}
      g.recentEvents.push({sequence:++g.revision,type:'attack',playerIndex:0,cards:[{...attacker},{...defender}],
        text:attacker.name+' 进攻 '+defender.name,
        playerCardStateTransition:{instanceId:attacker.instanceId,fromTapped:false,toTapped:true}})
    })
    await demo.waitForSelector('.attack-connection-layer',{timeout:4000})
    await demo.waitForTimeout(1550)
    await checkRest(demo,0,0,true)
    await demo.screenshot({path:path.join(out,'attack-live.jpg'),quality:95})
    await demo.evaluate(()=>{
      const {g}=window.fixture
      const attacker=g.players[0].field[0][0],defender=g.players[1].field[0][0]
      g.pendingDefense=null
      g.phase='Main'
      const before=attacker.troops
      attacker.troops-=defender.troops
      g.players[1].field[0][0]=null
      g.players[1].graveyardCount=(g.players[1].graveyardCount??g.players[1].graveyard.length)+1
      g.recentEvents.push({sequence:++g.revision,type:'combat',text:attacker.name+'　兵力 '+before+' → '+attacker.troops+'　休整'})
    })
    await demo.waitForSelector('.attack-connection-layer',{state:'detached',timeout:4000})
    await demo.waitForTimeout(1150)
    await checkRest(demo,0,0,true)
    await demo.screenshot({path:path.join(out,'attack-rest.jpg'),quality:96})
    await demo.evaluate(()=>{
      const {g}=window.fixture
      g.players[1].field[1][1].troops=10000
      g.recentEvents.push({sequence:++g.revision,type:'effect',text:g.players[1].field[1][1].name+'　兵力强化'})
    })
    await sendCue(demo,'damage')
    await demo.waitForTimeout(1200)
    await demo.evaluate(()=>{window.fixture.g.players[1].field[1][1].troops=5500})
    await demo.waitForTimeout(1100)
    await demo.keyboard.press('Shift+1')
    await demo.waitForTimeout(1050)
    await demo.keyboard.press('Shift+2')
    await demo.waitForTimeout(2150)
    assert.equal(await demo.locator('.hand-panel .spread button').count(),24)
    await demo.keyboard.press('Escape')
    await demo.waitForTimeout(1350)
    await demo.evaluate(()=>Object.assign(window.fixture.g,{phase:'GameOver',winner:0,winnerReason:'主宰血量归零',battleDurationSeconds:755,
      battleReport:[{round:8,sides:[{played:9,masterDamage:8,legionDamage:17000},{played:6,masterDamage:3,legionDamage:12000}]}]}))
    await demo.waitForSelector('.slate .metrics')
    await demo.waitForTimeout(3000)
    await demo.close()
    await video.saveAs(path.join(out,'director-demo.webm'))
    await video.delete()
    assert.deepEqual(failures,[])
  }
  console.log('Director: 7 fixed 16:9 layouts with and without controls, 4 relic arrangements, detail, concealed slot, relic, master attack and mobile exit passed')
  }
}finally{await browser?.close();await server.close()}
