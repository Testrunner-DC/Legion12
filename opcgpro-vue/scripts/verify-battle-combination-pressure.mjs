// Start preview-l12-battle-layout.mjs. Run with the loopback URL and one suite per fresh OUT directory.
import { createRequire } from 'node:module'
import { existsSync,writeFileSync } from 'node:fs'
import path from 'node:path'
import assert from 'node:assert/strict'
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = new URL(process.argv[2] || process.env.URL || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(base.hostname,'127.0.0.1')
const art = process.env.L12_CARD_ASSET_ROOT, out=process.env.OUT
assert(art && existsSync(path.join(art,'card-assets.manifest.json')) && out)
const suite = process.argv[3] || 'density'
assert(['density','subsets','permutations','trials','burst'].includes(suite))
const browser = await chromium.launch({ channel:'msedge', headless:true })
const errors=[]
async function open([width,height,mode='auto'],query=''){
 const mobile=width<1000
 const page=await browser.newPage({ viewport:{width,height},isMobile:mobile,hasTouch:mobile })
 page.setDefaultTimeout(4000)
 page.on('pageerror',e=>errors.push({width,height,reason:e.message}))
 page.on('crash',()=>errors.push({width,height,reason:'page crashed'}))
 await page.addInitScript(mode=>localStorage.setItem('l12-battle-orientation-v1',mode),mode)
 await page.route('**/*', r=>{
  const u=new URL(r.request().url())
  if(/^\/card-assets\/(?:card-assets\.manifest\.json|cards\/[\w.\-\/]+)$/.test(u.pathname)){
    const file=path.join(art,u.pathname.slice(13))
    if(existsSync(file))return r.fulfill({path:file})
  }
  return u.origin===base.origin&&!u.pathname.startsWith('/api/')?r.continue():r.abort()
 })
 await page.goto(base+'?canvas=1&field=full&hand=20&morale=8&active=5&myTrials=2&trials=2&markers=5&piles=20&'+(mobile?'mobile=1&':'')+query,{ waitUntil:'domcontentloaded' })
 await page.locator('.formation-slot').first().waitFor()
 await page.waitForTimeout(320)
 return page
}
const settle=page=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r()))))
// Only local, synthetic recipient views. Wait for a fresh rendered layout after
// every revision, including the empty ends of the ranges.
const devices=[[320,480],[480,270],[568,320],[390,844],[768,1024],[390,844,'landscape'],[844,390],[1280,720],[1600,900]]
async function drive(page,short) {
 return page.evaluate(async short=>{
   const g=window.__l12State.game
   const cards=JSON.parse(JSON.stringify(g.players))
   const profiles=[],failures={},axes=[[0,1,8,20],[0,8,9,12,14,18],[0,1,2],[0,1,3,5,'track'],[0,1],[0,1]]
   const rows=axes.reduce((rows,values)=>rows.flatMap(r=>values.map(v=>[...r,v])),[[]])
   const loaded=performance.now()
   let prior=performance.now()
   const list=s=>Array.from(document.querySelectorAll(s))
   const key=e=>String(e?.className||e?.tagName||'missing').slice(0,50)
   const probe=(el,code,fail)=>{
     const b=el.getBoundingClientRect()
     if(!b.width||!b.height||b.left< -1||b.top< -1||b.bottom>innerHeight+1||b.right>innerWidth+1) {fail(code+' bounds');return}
     for(const [u,v] of [[.5,.5],[.15,.15],[.85,.15],[.15,.85],[.85,.85]]){
       const front=document.elementFromPoint(b.x+u*b.width,b.y+v*b.height)
       if(!el.contains(front)){fail(code+' blocked by '+key(front));break}
     }
   }
   for(const row of rows){
     const [hand,mana,trial,stack,primary,tap]=row
     const failed=new Set(),fail=k=>failed.add(k)
     for(const [i,p] of g.players.entries()){
       const c=cards[i],extra=stack==='track'?5:stack
       p.hand=c.hand.slice(0,hand)
       p.handCount=hand
       p.morale=Array.from({length:Math.min(12,mana)},(_,j)=>({...c.morale[0],instanceId:'r'+i+'-'+j,isGodPower:j===1,resourceType:j===2?'black-lotus':undefined,tapped:j>=5}))
       p.temporaryMorale=Math.max(mana-12,0)
       p.relic=primary?{...c.relic,tapped:Boolean(tap)}:null
       p.extraRelics=Array.from({length:extra},(_,j)=>({...c.relic,cardId:'S01-02'+(16+j),instanceId:'b'+i+'-'+j}))
       p.specialZones.canopicProgress=p.extraRelics
       p.specialZones.canopicTrack=stack==='track'?c.specialZones.canopicTrack:[]
       p.specialZones.trials=c.specialZones.trials.slice(0,trial)
       if (p.relic) p.relic.instanceId='front-'+i+'-'+tap
     }
     ++g.revision
     await new Promise(requestAnimationFrame)
     if(document.querySelectorAll('*').length>4500) throw Error('DOM growth limit')
     const trials=list(short?'.mobile-extra-zone .mobile-extra-card':'.trial-card')
     if(trials.length!==trial*2)fail('trial count '+trials.length)
     for(const el of trials)probe(el,'trial',fail)
     const active=typeof stack==='number'&&stack>0
     const expect=(selector,n,code,check=false)=>{
       const els=list(selector)
       if(els.length!==n) fail(code+' count '+els.length+' expected '+n)
       if(check)els.forEach(el=>probe(el,code,fail))
     }
     expect('.relic-stack-count',active?2:0,'stack',true)
     expect('.retained-relic',active?2*stack:0,'retained')
     expect('.relic-zone > .card-tile',primary*2,'front',true)
     expect('.resource-morale-stack .morale-orb',mana*2,'morale')
     expect('.resource-morale-stack .temporary-morale',Math.max(0,mana-12)*2,'temp')
     expect('.resource-morale-stack .black-lotus-logo',mana?2:0,'lotus')
     expect('.resource-morale-stack .god-power-logo',mana?2:0,'god')
     expect('.formation-slot',12,'field')
     expect('.mini-master',2,'master',true)
     expect('.resource-faction-action',2,'faction',true)
     if(!short)expect('.opponent-hand .card-back',hand,'opponent hand')
     for(const k of failed)failures[k]=(failures[k]||0)+1
     const now=performance.now()
     profiles.push({row,ms:Math.round(now-prior),errors:[...failed]})
     prior=now
   }
   const commands=window.__sentCommands.filter(x=>['gameAction','teamAction','leaveRoom'].includes(x.type)).length
   return {elapsedMs:Math.round(performance.now()-loaded),failures,commands,axes,profiles}
 },short)
}
const summaries=[]
async function test(size){
 const id=size.join('-')
 const page=await open(size,'rankedClock=1&fieldIndicators=1')
 try {
  const data=await drive(page,size[0]<1000)
  const times=data.profiles.map(p=>p.ms).sort((a,b)=>a-b)
  const n=times.length
  const summary={id,rows:n,failed:data.profiles.filter(p=>p.errors.length).length,commands:data.commands,ms:data.elapsedMs,p50:times[Math.floor(n*.5)],p95:times[Math.floor(n*.95)],max:times.at(-1)}
  console.log(summary,data.failures)
  summaries.push(summary)
  writeFileSync(path.join(out,id+'.json'),JSON.stringify(data))
  if(summary.failed||data.commands||n!==1440)errors.push({id,reasons:data.failures})
 }finally{await page.close()}
}
async function density(){
 for(let i=0;i<devices.length;i+=2)await Promise.all(devices.slice(i,i+2).map(test))

 writeFileSync(path.join(out,'summary.json'),JSON.stringify({summaries,errors},null,1))
 assert.equal(summaries.length,devices.length)
}
// Full permutations (including all shorter prefixes) for a shared master,
// graveyard and both independent faction windows. Each restore order is real.
const profiles=[[1280,720],[1600,900],[480,270],[568,320],[844,390],[320,568],[390,844],[390,844,'landscape']]
const orders=['mfg','mgf','fmg','fgm','gmf','gfm']
const selectors={m:['.mini-master','master','主宰'],f:['.resource-faction-action','faction','阵营'],g:['.pile.graveyard','graveyard','墓地']}
const results=[]
let clicks=0
async function inspect(size){
 const page=await open(size,'modalFixture=1&rankedClock=1'+(suite==='trials'?'&action-fixture=1':''))
 const id=size.join('-'), touch=size[0]<1000
 let scenario
 try {
   const nav=page.locator('.battle-inspection-returns')
   async function tap(selector){
     const el=typeof selector==='string'?page.locator(selector).first():selector
     const pos=await el.evaluate(e=>{
       const b=e.getBoundingClientRect()
       for(const [u,v] of [[.5,.5],[.17,.17],[.83,.17],[.17,.83],[.83,.83]]){
         const top=document.elementFromPoint(b.x+u*b.width,b.y+v*b.height)
         if(!e.contains(top))return {why:top?.className||top?.nodeName||'off screen',rect:b.toJSON()}
       }
       return {x:b.x+b.width/2,y:b.y+b.height/2}
     },null,{timeout:2800})
     if(pos.why)throw Error(el.toString()+' '+JSON.stringify(pos))
     if(touch)await page.touchscreen.tap(pos.x,pos.y)
     else await page.mouse.click(pos.x,pos.y)
     clicks++
   }
   async function verify(expected) {
     const labels=await nav.locator('button').evaluateAll(buttons=>{
       const list=buttons.map(e=>e.getBoundingClientRect())
       for (const [i,r] of list.entries()) {
         if(!r.width||!r.height||list.slice(i+1).some(o=>Math.min(r.right,o.right)>Math.max(r.left,o.left)+1&&Math.min(r.bottom,o.bottom)>Math.max(r.top,o.top)+1))
           throw Error('zero size or collision')
       }
       for(const [i,r] of list.entries()){
         const b=buttons[i]
         if(b.scrollWidth>b.clientWidth+1||b.scrollHeight>b.clientHeight+1)
           throw Error('text overflow '+b.textContent+' '+b.scrollWidth+'/'+b.clientWidth+' '+b.scrollHeight+'/'+b.clientHeight)
         for(const [x,y] of [[1,r.height/2],[r.width-1,r.height/2],[r.width/2,1],[r.width/2,r.height-1]]){
           if(!b.contains(document.elementFromPoint(r.x+x,r.y+y)))throw Error('clipped return '+b.innerText+' '+[r.x,r.y,x,y])
         }
       }
       return buttons.map(b=>b.innerText.trim()).sort()
     })
     assert.deepEqual(labels,[...expected].sort())
   }
   if(suite==='trials'){
     await page.evaluate(()=>{
       const g=window.__l12State.game
       const t=g.players[g.you].specialZones.trials[1]
       Object.assign(t,{cardId:'ST06-S1',name:'天空之城',trialProgress:7,trialCompleted:false,hidden:false,abilities:[{id:'completeTrial',label:'完成试炼',enabled:false}]})
       ++g.revision
     })
     // Selecting a player's trial clears the active master selection. Fold
     // it first, then enumerate every independent inspection state above it.
     const trial=touch?'试炼':'我方试炼'
     const ctl=touch?'.mobile-trial-ability':'.trial-ability-dialog .faction'
     for(const master of ['','my','opponent']) for(const grave of ['','my','opponent'])
       for(const my of [false,true])for(const opponent of [false,true]){
         const plan=[[master,'m'],[grave,'g'],[my?'my':'','f'],[opponent?'opponent':'','f']].filter(([side])=>side)
         scenario={id,master,grave,my,opponent,trial}
         const current=new Set()
         await tap(page.locator(touch?'.mobile-extra-zone .mobile-extra-card':'.my-half .trial-card').last())
         await tap(ctl+'-minimize')
         current.add(trial)
         await verify(current)
         for(const [side,k] of plan){
           const [trigger,type,label]=selectors[k]
           await tap('.'+side+'-half '+trigger)
           await tap('.'+type+'-minimize')
           current.add((side==='my'?'我方':'对方')+label)
           await verify(current)
         }
         if(current.size===5){
           await page.screenshot({path:path.join(out,id+'-five.jpg'),quality:88})
           for(const label of current){
             await tap(nav.getByText(label,{exact:true}))
             const kind=label.includes('主宰')?'.master':label.includes('墓地')?'.graveyard':label===trial?ctl:'.faction'
             await tap(kind+'-minimize')
             await verify(current)
           }
         }
         for(const label of [...current].reverse()){
           await tap(nav.getByText(label,{exact:true}))
           const kind=label.includes('主宰')?'.master':label.includes('墓地')?'.graveyard':label===trial?ctl:'.faction'
           await tap(kind+'-close')
           current.delete(label)
           await verify(current)
         }
         assert.deepEqual(await page.evaluate(()=>window.__sentCommands.filter(c=>['gameAction','leaveRoom','teamAction'].includes(c.type))),[])
         results.push(scenario)
       }
     return
   }
   if(suite==='subsets'){
   for (const master of ['','my','opponent']) for (const grave of ['','my','opponent'])
     for(const my of [false,true]) for(const opponent of [false,true]){
       const plan=[[master,'m'],[grave,'g'],[my?'my':'','f'],[opponent?'opponent':'','f']].filter(([side])=>side)
       scenario={id,master,grave,my,opponent}
       const current=new Set()
       for(const [side,k] of plan){
         const [trigger,type,label]=selectors[k]
         await tap('.'+side+'-half '+trigger)
         await tap('.'+type+'-minimize')
         current.add((side==='my'?'我方':'对方')+label)
         await verify(current)
       }
       for(const button of ['.surrender','.balanced-copy-button']){
         await tap('.battle-route-controls '+button)
         await page.locator('.battle-session[open] .dialog-decline').waitFor()
         assert(await page.evaluate(()=>document.activeElement.matches('.dialog-decline')))
         if(button==='.surrender') await page.keyboard.press('Escape')
         else await tap('.battle-session[open] .dialog-decline')
         await page.locator('.battle-session[open]').waitFor({state:'detached'})
         await verify(current)
       }
       if(plan.length===4)await page.screenshot({path:path.join(out,id+'-four.jpg'),quality:87})
       for(const [side,k] of plan.reverse()){
         const [trigger,type,label]=selectors[k]
         const name=(side==='my'?'我方':'对方')+label
         await tap(nav.getByText(name,{exact:true}))
         await tap('.'+type+'-close')
         current.delete(name)
         await verify(current)
       }
       assert.deepEqual(await page.evaluate(()=>window.__sentCommands.filter(c=>['gameAction','leaveRoom','teamAction'].includes(c.type))),[])
       results.push(scenario)
     }
     return
   }
   for(const side of ['my','opponent']){
     const labels=k=>(side==='my'?'我方':'对方')+selectors[k][2]
     const half=k=>labels(k).startsWith('我方')?'.my-half ':'.opponent-half '
     const homes=new Set()
     for(const sequence of orders) for(const restore of orders){
       const current=new Set()
       scenario={id,side,sequence,restore}
       for(const k of sequence){
         const [trigger,type]=selectors[k]
         await tap(half(k)+trigger)
         await tap('.'+type+'-minimize')
         current.add(labels(k))
         await verify(current)
         homes.add([...current].sort().join('+'))
       }
       if(sequence===restore && sequence==='mfg')await page.screenshot({path:path.join(out,id+'-'+side+'.jpg'),quality:85})
       for(const k of restore){
         await tap(nav.getByText(labels(k),{exact:true}))
         await tap('.'+selectors[k][1]+'-close')
         current.delete(labels(k))
         await verify(current)
       }
       assert.deepEqual(await page.evaluate(()=>window.__sentCommands.filter(c=>['gameAction','leaveRoom','teamAction'].includes(c.type))),[])
       results.push(scenario)
     }
     assert.equal(homes.size,7)
     console.log('PASS',id,side,36)
   }
 }catch(e){
   const er={id,...scenario,reason:e.message.slice(0,550)}
   console.log('FAIL',er);errors.push(er)
   await page.screenshot({path:path.join(out,id+'-failure.jpg'),quality:92})
 }finally{await page.close()}
}
async function inspectWindows() {
 for(let i=0;i<profiles.length;i+=2)await Promise.all(profiles.slice(i,i+2).map(inspect))

 writeFileSync(path.join(out,suite+'.json'),JSON.stringify({clicks,results,errors},null,1))
 console.log({paths:results.length,clicks,errors:errors.length})
 assert.equal(results.length,profiles.length*(suite==='permutations'?2:1)*36)
}

