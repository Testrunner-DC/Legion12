// Run from the frontend with the guarded D-drive build environment.
import fs from 'node:fs'
import assert from 'node:assert/strict'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const cache = process.env.L12_VITE_CACHE_DIR
assert(cache && path.isAbsolute(cache) && !/^C:/i.test(cache))
const evidence=process.env.L12_ARTIFACT_ROOT
if(evidence){
  assert(path.isAbsolute(evidence) && !/^C:/i.test(evidence))
  fs.mkdirSync(evidence,{recursive:true})
}
const entry = `
import {createApp,h,reactive} from 'vue'
import GameBoard from '/src/l12/game/GameBoard.vue'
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
const props=reactive({game})
window.project=(role,secret,known=false)=>{
 game.you=role==='owner'?1:0
 props.readOnly=['spectator','referee'].includes(role)
 props.spectatorLiveView=role==='spectator'
 props.refereeLiveView=role==='referee'
 const card={instanceId:'opaque',cardId:'SECRET-'+secret,name:'密牌'+secret,cardType:'tactic',
  imageUrl:'/api/site/media/secret-'+secret+'.webp',effectText:'密文'+secret,cost:2,troops:0,
  tapped:false,summonRound:0,hidden:true,identityKnown:known}
 game.players[1].field[1][0]=card
 game.revision++
}
window.probe=kind=>{
 const c=game.players[1].field[1][0]
 if(kind==='prompt') game.prompts=[{promptId:'anon',kind:'select-card',playerIndex:0,text:'选择目标',
   minChoose:1,maxChoose:1,validChoices:['opaque'],choiceLabels:{opaque:c.name},data:{
     cardSelection:'true','opaque:name':c.name,'opaque:cardId':c.cardId,'opaque:image':c.imageUrl,'opaque:effect':c.effectText}}]
 else if(kind==='mill'){
   game.prompts=[]
   game.recentEvents=[{sequence:1,type:'mill',playerIndex:1,text:'牌库弃牌',cards:[{...c,instanceId:'move'}]}]
 }else if(kind==='placeholder'){c.hidden=false;c.cardId='hidden-card'}
 else if(kind==='public')c.hidden=false
 game.revision++
}
window.project('opponent','A')
createApp({render:()=>h(GameBoard,props)}).mount('#app')`
const server = await createServer({root:process.cwd(),configLoader:'runner',cacheDir:cache,
 server:{host:'127.0.0.1',port:0,hmr:false},plugins:[{name:'recipient-test',configureServer(s){
   s.middlewares.use('/qa.html',(_,res)=>{res.setHeader('Content-Type','text/html')
     res.end('<meta charset=utf-8><div id=app></div><script type=module src="/qa.js"></script>')})
 },resolveId(id){if(id==='/qa.js')return id},load(id){if(id==='/qa.js')return entry}}]})
