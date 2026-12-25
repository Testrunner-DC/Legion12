import {readFileSync} from 'node:fs'
import {createServer} from 'vite'
const read = path => JSON.parse(readFileSync(path, 'utf8'))
const faces = read('src/l12/game/nezhaTokens.json')
const catalog = read('../服务端WebSocket/TwelveLegions/Data/cards.s3.json')
assert.deepEqual(faces,catalog.filter(c=>c.traits?.includes('哪吒专属')).map(c=>({
  id:c.id,name:c.nameZh,traits:c.traits,faction:c.faction,effectText:c.effect
})))
import vue from '@vitejs/plugin-vue'
import {createRequire} from 'node:module'
import assert from 'node:assert/strict'
const {chromium}=createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT||'playwright')
const s=await createServer({configFile:false,cacheDir:process.env.L12_ORB_CACHE,resolve:{alias:{'@':process.cwd().replaceAll('\\','/')+'/src'}},plugins:[vue(),{name:'fixture',configureServer(server){
 server.middlewares.use('/fixture',(_req,res)=>{res.setHeader('Content-Type','text/html');res.end('<!doctype html><meta charset="utf-8"><div id="track" style="margin:100px 40px"></div><div id="app" style="padding:155px 20px"></div><script type="module" src="/simulated.js"></script>')})
},resolveId(id){if(id==='/simulated.js')return id},load(id){if(id==='/simulated.js')return `
import {createApp,h,ref} from 'vue'
import Mat from '/src/l12/game/PlayerMat.vue'
import Board from '/src/l12/game/GameBoard.vue'
import Arc from '/src/l12/game/AttackConnectionPresentationLayer.vue'
import Pulse from '/src/l12/game/DeckPulseLayer.vue'
import Motion from '/src/l12/game/ZoneMovementPresentationLayer.vue'
import '/src/style.css'
import {createPresentationSequenceCoordinator} from '/src/l12/game/presentationSequenceCoordinator'
const sequenceCoordinator=createPresentationSequenceCoordinator(()=>{},()=>{},()=>{})
const v=ref({})
window.renderCase=t=>v.value=t
window.events=[]
createApp({render(){
const {runes,own,token,mobile,blocked,fire,events=[],motion,spectatorGame}=v.value
if (spectatorGame) return h(Board,{game:spectatorGame,readOnly:true,spectatorLiveView:true})
if (motion) {
 const players=[0,1].map(playerIndex=>({playerIndex,master:{masterId:'S03-01M1'},field:[Array(3).fill(null),Array(3).fill(null)],hand:[],morale:[],graveyard:[],specialZones:{nezha:token}}))
 const props={players,events,viewerPlayerIndex:0,matchId:'test',revision:1+events.length}
 return h('div',{'data-l12-game-stage':''},[
  ...players.map(({playerIndex:i})=>h('div',{'data-player-index':i},[
   h('div',{'data-card-instance-id':'master-'+i,style:'position:fixed;left:'+(60+i*700)+'px;top:200px;width:120px;height:140px'}),
   h('div',{'data-l12-zone':'library','data-tutorial-player-index':i,style:'width:80px;height:120px'}),
   h('div',{'data-l12-zone':'hand',style:'width:500px;height:90px'})])),
  h(Arc,{...props,pendingDefense:fire?{attackerInstanceId:'a',attackerPlayer:0,stage:'DefenseChoice',target:{type:'master'}}:null}),
  h(Pulse,{events,matchId:'test'}),h(Motion,{...props,prompts:[],sequenceCoordinator})])
}
return h(Mat,{player:{playerIndex:0,master:{masterId:runes?'S02-06M1':'S03-01M1',masterName:'哪吒',hp:9,abilities:[{id:'nezhaReveal',label:'翻开',enabled:true}]},faction:runes?'otherworld':'tianting',morale:[],hand:[],libraryCount:40,graveyard:[],field:[Array(3).fill(null),Array(3).fill(null)],specialZones:runes?{runes:2}:{nezha:token||{attached:false}}},side:own?'my':'opponent',controllable:!!own,markerHost:mobile?document.querySelector("#track"):null,mobileMoralePicker:!!mobile,mobileLayout:!!mobile,interactionPromptActive:!!blocked,actionsEnabled:!!own&&!blocked,onFocus:c=>window.preview=c,onAbility:(c,id)=>window.events.push([c.instanceId,id])})
}}).mount('#app')
`}}],server:{host:'127.0.0.1',port:0,hmr:false}})
let b
try{
await s.listen()
b=await chromium.launch({headless:true,executablePath:process.env.L12_CHROMIUM_EXECUTABLE||undefined})
const page=await b.newPage({viewport:{width:1280,height:800}})
page.setDefaultTimeout(5000);const errors=[];page.on('pageerror',e=>{errors.push(e.message);console.error(e.message)})
const base=s.resolvedUrls.local[0]
await page.route('**/*',r=>r.request().url().startsWith(base)?r.continue():r.abort())
page.on('response',r=>{if(r.status()>=400)console.error(r.status(),r.url().slice(-95))})
page.on('console',m=>{if(m.type()==='error')console.log(m.text().slice(0,140))})
await page.goto(base+'fixture')
await page.waitForSelector('.nezha-orb',{timeout:15000})
const view=async t=>{
await page.evaluate(t=>window.renderCase(t),t)
await page.waitForTimeout(120)
return page.locator('.rune-orb').evaluateAll(bs=>bs.map(el=>{const r=el.getBoundingClientRect();return {rect:[r.x,r.y,r.width,r.height],lit:getComputedStyle(el.querySelector('.l12-round-card-image')).filter==='none',disabled:el.disabled,w:el.querySelector('img')?.naturalWidth}}))
}
const buttons=page.locator('.faction-effect-actions button')
const close=page.locator('.faction-effect-dialog .faction-close')
const orbs=page.locator('.nezha-orb')
const events=()=>page.evaluate(()=>window.events.splice(0))
for(const mobile of [false,true]){
 await page.setViewportSize(mobile?{width:844,height:390}:{width:1280,height:800})
 const ref=await view({runes:true,own:true,mobile})
 for(const [i,face] of faces.entries()){
  const covered={attached:true,cardId:face.id,instanceId:'a',revealed:false}
  const skill=['nezhaSpear','nezhaSash','nezhaRing'][i]
  const up={...covered,revealed:true,ability:{id:skill,label:face.name,enabled:true}}
  const show=(token,own=true,blocked=false)=>view({own,token,mobile,blocked})
  const hidden=await show({attached:true,revealed:false},false)
  assert(hidden.every(e=>!e.lit))
  await orbs.nth(i).click()
  assert.equal(await buttons.count(),0)
  await close.click()
  const own=await show(covered)
  assert.deepEqual(own.map(e=>e.rect),ref.map(e=>e.rect))
  assert.deepEqual(own.map(e=>e.lit),[0,1,2].map(n=>n===i))
  await orbs.nth(i).hover()
  assert.equal(await page.evaluate(()=>window.preview.effectText),face.effectText)
  await orbs.nth(i).click()
  assert.deepEqual(await events(),[])
  assert.match(await buttons.innerText(),/返还 3 士气/)
  await buttons.click()
  assert.deepEqual(await events(),[['master-0','nezhaReveal']])
  await show(covered,true,true)
  await show(up,true,true)
  assert.equal(await buttons.count(),0)
  const warning=page.locator('.faction-attack-warning')
  const notice='对方前排有挑衅。若结算时仍有挑衅，火尖枪无法进攻主宰，仍会消耗本回合的发动次数。'
  await show(i===0?{...up,attackWarning:notice}:up)
  assert.equal(await buttons.innerText(),'发动'+face.name)
  if(i===0){
    assert.equal(await warning.innerText(),notice)
    assert(await warning.isVisible())
    assert(await buttons.isEnabled())
    assert.deepEqual(await events(),[])
    await show(up)
  }
  assert.equal(await warning.count(),0)
  await close.click()
  await orbs.nth(i).click()
  assert.deepEqual(await events(),[])
  await buttons.click()
  assert.deepEqual(await events(),[['a',skill]])
  await show(covered)
  await show(up)
  assert.equal(await buttons.innerText(),'发动'+face.name)
  await show({attached:false,revealed:false})
  assert.equal(await buttons.count(),0)
 }
 console.log('PASS three faces, previews, private back, both reveal paths, cancel and explicit action',mobile)
}
await page.setViewportSize({width:1280,height:800})
const token={revealed:true,cardId:'S03-01S1',instanceId:'a'}
await view({motion:true,fire:true,token})
const line=page.locator('.attack-connection-layer [gradientUnits]')
assert.equal(await line.getAttribute('x1'),'180')
assert.equal(await line.getAttribute('x2'),'760')
await view({motion:true,fire:true,token:{...token,instanceId:'other'}})
assert.equal(await line.count(),0)
console.log('PASS spear master-to-master and unrelated attacker')
await view({motion:true,events:[{sequence:1,type:'phase',text:'主要阶段',playerIndex:0,cards:[]}]})
const card={instanceId:'artifact',cardId:'S02-0404',name:'圣物',cardType:'artifact',faction:'takamagahara'}
await page.evaluate(events=>window.renderCase({motion:true,events}),[
 {sequence:2,type:'reveal',text:'宝藏猎人展示〈圣物〉并加入手牌',playerIndex:0,cards:[card],effectSceneId:'EX02-0001:ability:enter:test:presentation:search-hit'},
 {sequence:3,type:'shuffle',text:'洗切牌库',playerIndex:0,cards:[]}
])
await Promise.all([page.waitForSelector('[data-movement-from="library"][data-movement-to="hand"]',{state:'attached'}),page.waitForSelector('.deck-pulse',{state:'attached'})])
assert.deepEqual(errors,[])
console.log('PASS treasure hunter library to hand and deck pulse')

// The observer's camera uses seat zero, but neither player's public reveal is private to that seat.
const spectatorGame={
  matchId:'public-search',roomCode:'test',you:0,revision:1,phase:'Main',round:2,activePlayer:0,firstPlayer:0,
  initiativeRolls:[4,1],diceWinner:0,turnSerial:3,disasterMode:'none',disasterValue:0,
  prompts:[],effectStack:[],recentEvents:[],legalAttackTargets:{},stateHash:'test',
  players:[0,1].map(playerIndex=>({
    playerIndex,name:'玩家'+playerIndex,deckName:'测试',faction:'tianting',mulliganDone:true,
    master:{masterId:'S03-01M1',masterName:'哪吒',hp:9,maxHp:9,abilities:[]},
    field:[Array(3).fill(null),Array(3).fill(null)],hand:[],morale:[],graveyard:[],libraryCount:40,
  })),
}
for(const seat of [0,1]){
  spectatorGame.matchId='public-search-'+seat
  spectatorGame.revision=1
  spectatorGame.recentEvents=[{sequence:1,type:'phase',text:'主要阶段',playerIndex:seat,cards:[]}]
  await view({spectatorGame})
  const overlay=page.locator('.public-reveal-animation')
  await overlay.waitFor({state:'detached'})
  spectatorGame.revision++
  spectatorGame.recentEvents.push({sequence:2,type:'reveal',playerIndex:seat,cards:[card],
    text:'宝藏猎人展示〈圣物〉并加入手牌',effectSceneId:'EX02-0001:ability:enter:test:presentation:search-hit'})
  await view({spectatorGame})
  await overlay.waitFor({state:'visible'})
  assert.match(await overlay.innerText(),/宝藏猎人/)
  await overlay.waitFor({state:'detached',timeout:9000})
}
assert.deepEqual(errors,[])
console.log('PASS spectator public searches from both seats')
}finally{await b?.close();await s.close()}