// Flips without an event must settle. Real ordered facts must all play.
async function burst() {
 const page=await open([1280,720],'rankedClock=1')
 const data=await page.evaluate(async()=>{
   const g=window.__l12State.game
   const frame=()=>new Promise(done=>requestAnimationFrame(done))
   const sample=()=>({
     ghosts:document.querySelectorAll('.l12-card-state-transition-ghost').length,
     visible:[...document.querySelectorAll('.board-viewport .formation-slot .card-tile,.board-viewport .mini-master')].filter(e=>getComputedStyle(e).visibility==='visible').length,
     enabled:document.querySelector('[data-tutorial-action="end-turn"]')?.disabled===false
   })
   const start=sample(),frames=[]
   for(let i=0;i<18;i++){
     for(const p of g.players)for(const c of [...p.field.flat(),p.master]) c.tapped=i%2===0
     ++g.revision
     await frame()
     frames.push(sample())
   }
   const until=performance.now()+9000
   while((!sample().enabled||sample().ghosts)&&performance.now()<until)await frame()
   const end=sample()
   const card=g.players[0].field[0][0],seen=new Set()
   const seq=Math.max(0,...g.recentEvents.map(e=>e.sequence))+1
   const started=performance.now()
   const record=()=>{
     for(const el of document.querySelectorAll('.l12-card-state-transition-ghost')){
       if(el.getAnimations().some(a=>a.playState==='running'))seen.add(el.dataset.visualTransitionKey)
     }
   }
   for(let i=0;i<6;i++){
     const fromTapped=card.tapped
     card.tapped=!fromTapped
     g.recentEvents=[...g.recentEvents,{sequence:seq+i,playerIndex:0,type:'effect',text:'状态变化',cards:[{...card}],
       playerCardStateTransition:{instanceId:card.instanceId,fromTapped,toTapped:card.tapped}}]
     ++g.revision
     await frame()
     record()
   }
   while((!sample().enabled||sample().ghosts)&&performance.now()-started<9000){await frame();record()}
   return {start,frames,end,seq,seen:[...seen],after:sample(),commands:window.__sentCommands.filter(c=>c.type==='gameAction').length}
 })
 writeFileSync(path.join(out,'burst.json'),JSON.stringify(data,null,2))
 assert.deepEqual(data.start,{ghosts:0,visible:14,enabled:true})
 assert(data.frames.some(f=>f.ghosts>0))
 assert(Math.max(...data.frames.map(f=>f.ghosts))<=28)
 assert.deepEqual(data.end,data.start)
 assert.deepEqual(data.after,data.start)
 assert.equal(data.commands,0)
 assert.equal(data.seen.length,6)
 data.seen.forEach((key,i)=>assert(key.includes(':'+(data.seq+i)+':'),key))
 console.log('PASS 18 snapshots, 6 explicit facts')
}

try {
 if(suite==='density')await density()
 else if(suite==='burst')await burst()
 else await inspectWindows()
}finally{await browser.close()}
assert.deepEqual(errors,[])
