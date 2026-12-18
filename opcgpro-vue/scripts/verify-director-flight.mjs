// Run inside the guarded director browser environment. --baseline records the old path for comparison.
import fs from 'node:fs'
import path from 'node:path'
import assert from 'node:assert/strict'
import {createRequire} from 'node:module'
import {createServer} from 'vite'
const root=path.resolve(import.meta.dirname,'..')
const { L12_QA_OUT: out, L12_VITE_CACHE_DIR: cache, L12_DIRECTOR_ART: art }=process.env
assert.ok(process.env.L12_DIRECTOR_GUARDED==='1' && [out,cache,art].every(p=>p && path.isAbsolute(p)))
const {chromium}=createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const baseline=process.argv.includes('--baseline')
const tag=baseline?'before':'after'
const fixture=fs.readFileSync(path.join(root,'scripts/verify-batch253-visual.mjs'),'utf8').split('const entry = `')[1].split('const isPicker=')[0]
const entry=fixture+`
import '/src/l12/motion.css'
import '/src/l12/mobileViewport.css'
import {ref} from 'vue'
import {useLandscapeViewport,viewportRect} from '/src/l12/mobileViewport.ts'
window.logicalRect=viewportRect
import '/src/l12/site/uiSystem.css'
const sample=(id,instance)=>card(catalog.find(c=>c.id==='S01-'+id),instance)
const g=l12State.game
Object.assign(l12State,{director:spectatorMode,status:'online',connectionIssue:'none'})
Object.assign(g,{activeDisaster:sample('DS08','weather'),disasterValue:7,phase:'Main',round:8,
 directorTable:{name:'十二军团邀请赛',round:3,table:1},recentEvents:[],revision:8})
for(const [i,p] of g.players.entries()){
 const m=sample(i?'02M1':'01M1','master-'+i)
 p.name=i?'长河':'北辰'
 p.faction=m.faction
 Object.assign(p.master,{masterName:m.name,masterId:m.cardId,hp:i?4:7,maxHp:i?8:10})
 p.hand=[sample(i?'0207':'0106','unit'+i),card(catalog.find(c=>c.id.startsWith('S01-01')&&c.cardType==='tactic'),'spell'+i)]
 p.handCount=p.hand.length
 p.field=[[sample(i?'0203':'0103','left'+i),null,sample(i?'0206':'0107','right'+i)],[null,null,null]]
 p.graveyard=[]
}
const elAnimate=Element.prototype.animate
Element.prototype.animate=function(frames,opts){
 const a=elAnimate.call(this,frames,opts)
 if(this.matches('.l12-zone-flight-ghost') && frames.length>=2 && frames[0].transform){
   a.pause()
   a.currentTime=0
   window.flight={a,el:this}
 }
 return a
}
window.act=(name,i)=>{
 window.flight=null
 const p=g.players[i]
 if(name==='move'||name==='moveTapped'||name==='return'){
  const back=name==='return'
  const slot=back?0:1
  const c=p.field[0][slot]
  p.field[0][slot]=null
  if(back){p.hand.push(c);p.handCount=p.hand.length}
  else p.field[1][1]=c
  g.recentEvents.push({sequence:++g.revision,playerIndex:i,type:back?'return':'move',text:back?'返回手牌':'位移',cards:[{...c}]})
  return
 }
 const exit=name==='leave'||name==='library'
 const row=p.field[1][1]?1:0
 const c=exit?p.field[row][1]:p.hand.shift()
 if(exit){
  p.field[row][1]=null
  if(name==='leave')p.graveyard.push({...c,tapped:false})
 }else if(name!=='spell'){
  c.tapped=name==='tap'
  p.field[0][1]=c
 }
 p.handCount=p.hand.length
 g.recentEvents.push({sequence:++g.revision,playerIndex:i,type:exit?name:'play',text:name==='leave'?'移至墓地':c.name,cards:[{...c}]})
}
window.draw=()=>{
 const p=g.players[0]
 p.hand.push(sample('0106','fresh'))
 p.handCount=p.hand.length
 g.recentEvents.push({sequence:++g.revision,type:'draw',playerIndex:0,text:'抽取1张'})
}
const app=createApp(spectatorMode?GamePage:{setup(){
 useLandscapeViewport(ref(true),ref(true))
 return ()=>h('div',{class:'l12-landscape-surface','data-l12-landscape-canvas':''},[h(GamePage)])
}})
app.use(createRouter({history:createMemoryHistory(),routes:[]}))
app.mount('#app')
`
const server=await createServer({root,cacheDir:cache,configLoader:'runner',server:{host:'127.0.0.1',port:0,hmr:false},
 optimizeDeps:{noDiscovery:true,include:['vue','vue-router','zustand/vanilla']},
 plugins:[{name:'director-flight-local',
 resolveId(id){if(id==='/flight.js')return id},load(id){if(id==='/flight.js')return entry},
 configureServer(s){s.middlewares.use((req,res,next)=>{
 if(!req.url.startsWith('/flight?'))return next()
 res.setHeader('Content-Type','text/html;charset=utf-8')
 res.end('<div id="app"></div><div id="l12-landscape-teleports"></div><script type="module" src="/flight.js"></script>')
 })}}]})