let browser
try {
 await server.listen()
 const origin='http://127.0.0.1:'+server.httpServer.address().port
 browser=await chromium.launch({channel:'chrome',headless:true,args:['--disable-background-networking','--disk-cache-dir='+path.join(cache,'browser')]})
 for(const [width,height] of [[1440,900],[844,390]]){
   const page=await browser.newPage({viewport:{width,height}})
   const errors=[], requests=[]
   page.on('pageerror',err=>{errors.push(err.message);console.error(err.message)})
   page.on('request',r=>{if(/secret-|hidden-card/i.test(r.url()))requests.push(r.url())})
   await page.route('**/*',r=>{
     const url=new URL(r.request().url())
     if(url.origin!==origin)return r.abort()
     if(url.pathname.startsWith('/api/site/media/'))return r.fulfill({path:'public/assets/l12/card-back-official-v3.webp'})
     if(url.pathname.startsWith('/api/')||url.pathname.includes('manifest.json'))return r.fulfill({json:{}})
     return r.continue()
   })
   if(process.env.L12_TEST_SHORT_CARDS==='1')
     await page.addInitScript(()=>localStorage.setItem('l12-battle-card-mode-v1','short'))
   await page.goto(origin+'/qa.html')
   const tile=page.locator('[data-card-instance-id="opaque"]').first()
   await tile.waitFor({timeout:15000})
   assert.equal(await page.locator('.board-viewport').getAttribute('data-card-view'),
     process.env.L12_TEST_SHORT_CARDS==='1'?'short':'full')
   const settle=()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true)))))
   const inspect=async()=>{
     await tile.dispatchEvent('mouseenter')
     if(width<900){
       const handle=page.locator('.mobile-card-inspector-handle')
       if(await handle.isVisible() && !await page.locator('.mobile-card-inspector').isVisible())await handle.dispatchEvent('click')
       assert(await page.locator('.mobile-card-inspector').isVisible())
     }
     await settle()
   }
   const checkHidden=async()=>{
     await settle()
     assert.equal(await tile.locator('.covered-card-back').count(),1)
     const markup=await page.evaluate(()=>document.body.innerHTML)
     assert(!/secret-|密牌|密文|hidden-card|type-tactic/i.test(markup),markup.match(/.{0,40}(secret-|密牌|密文|hidden-card|type-tactic).{0,40}/i)?.[0])
     assert.deepEqual(requests,[])
     return tile.evaluate(el=>el.outerHTML)
   }
   const results=[]
   let baseline
   for(const role of ['opponent','spectator','owner','referee']){
     for(const secret of ['A','B']){
       const start=await page.evaluate(()=>performance.now())
       await page.evaluate(args=>window.project(...args),[role,secret])
       await inspect()
       const actual=await checkHidden()
       baseline??=actual
       assert.equal(actual,baseline)
       const elapsed=await page.evaluate(()=>performance.now())-start
       results.push({role,secret,elapsedMs:Math.round(elapsed),html:actual,faceRequests:requests.slice()})
       if(evidence && secret==='A')await tile.screenshot({path:path.join(evidence,width+'-'+role+'.png')})
     }
   }
   for(const role of ['owner','referee']){
     await page.evaluate(role=>window.project(role,role,true),role)
     await inspect()
     await page.waitForFunction(()=>document.querySelector('[data-card-instance-id="opaque"] .card-name'))
     assert(requests.some(url=>url.includes('secret-'+role)))
     assert((await page.locator('body').innerText()).includes('密牌'+role))
     requests.length=0
     await page.evaluate(role=>window.project(role,'B'),role)
     await checkHidden()
   }
   await page.evaluate(()=>window.project('opponent','C'))
   await page.evaluate(()=>window.probe('placeholder'))
   await inspect()
   await checkHidden()
   await page.evaluate(()=>window.project('opponent','D'))
   await page.evaluate(()=>window.probe('prompt'))
   const choice=page.locator('[data-tutorial-choice="opaque"]').first()
   await choice.waitFor({state:'attached',timeout:3000})
   assert((await choice.innerText()).includes('对方后排左格'))
   await choice.dispatchEvent('mouseenter')
   await checkHidden()
   await page.evaluate(()=>window.probe('mill'))
   await page.waitForTimeout(640)
   await checkHidden()
   const back=page.locator('.opponent-hand .card-back').first()
   const crop=await back.evaluate(el=>{
     el.style.setProperty('width','112px','important')
     el.style.setProperty('height','128px','important')
     const s=getComputedStyle(el)
     return [s.backgroundPosition,s.backgroundSize,s.backgroundImage.includes('card-back-official-v3.webp')]
   })
   assert.deepEqual(crop,['50% 50%','cover',true])
   await page.evaluate(()=>window.probe('public'))
   await inspect()
   await page.waitForFunction(()=>document.querySelector('[data-card-instance-id="opaque"] .card-name'))
   assert(requests.some(url=>url.includes('secret-D')))
   if(evidence)fs.writeFileSync(path.join(evidence,width+'-matrix.json'),JSON.stringify({results,crop,publicRequest:requests},null,2))
   assert.deepEqual(errors,[])
   console.log('PASS',width,height,'8 concealed, 2 authorized, 2 revoked, placeholder, prompt, mill, hand back, public')
   await page.close()
 }
} finally {
 await browser?.close()
 await server.close()
}
