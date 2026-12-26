import assert from 'node:assert/strict'
import { createRequire } from 'node:module'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5193/__l12_battle_preview__'
const browser = await chromium.launch({channel:'msedge',headless:true})
const errors = []
let checks = 0
try {
  const page = await browser.newPage({hasTouch:true})
  page.setDefaultTimeout(3600)
  page.on('pageerror', err => errors.push(err.message))
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    const assets = process.env.L12_TURN_ART
    if(assets && url.pathname.endsWith('/card-assets.manifest.json'))return route.fulfill({path: assets+'/card-assets.manifest.json'})
    if(assets && url.pathname.startsWith('/card-assets/cards/') && !url.pathname.includes('..'))
      return route.fulfill({path: assets+url.pathname.slice(12)})
    return url.hostname==='127.0.0.1' ? route.continue() : route.abort()
  })
  const band = page.locator('.turn-handoff')
  const load = async (width,height,query='')=>{
    await page.setViewportSize({width,height})
    await page.goto(base+'?canvas=1&field=full&morale=5&hand=6'+(width<1000?'&mobile=1':'')+query)
    await page.locator('.formation-slot').first().waitFor()
    await page.evaluate(()=>{
      const game=window.__l12State.game
      game.players[0].name='北辰'; game.players[1].name='长河'
      game.players[0].faction='tianting'; game.players[1].faction='taiyangcheng'
      game.turnSerial=13
    })
    await page.waitForTimeout(180)
    assert.equal(await band.count(),0,'Existing turns are historical')
  }
  const deliver = (actor, mode = '')=>page.evaluate(({actor, mode})=>{
    const state=window.__l12State
    const game=state.game
    const seq=Math.max(...game.recentEvents.map(item=>item.sequence),0)+1
    game.activePlayer=actor
    game.revision++
    if(mode==='match')game.matchId+='-other'
    if(mode==='closed')game.phase='GameOver'
    if(mode==='opening')game.phase='Mulligan'
    if(mode==='blocked') game.waitingPrompt={kind:'response',playerIndex:1,playerName:'长河'}
    if(mode==='recovery') state.recoveryPhase='snapshot-received'
    if(mode==='resumed') state.recoveryPhase='snapshot-acknowledged'
    game.turnSerial++
    game.round=8
    const event={sequence:seq,playerIndex:actor,type:'turn-start',text:'第 8 回合',cards:[],
      playerLogGroupId:'turn:'+(game.turnSerial-(mode==='obsolete'?2:0))}
    game.recentEvents=[...game.recentEvents,event]
  },{actor,mode})
  async function verify(text,crest,filename) {
    await band.waitFor()
    await page.waitForTimeout(420)
    assert.equal(await band.locator('strong').innerText(),text)
    assert.equal(await band.locator('span').innerText(),'第 8 回合')
    assert.equal(await page.locator('.kind-turn-start').count(),0)
    const result=await band.evaluate(el=>{
      const r=el.querySelector('.band').getBoundingClientRect()
      const board=el.closest('.felt-board').getBoundingClientRect()
      return {
        centred: Math.abs((r.left+r.right-board.right-board.left)/2)<2 && Math.abs((r.top+r.bottom-board.top-board.bottom)/2)<2,
        usable: r.top>=0 && r.left>=0 && r.right<=innerWidth+1 && r.bottom<=innerHeight+1,
        icons:[...el.querySelectorAll('img')].filter(i=>i.naturalWidth).map(i=>i.getAttribute('src')),
        blocked:el.contains(document.elementFromPoint((r.left+r.right)/2,(r.top+r.bottom)/2))
      }
    })
    assert.deepEqual(result,{centred:true,usable:true,icons:Array(2).fill('/brand/faction-'+crest+'.png'),blocked:false})
    if(process.env.L12_TURN_OUT) await page.screenshot({path:process.env.L12_TURN_OUT+'/'+filename+'.jpg',quality:94})
    checks++
  }
  for(const [w,h] of [[1280,720],[844,390],[568,320],[390,844]]) {
    await load(w,h)
    await deliver(0)
    await verify('我方回合','tianting',w+'-mine')
    await band.waitFor({state:'detached'})
    await page.evaluate(()=>{
      const g=window.__l12State.game
      g.recentEvents=g.recentEvents.map(e=>({...e}));g.revision++
    })
    await page.waitForTimeout(100)
    assert.equal(await band.count(),0,'A repeated sequence is not a new turn')
    await deliver(1)
    await verify('对方回合','taiyangcheng',w+'-opponent')
  }
  await load(1280,720,'&spectator=1')
  await deliver(1)
  await verify('长河回合','taiyangcheng','1280-spectator')
  await load(1280,720)
  for(const mode of ['blocked','recovery','resumed','match','obsolete']){
    await deliver(1,mode)
    await page.waitForTimeout(160)
    assert.equal(await band.count(),0,mode)
    await page.evaluate(()=>{window.__l12State.game.waitingPrompt=null})
    await page.waitForTimeout(120)
    assert.equal(await band.count(),0,mode+' after waiting')
    checks++
  }
  await deliver(1)
  await band.waitFor()
  await page.evaluate(()=>{window.__l12State.game.waitingPrompt={kind:'response',playerIndex:1,playerName:'长河'}})
  await band.waitFor({state:'detached',timeout:500})
  checks++
  // Phase and action announcements share an existing queue. A choice arriving
  // before the turn cue is played must retire it instead of replaying later.
  await load(1280,720)
  await page.evaluate(()=>{
    const g=window.__l12State.game
    g.recentEvents=[...g.recentEvents,{sequence:101,type:'phase',text:'执行结束阶段',playerIndex:0,cards:[]}]
  })
  await page.locator('.kind-turn-end').waitFor()
  await deliver(1)
  await page.evaluate(()=>{window.__l12State.game.waitingPrompt={kind:'response',playerIndex:1,playerName:'长河'}})
  await page.waitForTimeout(120)
  await page.evaluate(()=>{window.__l12State.game.waitingPrompt=null})
  await page.waitForTimeout(860)
  assert.equal(await band.count(),0,'Never replay an interrupted turn cue')
  checks++
  for(const stage of ['closed','opening']){
    await load(1280,720)
    await deliver(0,stage)
    await page.waitForTimeout(200)
    assert.equal(await band.count(),0,stage)
    checks++
  }
  await load(1600,900)
  await page.evaluate(()=>{
    const g=window.__l12State.game
    g.players.push(...g.players.map((p,i)=>({...p,name:'成员'+i,playerIndex:i+2,field:[[null,null,null],[null,null,null]],hand:[]})))
    g.variant={variantId:'fury',seats:[0,1,0,1],cities:[null,null],armor:[[],[],[],[]],sharedAvailable:false}
  })
  await page.locator('.board-viewport[data-variant]').waitFor()
  await deliver(2)
  await verify('我方回合','tianting','1600-team')
  assert.equal(await page.locator('.l12-phase-track.active-my').count(),1)
  assert.match(await page.locator('.turn-divider').last().innerText(),/我方回合/)
  await load(1280,720)
  await page.evaluate(()=>{document.documentElement.dataset.l12Animation='off'})
  await deliver(0)
  await band.waitFor()
  assert.equal(await band.locator('.band').evaluate(el=>getComputedStyle(el).animationName),'none')
  checks++
  assert.deepEqual(errors,[])
  console.log('Turn handoff passed:',checks,'cases')
} finally {await browser.close()}
