import assert from 'node:assert/strict'
import path from 'node:path'
import {createRequire} from 'node:module'
import {existsSync} from 'node:fs'

const {chromium} = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5193/__l12_battle_preview__'
assert.equal(new URL(base).hostname,'127.0.0.1')
const output = process.env.L12_SESSION_OUT
const art = process.env.L12_SESSION_ART
const browser = await chromium.launch({channel:'msedge',headless:true})
let checks = 0
try {
  const page = await browser.newPage({hasTouch:true})
  page.setDefaultTimeout(4500)
  const faults = []
  page.on('pageerror',e=>faults.push(e.message))
  await page.route('**/*',route=>{
    const u = new URL(route.request().url())
    if (art && /^\/card-assets\/(?:card-assets\.manifest\.json|cards\/[\w\-\./]+)$/.test(u.pathname)) {
      const file = path.join(art,u.pathname.slice(13))
      if (existsSync(file)) return route.fulfill({path:file})
    }
    return u.hostname==='127.0.0.1'?route.continue():route.abort()
  })
  const dialog = page.locator('.battle-session[open]')
  const accept = dialog.locator('.dialog-accept')
  const cancel = dialog.locator('.dialog-decline')
  const leave = page.locator('.battle-route-controls .balanced-copy-button')
  const surrender = page.locator('.battle-route-controls .surrender')
  const sent = () => page.evaluate(()=>window.__sentCommands.filter(c=>['gameAction','leaveRoom','teamAction'].includes(c.type)))
  for(const [width,height] of [[1280,720],[844,390],[390,844],[568,320],[320,568],[1600,900]]){
    const mobile = width < 1000
    const hit = async el => mobile?el.tap():el.click()
    async function snap(name){
      if(!output)return
      await page.mouse.move(1,1)
      await page.screenshot({path:path.join(output,width+'-'+name+'.jpg'),quality:92})
    }
    async function inspect(title){
      await dialog.waitFor()
      assert.equal(await dialog.locator('h2').innerText(),title)
      assert(await cancel.evaluate(el=>document.activeElement===el))
      for(const el of [cancel,accept,dialog.locator('h2'),dialog.locator('p')]) {
        const r = await el.boundingBox()
        assert(r&&r.x>=-.5&&r.y>=-.5&&r.x+r.width<=width+.5&&r.y+r.height<=height+.5,title+' fit '+JSON.stringify(r))
        assert(await el.evaluate(el=>el.clientWidth+1>=el.scrollWidth))
      }
      assert.equal(await dialog.count(),1)
    }
    await page.setViewportSize({width,height})
    await page.goto(base+'?canvas=1&rankedClock=1&hand=5'+(mobile?'&mobile=1':''))
    await page.locator('.formation-slot').first().waitFor()
    await page.evaluate(()=>window.__l12State.recoveryPhase='snapshot-acknowledged')
    await hit(surrender)
    await inspect('确定投降？')
    await snap('surrender')
    await page.keyboard.press('Escape')
    await dialog.waitFor({state:'hidden'})
    assert.deepEqual(await sent(),[])
    await hit(leave)
    await inspect('返回大厅？')
    await snap('leave')
    await page.keyboard.press('Enter')
    await dialog.waitFor({state:'hidden'})
    assert.deepEqual(await sent(),[])
    checks+=2

    await hit(surrender)
    // The shared fixture restores online/no-pending every 200 ms. Check this
    // projected pending choice during Vue's immediate render, before its reset.
    const interrupted = await page.evaluate(async()=>{
      const s=window.__l12State
      s.pendingAction=true
      s.status='offline'
      s.recoveryPhase='disconnected'
      await Promise.resolve()
      return document.querySelector('.board-unavailable-veil')?.innerText
    })
    assert.match(interrupted,/上次操作尚未确认.*核对/)
    await dialog.waitFor({state:'hidden'})
    const veil=page.locator('.board-unavailable-veil')
    await veil.waitFor()
    assert.match(await veil.innerText(),/正在恢复连接/)
    assert(await surrender.isDisabled())
    await snap('reconnect')
    for(const phase of ['session-claimed','snapshot-received','snapshot-mismatch']){
      await page.evaluate(phase=>{window.__l12State.recoveryPhase=phase},phase)
      assert.match(await veil.innerText(),/正在同步对局/)
    }
    await snap('sync')
    await page.evaluate(()=>{Object.assign(window.__l12State,{status:'online',recoveryPhase:'snapshot-acknowledged',pendingAction:false})})
    await veil.waitFor({state:'hidden'})
    assert.deepEqual(await sent(),[])
    checks+=2

    await hit(surrender)
    await hit(accept)
    await dialog.waitFor({state:'hidden'})
    const only=await sent()
    assert.equal(only.length,1)
    assert.equal(only[0].command.type,'surrender')
    checks++

    await page.evaluate(()=>{
      const s=window.__l12State
      window.__sentCommands=[]
      s.pendingAction=false
      s.spectating=true
      s.room.tournamentCode='TEST'
    })
    assert(await surrender.isHidden())
    await hit(leave)
    await inspect('结束观战？')
    assert.equal(await accept.innerText(),'返回赛事')
    await snap('spectator')
    await hit(cancel)
    assert.deepEqual(await sent(),[])
    await hit(leave)
    await hit(accept)
    assert.equal((await sent()).filter(t=>t.type==='leaveRoom').length,1)
    checks++
    console.log('session passed',width,height)
  }

  // A previously teleported card picker must never obscure recovery or accept
  // input while the board has lost its authoritative state.
  for (const [width,height] of [[1280,720],[844,390],[390,844]]){
    await page.setViewportSize({width,height})
    await page.goto(base+'?canvas=1&card-choice=1'+(width<1000?'&mobile=1':''))
    await page.locator('.l12-prompt-overlay').waitFor()
    await page.evaluate(()=>{window.__l12State.recoveryPhase='disconnected'})
    await page.locator('.board-unavailable-veil').waitFor()
    assert(await page.evaluate(()=>!!document.elementFromPoint(innerWidth/2,innerHeight/2)?.closest('.board-unavailable-veil')))
    if(output)await page.screenshot({path:path.join(output,width+'-offline-choice.jpg'),quality:92})
    await page.touchscreen.tap(width/2,height/2)
    assert.deepEqual(await sent(),[])
    await page.evaluate(()=>{window.__l12State.recoveryPhase='snapshot-acknowledged'})
    await page.locator('.board-unavailable-veil').waitFor({state:'hidden'})
    assert(await page.locator('.l12-prompt-overlay').isVisible())
    checks++
  }
  await page.setViewportSize({width:1600,height:900})
  await page.goto(base+'?canvas=1')
  await page.locator('.formation-slot').first().waitFor()
  await page.evaluate(()=>{
    const s=window.__l12State,g=s.game
    s.recoveryPhase='snapshot-acknowledged'
    g.variant={variantId:'deity',seats:[0,1],cities:[null,null],armor:[[],[]],sharedAvailable:false}
    s.teamFrame={matchId:g.matchId,roomCode:s.room.roomCode,me:g.you,teammate:'南星',offsetMs:0,
      state:{revision:2,owner:null,ownerUntil:null,offerBy:null,offerUntil:null,notice:null}}
  })
  await surrender.click()
  assert.equal(await dialog.locator('h2').innerText(),'发起投降？')
  await accept.click()
  const vote=await sent()
  assert.equal(vote.length,1)
  assert.equal(vote[0].operation,'offer')
  checks++
  for(const answer of ['decline','accept','timeout']){
    await page.evaluate(kind=>{
      const s=window.__l12State
      window.__sentCommands=[]
      const prev=s.teamFrame.state
      Object.assign(prev,{revision:prev.revision+1,offerBy:1,offerUntil:new Date(Date.now()+(kind==='timeout'?800:18000)).toISOString()})
    },answer)
    await dialog.waitFor()
    assert.match(await dialog.innerText(),/同意投降/)
    assert(await cancel.evaluate(el=>el===document.activeElement))
    if(answer==='decline'){
      if(output)await page.screenshot({path:path.join(output,'1600-vote.jpg'),quality:92})
      await page.evaluate(()=>{window.__l12State.recoveryPhase='disconnected'})
      await page.locator('.board-unavailable-veil').waitFor()
      assert(await dialog.isHidden())
      assert.deepEqual(await sent(),[])
      await page.evaluate(()=>{window.__l12State.recoveryPhase='snapshot-acknowledged'})
      await dialog.waitFor()
      assert(await cancel.evaluate(el=>el===document.activeElement))
      checks++
      await page.keyboard.press('Escape')
    }else if(answer==='accept')await accept.click()
    await dialog.waitFor({state:'hidden'})
    const ops=(await sent()).map(c=>c.operation).filter(op=>op!=='refresh')
    assert.deepEqual(ops,answer==='timeout'?[]:[answer])
    checks++
  }
  assert.deepEqual(faults,[])
  console.log('Battle session passed',checks,'cases')
} finally {await browser.close()}
