// Run from the frontend with the guarded D-drive build environment.
import fs from 'node:fs'
import { checkHandDrawer } from './hand-drawer-check.mjs'
import { checkFixedBoard } from './fixed-board-check.mjs'
const fixed=process.argv.includes('--fixed')
import { checkMobileTurn } from './mobile-turn-check.mjs'
const turns=process.argv.includes('--turn')
import { checkGestures } from './mobile-gesture-check.mjs'
const gestures=process.argv.includes('--gestures')
import { checkMobileDecision } from './mobile-decision-check.mjs'
const decisions=process.argv.includes('--decision')
import { checkMobileRecovery } from './mobile-recovery-check.mjs'
const recovery=process.argv.includes('--recovery')
const handOnly=recovery || decisions || gestures || turns || fixed || process.argv.includes('--hand')
import assert from 'node:assert/strict'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const cache = process.env.L12_VITE_CACHE_DIR && path.join(process.env.L12_VITE_CACHE_DIR,'display')
assert(cache && path.isAbsolute(cache) && !/^C:/i.test(cache))
const evidence=process.env.L12_ARTIFACT_ROOT
if(evidence){
  assert(path.isAbsolute(evidence) && !/^C:/i.test(evidence))
  fs.mkdirSync(evidence,{recursive:true})
}
const entry = `
import {useLandscapeViewport} from '/src/l12/mobileViewport.ts'
import '/src/l12/mobileViewport.css'
import {createRouter,createMemoryHistory,createWebHistory,RouterView} from 'vue-router'
import {l12State} from '/src/l12/net.ts'
import {createApp,h,reactive,ref} from 'vue'
import GamePage from '/src/l12/GamePage.vue'
import '/src/style.css'
const players=[0,1].map(i=>({
 playerIndex:i,name:'测试'+i,deckName:'合成验收',faction:'otherworld',
 master:{masterId:'ST0'+(i+1)+'-M1',masterName:'测试主宰',hp:7,maxHp:9},libraryCount:30,
 hand:[],handCount:1,morale:[],field:[[null,null,null],[null,null,null]],graveyard:[],mulliganDone:true,
 specialZones:{runes:0,trialLevel:0,godPower:[],trials:[],canopicTrack:[]}
}))
const game=reactive({matchId:'qa',roomCode:'qa',you:0,revision:1,activePlayer:0,firstPlayer:0,diceWinner:0,
 initiativeRolls:[6,3],phase:'Main',round:3,turnSerial:5,disasterMode:'all',disasterValue:0,players,
 sessionDisasters:[],prompts:[],effectStack:[],stateHash:'qa',recentEvents:[]})

const models=[['ST01-08','聂隐娘','legion'],['S01-0117','山河社稷图','artifact'],['S01-0118','神妙行军','tactic'],['ST01-10','暗度陈仓','tactic'],['ST04-09','野猪王','legion']]
const make=(i,id)=>{
 const [cardId,name,cardType]=models[i%models.length]
 return {cardId,name,cardType,instanceId:id,imageUrl:'/api/site/media/'+cardId+'.webp',
   faction:'otherworld',cost:3,playCost:2,baseTroops:2000,troops:3000,disasterLevel:2,hidden:false,tapped:false,summonRound:0}
}
window.deal=n=>{
 game.players[0].hand=Array.from({length:n},(_,i)=>make(i,'hand-'+i))
 game.players.forEach(p=>p.handCount=n)
}
window.deal(5)
window.handProbe=kind=>{
 const p=game.players[0]
 if(kind==='discount')p.hand[0].playCost=1
 if(kind==='restore')p.hand[0].playCost=2
 if(kind==='blocked')p.hand[0].playBlockedReason='当前限制'
 if(kind==='unknown')Object.assign(p.hand[0],{cardId:'private',name:'密牌',imageUrl:'/api/site/media/private.webp',hidden:true})
 if(kind==='empty')window.deal(0)
}
if(location.search.includes('hand')){
 game.players.forEach((p,i)=>{
   const id=i?'ST04-M1':'ST01-M1'
   Object.assign(p.master,{masterId:id,masterImageUrl:'/api/site/media/'+id+'.webp'})
 })
 game.players[0].spendableResourceCount=6
 window.__sentCommands=[]
 l12State.socket={readyState:WebSocket.OPEN,send:data=>window.__sentCommands.push(JSON.parse(data))}
}
game.players[0].field[0]=[make(0,'unit'),null,make(4,'second')]
game.players[1].field[1][0]={...make(1,'opaque'),cardId:'private',name:'密牌',hidden:true,imageUrl:'/api/site/media/private.webp'}
if(location.search.includes('hand')){
 const first=game.players[0].field[0][0]
 const last=game.players[0].field[0][2]
 Object.assign(game.players[0],{faction:'tianting'})
 Object.assign(game.players[0].master,{masterName:'嫦娥',maxHp:10,effectText:'回合1次 我方返还士气时，可从士气牌库追加1张休整的士气。'})
 Object.assign(game.players[1].master,{masterName:'迦具土',maxHp:8})
 game.players[0].graveyard=[{...make(3,'grave-card'),faction:'tianting',cost:2,isCounterTactic:true,
   effectText:'对方进攻后，可返还1士气：从我方手牌中将1张费用不高于4的【天廷】军团活跃登场。'}]
 Object.assign(game.players[0].hand[0],{profession:'刺客',faction:'天廷',effectText:'「位于前排」进攻距离+1，远程进攻无损。\\n登场时 本回合对方军团挑衅效果无效。'})
 Object.assign(first,{profession:'刺客',faction:'天廷',effectText:game.players[0].hand[0].effectText})
 window.recoveryProbe=phase=>{
   l12State.recoveryPhase=phase
   l12State.status=phase==='snapshot-acknowledged'?'online':'connecting'
   if(phase!=='snapshot-acknowledged')l12State.pendingActionWaiting=false
 }
 window.publicResponseProbe=()=>{
   window.gestureProbe('reset')
   window.gestureProbe('clear')
   window.turnProbe('wait')
   game.players[1].field[1][0]={instanceId:'covered-other',cardId:'hidden-card',name:'',cardType:'tactic',hidden:true,identityKnown:false}
 }
 window.clockProbe=mode=>{
   const clock=l12State.rankedClock
   if(mode==='wait'){
     game.prompts=[]
     game.waitingPrompt={playerIndex:1,playerName:'测试1',kind:'response'}
   }
   clock.players.forEach(p=>{
     p.acting=mode==='both'||(mode==='wait'&&p.playerIndex===1)
     p.totalRemainingMs=7200000
     p.operationRemainingMs=900000
   })
   clock.receivedAtMs=Date.now()
 }
 window.decisionProbe=patch=>{
   if(patch.start){
     window.turnProbe('ready')
     window.gestureProbe('reset')
     game.activePlayer=1
     game.prompts=[{promptId:'aim',activationId:'effect',step:1,createdRevision:2,sourceInstanceId:'unit',
       playerIndex:0,kind:'targets',text:'选择目标',validChoices:['unit','second','foe','opaque'],minChoose:1,maxChoose:2,
       data:{choiceMode:'board-target'},presentation:{title:'选择目标',instruction:'选择1至2张场上的卡牌。',paymentStatus:'paid',paymentSummary:'1士气'}}]
   }
   const {start,...change}=patch
   Object.assign(game.prompts[0],change)
   game.revision++
 }
 window.fixedStage=kind=>{
   game.players[1].field[0][1]=make(4,'foe')
   game.legalAttackTargets={unit:['master']}
   const ready=kind==='ready', support=kind==='support'
   game.activePlayer=ready?0:1
   game.phase=ready?'Main':'Defense'
   game.pendingDefense=ready?null:{
     attackerPlayer:1,attackerInstanceId:'foe',attackValue:3000,
     target:support?{type:'legion',instanceId:'unit'}:{type:'master'},
     stage:support?'DefenseChoice':kind,richardDefenseTaxActive:support
   }
 }
 window.gestureProbe=kind=>{
   game.revision++
   if(kind==='reset'){l12State.pendingAction=false;window.__sentCommands=[]}
   if(kind==='clear')game.prompts=[]
   if(kind==='counter')Object.assign(game.players[0].hand[3],{isCounterTactic:true})
   if(kind==='prompt')game.prompts=[{promptId:'required',playerIndex:0,kind:'choose',text:'请选择一项',minChoose:1,maxChoose:1,
     validChoices:['a','b'],choiceLabels:{a:'第一项',b:'第二项'},data:{}}]
 }
 window.turnProbe=kind=>{
   const main=kind==='ready'||kind==='wait'
   window.fixedStage(main?'ready':['offline','untimed'].includes(kind)?'DefenseChoice':kind)
   game.waitingPrompt=kind==='wait'?{playerIndex:1,playerName:'测试1',kind:'response'}:null
   game.disasterValue=4
   game.activeDisaster={instanceId:'ds1',cardType:'disaster',cardId:'S01-DS01',name:'黯陨晨星',imageUrl:'/api/site/media/S01-DS01.webp'}
   game.sessionDisasters=[game.activeDisaster]
   game.players.forEach((p,i)=>p.morale=Array.from({length:i?5:6},(_,n)=>({...make(1,'resource'+i+n),tapped:n<i+1,hidden:true})))
   l12State.rankedClock=kind==='untimed'?null:{receivedAtMs:Date.now(),operationLimitMs:60000,
     players:game.players.map((p,i)=>({playerIndex:i,totalRemainingMs:682000+i*30000,operationRemainingMs:48000,
       acting:kind!=='CombatDamage'&&i===(kind==='wait'?1:0),connected:kind!=='offline'||i===1,reconnectRemainingMs:41000}))}
 }
 window.fieldProbe=kind=>{
   if(kind==='active'){
     Object.assign(first,{tapped:false,troops:5000,baseTroops:3000,
      statusEffects:[{kind:'cannot-support',label:'当前无法支援'},{kind:'lock',label:'无法重置'},{kind:'cannot-attack',label:'当前无法进攻'}],
      activeKeywords:['强攻'],attachedCards:[make(1,'a'),make(1,'b'),{...make(0,'secret'),cardId:'private',hidden:true,name:'密牌',imageUrl:'/api/site/media/private.webp'}]})
     Object.assign(last,{tapped:true,troops:1000,baseTroops:3000})
   }
   if(kind==='rest')Object.assign(first,{tapped:true,troops:1000})
   if(kind==='long')game.players[0].hand[0].effectText='长效果换行检查。'.repeat(70)+'最后一行'
 }
}
window.state=()=>JSON.stringify(game)
window.revokeArt=hidden=>{
 Object.assign(game.players[0].hand[0],{
   cardId:hidden?'private':'missing',name:hidden?'密牌':'缺图测试',hidden,identityKnown:false,
   imageUrl:hidden?'/api/site/media/private.webp':'/api/site/media/missing.webp'
 })
}
window.probe=()=>{
 game.players[0].hand=[
   {...make(0,'master'),isMasterLegion:true}, {...make(1,'trial'),cardType:'trial'},
   {...make(2,'low'),cardId:'S01-0018'}, {...make(3,'wide'),imageUrl:'/api/site/media/wide.webp'},
   {...make(0,'covered'),hidden:true,identityKnown:true},
   {...make(2,'disaster'),cardType:'disaster'}, {...make(3,'destruction'),cardType:'destruction'},
   {...make(0,'actual-master'),cardId:'ST01-M1',cardType:'master',imageUrl:'/api/site/media/ST01-M1.webp'}]
 game.players[0].field[0][0].attachedCards=[
    make(3,'public-a'),make(3,'public-b'),
    {...make(3,'private-a'),name:'密牌',hidden:true,identityKnown:false,cardId:'private',imageUrl:'/api/site/media/private.webp'}]
}
l12State.game=game
l12State.status='online'
l12State.room={roomCode:'qa',yourPlayerIndex:0,players:players.map(p=>({...p,connected:true,ready:true,deckIndex:0})),decks:[],started:true}
const gestureRoute=location.search.includes('gestures')
const app=createApp({setup(){useLandscapeViewport(ref(true),ref(true))},render:()=>h('div',{class:'l12-landscape-surface','data-l12-landscape-canvas':''},[h(gestureRoute?RouterView:GamePage)])})
const router=createRouter({history:gestureRoute?createWebHistory():createMemoryHistory(),routes:gestureRoute
 ? [{path:'/qa.html',component:{render:()=>null}},{path:'/desk',component:GamePage}]
 : [{path:'/',component:GamePage}]})
app.use(router)
if(gestureRoute)router.isReady().then(async()=>{await router.push('/desk');app.mount('#app')})
else app.mount('#app')`
const server = await createServer({root:process.cwd(),configLoader:'runner',cacheDir:cache,
 server:{host:'127.0.0.1',port:0,hmr:false},plugins:[{name:'display-test',configureServer(s){
   s.middlewares.use('/qa.html',(_,res)=>{res.setHeader('Content-Type','text/html')
     res.end('<meta charset=utf-8><div id=app></div><div id=l12-landscape-teleports></div><script type=module src="/qa.js"></script>')})
 },resolveId(id){if(id==='/qa.js')return id},load(id){if(id==='/qa.js')return entry}}]})