let browser
const records=[],errors=[]
try {
 await server.listen()
 const origin='http://127.0.0.1:'+server.httpServer.address().port
 browser=await chromium.launch({channel:process.env.L12_BROWSER_CHANNEL || 'chrome',headless:true})
 for(const [mode,width,height] of [['battle',1280,720],['battle-small',844,390],['battle-rotated',390,844],['battle-large',1920,1080],['director',1280,792],['wide',1800,810],['clean',1920,1080]]){
  const director=!mode.startsWith('battle')
  const page=await browser.newPage({viewport:{width,height},serviceWorkers:'block'})
  page.on('pageerror',e=>{errors.push(e.message);console.error(e.message)})
  page.setDefaultTimeout(5000)
  await page.routeWebSocket(/.*/,s=>s.close())
  await page.route('**/*',r=>{
   const u=new URL(r.request().url())
   if(u.origin!==origin)return r.abort()
   if(u.pathname.startsWith('/api/'))return r.fulfill({json:[]})
   if(u.pathname.startsWith('/card-assets/')){
    const file=path.resolve(art,decodeURIComponent(u.pathname.slice(13)))
    return file.startsWith(path.resolve(art)+path.sep)&&fs.existsSync(file)?r.fulfill({path:file}):r.abort()
   }
   return r.continue()
  })
  await page.goto(origin+'/flight?morale=6&active=3'+(director?'&spectator=1':''))
  await page.waitForSelector(director?'.director .zone-movement-presentation-layer':'.zone-movement-presentation-layer',{state:'attached'})
  if(mode==='clean'){
   await page.keyboard.press('f')
   await page.waitForSelector('.director.clean')
  }
  await page.waitForTimeout(420)
  const actions=director ? [['entry',0],['leave',0],['spell',0],['tap',1],['library',1]]
   : [['entry',0],['move',0],['leave',0],['spell',0],['tap',1],['moveTapped',1],['library',1],['return',1]]
  for(const [name,i] of actions){
   await page.evaluate(([name,i])=>window.act(name,i),[name,i])
   try {await page.waitForFunction(()=>window.flight?.el?.isConnected && getComputedStyle(window.flight.el).visibility==='visible')}
   catch(e){console.error(mode,name,await page.evaluate(()=>window.__l12dbg?.slice(-12)));throw e}
   await page.evaluate(()=>new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(()=>requestAnimationFrame(done)))))
   const data=await page.evaluate(({name,i})=>{
    const {el,a}=window.flight
    a.pause()
    const d=el.dataset
    const shots=[]
    for(let pct=0;pct<=100;pct++){
     a.currentTime=Number(a.effect.getTiming().duration)*pct/100
     const m=new DOMMatrixReadOnly(getComputedStyle(el).transform)
     const sx=Math.hypot(m.a,m.b),sy=Math.hypot(m.c,m.d)
     const r=window.logicalRect(el)
     shots.push({pct,ratio:sx/sy,skew:Math.abs((m.a*m.c+m.b*m.d)/(sx*sy)),angle:Math.atan2(m.b,m.a)*180/Math.PI,
       perspective:Math.max(Math.abs(m.m14),Math.abs(m.m24)),x:r.x+r.width/2,y:r.y+r.height/2,width:r.width,height:r.height})
    }
    a.currentTime=Number(a.effect.getTiming().duration)*(name==='entry' ? .65 : name==='leave' ? .88 : name==='library' ? .16 : name==='tap' ? .61 : .5)
    const anchor=zone=>{
      const r=document.querySelector('[data-director-owner="'+i+'"][data-director-anchor="'+zone+'"]')?.getBoundingClientRect()
      return r && {x:r.x+r.width/2,y:r.y+r.height/2}
    }
    const stage=document.querySelector('[data-l12-game-stage]').getBoundingClientRect()
    const node=document.querySelector('[data-l12-zone="field"] [data-card-instance-id="unit'+i+'"]')
    const card=node && window.logicalRect(node)
    return {name,i,shots,landing:{x:Number(d.movementToX),y:Number(d.movementToY)},
      duration:a.effect.getTiming().duration,stage:stage.toJSON(),card:card?.toJSON(),from:d.movementFrom,to:d.movementTo,source:anchor(d.movementFrom),target:anchor(d.movementTo),
      baseRatio:parseFloat(el.style.width)/parseFloat(el.style.height),clip:getComputedStyle(el.parentElement).clipPath,
      frames:a.effect.getKeyframes().map(f=>f.transform)}
   },{name,i})
   console.log(mode,name,data.from+'>'+data.to,'base',data.baseRatio.toFixed(3),'max distortion',Math.max(...data.shots.map(s=>Math.abs(s.ratio-1))).toFixed(4))
   records.push({mode,...data})
   if(mode==='director'||(mode==='battle'&&['entry','move','return'].includes(name))||(mode==='battle-small'&&name==='moveTapped'))await page.screenshot({path:path.join(out,tag+'-'+mode+'-'+name+'.jpg'),quality:90})
   await page.evaluate(()=>window.flight.a.finish())
   await page.waitForFunction(()=>!window.flight.el.isConnected)
  }
  if(!director){
   await page.evaluate(()=>window.draw())
   const back=await page.waitForSelector('.draw-flight-back',{state:'attached'})
   const draw=await back.evaluate(el=>{
    const a=el.getAnimations()[0]
    a.pause()
    const duration=Number(a.effect.getTiming().duration)
    const distance=(progress,selector)=>{
     a.currentTime=duration*progress
     const at=window.logicalRect(el)
     const zone=window.logicalRect(document.querySelector(selector))
     return Math.hypot(at.x+at.width/2-zone.x-zone.width/2,at.y+at.height/2-zone.y-zone.height/2)
    }
    const start=distance(0,'[data-l12-zone="library"][data-tutorial-player-index="0"]')
    const end=distance(1,'[data-l12-zone="hand"][data-player-index="0"]')
    a.currentTime=duration/2
    const rect=window.logicalRect(el)
    return {ratio:rect.width/rect.height,start,end,rotated:document.documentElement.dataset.l12Rotated==='true'}
   })
   console.log(mode,'draw',draw)
   if(!baseline){
    assert.equal(draw.rotated,mode==='battle-rotated')
    assert.ok(draw.start<1 && draw.end<1,mode+' draw anchors')
    assert.ok(Math.abs(draw.ratio-5/7)<.002,mode+' draw ratio')
   }
  }
  await page.close()
 }
 fs.writeFileSync(path.join(out,tag+'-frames.json'),JSON.stringify(records,null,2))
 assert.deepEqual(errors,[])
 if(!baseline)for(const item of records.filter(r=>r.mode.startsWith('battle'))){
  const msg=item.mode+' '+item.name
  const start=item.shots[0],end=item.shots.at(-1)
  for(const s of item.shots)assert.ok(Math.abs(s.ratio-1)<.001 && s.skew<.001 && s.perspective===0,msg+' distortion '+s.pct)
  assert.ok(Math.abs(item.baseRatio-5/7)<.001,msg+' holder ratio')
  assert.ok(Math.abs(start.angle-(['moveTapped','library'].includes(item.name)?90:0))<.1,msg+' start angle')
  assert.ok(Math.abs(end.angle-(['moveTapped','tap'].includes(item.name)?90:0))<.1,msg+' end angle')
  assert.ok(Math.hypot(end.x-item.landing.x,end.y-item.landing.y)<1,msg+' landing')
  if(item.to==='field'){
   const c=item.card
   assert.ok(c && Math.hypot(end.x-c.x-c.width/2,end.y-c.y-c.height/2)<2,msg+' field center')
  }
 }
 if(!baseline)for(const item of records.filter(r=>!r.mode.startsWith('battle'))){
  const msg=item.mode+' '+item.name
  assert.ok(Math.abs(item.baseRatio-5/7)<.004,msg+' holder ratio')
  assert.equal(item.clip,item.mode==='wide'?'inset(0px 180px)':item.mode==='clean'?'inset(0px)':'inset(36px 0px)',msg+' canvas clip')
  const {stage}=item
  const positions={hand:[.2,.74],library:[.2,.46],graveyard:[.29,1.01]}
  for(const s of item.shots)assert.ok(Math.abs(s.ratio-1)<.001 && s.skew<.001 && s.perspective===0,msg+' distortion '+s.pct)
  const start=item.shots[0],end=item.shots.at(-1)
  assert.ok(Math.abs(start.angle-(item.name==='library'?90:0))<.1,msg+' start angle')
  assert.ok(Math.abs(end.angle-(item.name==='tap'?90:0))<.1,msg+' end angle')
  for(const [zone,pt,ref] of [[item.from,start,item.source],[item.to,end,item.target]]){
   if(positions[zone]){
    const [u,v]=positions[zone]
    assert.ok(ref && Math.hypot(pt.x-ref.x,pt.y-ref.y)<1,msg+' '+zone+' anchor')
    assert.ok(Math.hypot(ref.x-stage.x-stage.width*(item.i?1-u:u),ref.y-stage.y-stage.height*v)<1,msg+' '+zone+' position')
   }
   if(zone==='field' && pt===end){
    const card=item.card
    assert.ok(card&&Math.hypot(pt.x-card.x-card.width/2,pt.y-card.y-card.height/2)<2,msg+' landing')
   }
  }
 }
 if(!baseline && process.argv.includes('--compare-baseline')){
  const before=JSON.parse(fs.readFileSync(path.join(out,'before-frames.json'),'utf8'))
  for(const item of records){
   const old=before.find(r=>r.mode===item.mode&&r.name===item.name)
   assert.ok(old,item.mode+' '+item.name+' missing baseline')
   assert.equal(item.duration,old.duration,item.mode+' '+item.name+' duration')
   // Browsers serialize an equal pair as either scale(s, s) or scale(s).
   const normalize=f=>f.replace(/translate3d\([^,]+,[^,]+,/, 'translate3d(x,y,')
    .replace(/scale\(([\d.]+), \1\)/,'scale($1)')
   if(!item.mode.startsWith('battle'))
    assert.deepEqual(item.frames.map(normalize),old.frames.map(normalize),item.name+' director transforms')
   for(const n of [0,-1]){
    const current=item.shots.at(n),prior=old.shots.at(n)
    assert.ok(Math.hypot(current.x-prior.x,current.y-prior.y)<1,item.mode+' '+item.name+' anchors')
   }
  }
 }
 console.log('Flight checks passed:',tag)
}finally{await browser?.close();await server.close()}