let browser
try {
 await server.listen()
 const origin='http://127.0.0.1:'+server.httpServer.address().port
 browser=await chromium.launch({channel:'chrome',headless:true,args:['--disable-background-networking','--disk-cache-dir='+path.join(cache,'browser')]})
 for(const [width,height] of recovery?[[390,844],[568,320],[320,568],[480,270],[360,640],[844,390],[412,915],[375,667],[768,1024]]:decisions?[[390,844],[568,320],[320,568],[360,640],[844,390],[412,915],[375,812],[768,1024]]:gestures?[[390,844],[375,812],[360,640],[568,320],[320,568],[844,390]]:turns?[[390,844],[568,320],[320,568],[360,640],[375,667],[412,915],[844,390],[768,1024],[1024,768],[1440,900]]:handOnly?[[390,844],[320,568],[360,640],[412,915],[844,390],[568,320],[1024,768],[1440,900]]:[[1440,900],[844,390],[360,640],[320,568],[1024,768]]){
   const page=await browser.newPage({viewport:{width,height},hasTouch:handOnly && width<1440})
   page.setDefaultTimeout(5000)
   const errors=[], requests=[]
   page.on('pageerror',err=>{errors.push(err.message);console.error(err.message)})

   page.on('request',r=>{if(r.url().includes('/api/site/media/'))requests.push(r.url())})
   await page.route('**/*',r=>{
     const url=new URL(r.request().url())
     if(url.origin!==origin)return r.abort()
     if(url.pathname.startsWith('/api/site/media/')){
       const id=path.basename(url.pathname,'.webp')
       if(id==='S01-DS01')return r.fulfill({path:path.resolve('public/assets/l12/special/round/S01-DS01.png'),contentType:'image/png'})
       if(id==='missing')return r.fulfill({status:404,body:''})
       const file=process.env.L12_QA_BOARD_ART && path.join(process.env.L12_QA_BOARD_ART,id+'-boardWebp')
       if(file && fs.existsSync(file))return r.fulfill({path:file,contentType:'image/webp'})
       return r.fulfill({contentType:'image/svg+xml',body:'<svg xmlns="http://www.w3.org/2000/svg" width="480" height="'+(id==='wide'?340:670)+'"><rect width="100%" height="100%" fill="#827262"/></svg>'})
     }
     if(url.pathname.startsWith('/api/')||url.pathname.includes('manifest.json'))return r.fulfill({json:{}})
     return r.continue()
   })
   const board=page.locator('.board-viewport')
   const mode=()=>board.getAttribute('data-card-view')
   const tile=id=>page.locator('[data-card-instance-id="'+id+'"]').first()
   const select=page.getByRole('combobox',{name:'对战卡图',exact:true})
   const open=async()=>{await page.getByRole('button',{name:'打开对局设置'}).click();await select.waitFor()}
   const close=async()=>page.getByRole('button',{name:'关闭设置'}).click()
   const wait=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))))
   const snap=async label=>{if(evidence)await page.screenshot({path:path.join(evidence,width+'-'+label+'.png')})}
   const measure=()=>page.evaluate(()=>Object.fromEntries(Object.entries({
     hand:'[data-card-instance-id="hand-0"]',cover:'[data-card-instance-id="opaque"]',
     field:'[data-card-instance-id="unit"]',back:'.opponent-hand .card-back'
   }).map(([k,sel])=>{
     const el=document.querySelector(sel),s=getComputedStyle(el)
     return [k,[s.width,s.height,s.aspectRatio,el.offsetWidth,el.offsetHeight]]
   })))
   if(handOnly){
     if(gestures||decisions||recovery)await page.addInitScript(([w,rotate])=>{
       localStorage.setItem('l12-battle-orientation-v1',rotate?'landscape':'auto')
       localStorage.setItem('l12-battle-card-mode-v1',w===360?'full':'short')
     },[width,width===375&&!recovery])
     await page.goto(origin+(gestures?'/qa.html?hand&gestures':'/qa.html?hand'))
     try {
       await (recovery?checkMobileRecovery:decisions?checkMobileDecision:gestures?checkGestures:turns?checkMobileTurn:fixed?checkFixedBoard:checkHandDrawer)({page,width,height,wait,snap,requests})
       assert.deepEqual(errors,[])
     } catch(e) {
       await snap('failed')
       console.error(width,e.message)
       process.exitCode=1
     }
     await page.close()
     continue
   }
   await page.goto(origin+'/qa.html')
   await tile('hand-0').waitFor()
   await wait()
   await open()
   assert.equal(await select.inputValue(),'auto')
   await select.selectOption('full')
   await close()
   await page.reload()
   await tile('hand-0').waitFor()
   await wait()
   const initial=await page.evaluate(()=>window.state())
   const account=await page.evaluate(()=>localStorage.getItem('l12-audio-preferences-v1'))
   await snap('full')
   const coldCount=requests.length
   assert.equal(await mode(),'full')
   const original=await measure()
   console.log(width,'initial',original)
   await open()
   assert.equal(await select.inputValue(),'full')
   await select.selectOption('short')
   await wait()
   await snap('settings')
   assert(await select.evaluate(el=>el.scrollWidth<=el.clientWidth+1 && el.closest('section').scrollWidth<=el.closest('section').clientWidth+1))
   await close()
   await wait()
   await snap('short')
   assert.equal(requests.length,coldCount,'mode changes must reuse loaded artwork')
   assert.equal(await tile('hand-0').locator('.card-cost').innerText(),'2')
   assert.equal(await tile('hand-0').locator('.short-rank').getAttribute('aria-label'),'天灾等级 2')
   assert.equal(await tile('hand-0').locator('.card-name').innerText(),'聂隐娘')
   const labels=await tile('hand-0').evaluate(el=>['.card-name','.card-power','.short-rank'].map(s=>{
     const n=el.querySelector(s)
     return [n.offsetTop,n.offsetTop+n.offsetHeight,n.offsetLeft,n.offsetLeft+n.offsetWidth]
   }))
   console.log('name, live power, disaster',labels)
   assert(labels[0][1]<=labels[1][0],'name overlaps live power')
   assert(labels[0][3]<=labels[2][2] || labels[2][1]<=labels[0][0],'name overlaps disaster')
   assert(labels[0][0]>=0 && labels[2][0]>=0,'labels outside tile')
   if(evidence)await tile('unit').screenshot({path:path.join(evidence,width+'-card.png')})
   const short=await measure()
   console.log(width,'short',short)
   assert.equal(await mode(),'short')
   assert.equal(await tile('hand-0').locator('canvas:visible').count(),1)
   assert.equal(await tile('opaque').locator('canvas').count(),0)
   assert.equal(await tile('unit').locator('.card-power').innerText(),'3000')
   for(const [k,box] of Object.entries(short)){
     if(k==='back' && !box[3])continue
     assert(Math.abs(box[4]-box[3]*8/7)<1.6,k+' '+box)
   }
   assert.equal(await page.evaluate(()=>window.state()),initial)
   await page.reload()
   await tile('hand-0').locator('canvas').waitFor({timeout:5000})
   assert.equal(await mode(),'short')
   await page.evaluate(()=>window.deal(1))
   await wait()
   assert.equal(await page.locator('.l12-hand .short-art:visible').count(),1)
   await page.evaluate(()=>window.deal(12))
   await wait()
   assert.equal(await page.locator('.l12-hand .short-art:visible').count(),12)
   await tile('hand-0').dispatchEvent('pointerdown',{pointerId:3,button:0,clientX:80})
   await open()
   await select.selectOption('full')
   assert.equal(await mode(),'short')
   await page.evaluate(()=>window.dispatchEvent(new PointerEvent('pointercancel',{pointerId:3})))
   await wait()
   assert.equal(await mode(),'full')
   await select.selectOption('auto')
   const auto=await board.getAttribute('data-l12-battle-layout')==='mobile'?'short':'full'
   assert.equal(await mode(),auto)
   await close()
   await page.reload()
   await tile('hand-0').waitFor()
   await wait()
   assert.equal(await mode(),auto)
   await open()
   await select.selectOption('short')
   await close()
   if(width===844){
     const bounds=await tile('hand-0').boundingBox()
     await page.mouse.move(bounds.x+9,bounds.y+15)
     await page.mouse.down()
     await page.mouse.move(bounds.x+22,bounds.y+15,{steps:4})
     await page.getByRole('button',{name:'打开对局设置'}).evaluate(el=>el.click())
     await select.selectOption('full')
     assert.equal(await mode(),'short')
     await page.mouse.up()
     await wait()
     assert.equal(await mode(),'full')
     await select.selectOption('short')
     await close()
   }
   // Reuse the same instance to catch stale painted pixels on a missing
   // source or revoked identity. Neither is allowed to crop a placeholder.
   await tile('hand-0').locator('canvas:visible').waitFor()
   await page.evaluate(()=>window.revokeArt(false))
   await tile('hand-0').locator('picture[data-source="placeholder"]').waitFor()
   assert.equal(await tile('hand-0').locator('canvas:visible').count(),0)
   await page.evaluate(()=>window.revokeArt(true))
   await tile('hand-0').locator('.covered-card-back').waitFor()
   assert.equal(await tile('hand-0').locator('canvas,picture').count(),0)
   assert(!(await tile('hand-0').innerText()).includes('密牌'))
   await page.evaluate(()=>window.probe())
   await tile('covered').locator('canvas').waitFor({timeout:4500})
   await wait()
   for(const id of ['master','actual-master','trial','low','wide','disaster','destruction']){
     await tile(id).locator('picture img').waitFor({state:'attached'})
     await tile(id).locator('picture img').evaluate(img=>img.decode())
     assert.equal(await tile(id).locator('canvas:visible').count(),0,id)
   }
   const attached=tile('unit').locator('.attached-card-orb')
   assert.equal(await attached.count(),1)
   assert.equal(await attached.getAttribute('data-attached-card-instance-ids'),'public-a public-b')
   assert.equal(await attached.locator('b').innerText(),'2')
   console.log('C08',width,'missing, revoked, master, master legion, trial, disaster, destruction, landscape, low art and filtered attachments')
   await open()
   await page.getByRole('button',{name:'恢复完整卡图'}).click()
   assert.equal(await mode(),'full')
   await page.reload()
   await tile('hand-0').waitFor()
   assert.equal(await mode(),'full')
   assert.equal(await page.evaluate(()=>window.state()),initial)
   assert.equal(await page.evaluate(()=>localStorage.getItem('l12-audio-preferences-v1')),account)
   if(width===1440){
     await open()
     await select.selectOption('auto')
     await close()
     await page.setViewportSize({width:844,height:390})
     await page.waitForSelector('[data-card-view="short"]')
     await page.setViewportSize({width,height})
     await page.waitForSelector('[data-card-view="full"]')
     await page.evaluate(()=>localStorage.setItem('l12-battle-card-mode-v1','invalid'))
     await page.reload()
     await tile('hand-0').waitFor()
     assert.equal(await mode(),'full')
     await page.addInitScript(()=>{
       for(const method of ['getItem','setItem','removeItem']){
         const original=Storage.prototype[method]
         Storage.prototype[method]=function(key,...args){
           if(key==='l12-battle-card-mode-v1')throw new DOMException('Blocked','SecurityError')
           return original.call(this,key,...args)
         }
       }
     })
     await page.reload()
     await tile('hand-0').waitFor()
     await open()
     await select.selectOption('short')
     assert.equal(await mode(),'short')
     assert(await page.locator('.card-mode-setting [role=status]').isVisible())
     await page.getByRole('button',{name:'恢复完整卡图'}).click()
     assert.equal(await mode(),'full')
   }
   assert(!requests.some(url=>url.includes('/private')))
   assert.deepEqual(errors,[])
   console.log('PASS',width,'follow',auto,'persist, gesture, exceptions, reset, no hidden faces')
   await page.close()
 }
} finally {
 await browser?.close()
 await server.close()
}
