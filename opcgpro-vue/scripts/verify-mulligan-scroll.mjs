// Run against preview-l12-battle-layout.mjs. Real input must reach the detail
// scrollport without toggling mulligan cards or moving the candidate strip.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
import { existsSync } from 'node:fs'
import path from 'node:path'
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const url = new URL(process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(url.hostname, '127.0.0.1')
const browser = await chromium.launch({ channel: 'msedge', headless: true })
const sizes = [[1600,900],[1280,720],[1280,400],[2560,1080],[844,390],[390,844],[568,320],[320,568],[390,844,'landscape']]
const failed = []
async function verify([width,height,orientation='auto']) {
  const mobile = width < 1000
  const label = [width,height,orientation].join('-')
  const page = await browser.newPage({viewport:{width,height},hasTouch:mobile,isMobile:mobile})
  page.setDefaultTimeout(4500)
  page.on('pageerror', err=>failed.push([label,err.message]))
  await page.route('**/*', route=>{
    const u = new URL(route.request().url())
    if (process.env.L12_CARD_ASSET_ROOT && /^\/card-assets\/(?:card-assets\.manifest\.json|cards\/[\w\-./]+)$/.test(u.pathname)) {
      const file = path.join(process.env.L12_CARD_ASSET_ROOT,u.pathname.slice(13))
      if (existsSync(file)) return route.fulfill({path:file})
    }
    return u.origin===url.origin && !u.pathname.startsWith('/api/') ? route.continue() : route.abort()
  })
  await page.addInitScript(o=>localStorage.setItem('l12-battle-orientation-v1',o),orientation)
  try {
    await page.goto(url+'?canvas=1&field=full&opening-fixture=1&opening-phase=Mulligan&hand=6'+(mobile?'&mobile=1':''),{waitUntil:'domcontentloaded'})
    const cards = page.locator('.mulligan-card')
    const strip = page.locator('.mulligan-card-row')
    const detail = page.locator(mobile?'.mobile-card-detail-body':'.card-inspector-floating .card-inspector')
    const selected = () => page.locator('.mulligan-card.selected').count()
    const action = async el=>mobile ? await el.tap() : await el.click()
    await cards.first().waitFor()
    await page.evaluate(()=>{
      const game=window.__l12State.game
      for (const card of game.players[game.you].hand.slice(0,2))
        card.effectText='触发时，选择一张军团牌，然后执行效果。\n'.repeat(35)+'说明末行'
      game.revision++
    })
    await action(cards.first())
    if (mobile) await action(page.locator('.mobile-card-inspector-handle-global'))
    await detail.waitFor()
    await page.waitForTimeout(420)
    assert.equal(await selected(),1)
    const origin = await strip.evaluate(e=>e.scrollLeft)
    const range = await detail.evaluate(e=>e.scrollHeight-e.clientHeight)
    assert(range>5, 'fixture does not overflow')
    const rect = await detail.boundingBox()
    if (!mobile) {
      assert(rect.x+rect.width <= width*.175 && rect.y>=0 && rect.y+rect.height<=height,'detail outside reserved lane')
      assert(rect.width>=width*.14 || rect.width>=160,'undersized detail')
    }
    const x=rect.x+rect.width*.5, y=rect.y+rect.height*.5
    assert(await detail.evaluate((e,[x,y])=>e.contains(document.elementFromPoint(x,y)),[x,y]),'blocked detail')
    const rotated = await page.evaluate(()=>document.documentElement.dataset.l12Rotated==='true')
    const cdp = mobile ? await page.context().newCDPSession(page) : null
    async function move(dir) {
      if (!mobile) {
        await page.mouse.move(x,y)
        await page.mouse.wheel(0,dir*(range+200))
        return
      }
      const send=(type,r)=>cdp.send('Input.dispatchTouchEvent',{type,touchPoints:r===undefined ? [] : [{
        x:rotated?x-dir*rect.width*r:x, y:rotated?y:y+dir*rect.height*r
      }]})
      await send('touchStart',.37)
      for (const r of [.28,.2,.1,0,-.1,-.2,-.28,-.37]) await send('touchMove',r)
      await send('touchEnd')
    }
    for (const direction of [1,-1]) {
      let top = await detail.evaluate(e=>e.scrollTop)
      for (let k=0;k<16;k++) {
        await move(direction)
        await page.waitForTimeout(240)
        const next = await detail.evaluate(e=>e.scrollTop)
        assert((next-top)*direction>0,'scroll stuck '+top+' / '+range)
        top = next
        if (direction===1 ? top>=range-2 : top<=2) break
      }
      assert(direction===1 ? top>=range-2 : top<=2,'unreachable scroll limit')
      if (direction===1) {
        const readable=await detail.evaluate(el=>{
          const text=el.querySelector('.l12-effect-body')
          const r=document.createRange()
          r.selectNodeContents(text)
          const last=[...r.getClientRects()].at(-1)
          return last && text.innerText.includes('说明末行') && el.contains(document.elementFromPoint(last.x+last.width/2,last.y+last.height/2))
        })
        assert(readable,'end of effect is obscured')
      }
      if (process.env.L12_MULLIGAN_SHOTS) await page.screenshot({path:path.join(process.env.L12_MULLIGAN_SHOTS,label+'-'+direction+'.jpg')})
      assert.equal(await selected(),1)
      assert.equal(await strip.evaluate(e=>e.scrollLeft),origin)
    }
    if (mobile) {
      await action(page.locator('.mobile-card-inspector header button'))
      await detail.waitFor({state:'hidden'})
    } else {
      await move(1)
      await page.waitForTimeout(170)
      await cards.nth(1).hover()
      await page.waitForTimeout(150)
      assert.equal(await detail.evaluate(e=>e.scrollTop),0,'stale scroll offset')
    }
    await action(cards.nth(1))
    assert.equal(await selected(),2)
    assert(await page.locator('[data-tutorial-action="confirm-mulligan"]').isEnabled())
    await action(cards.first())
    assert.equal(await selected(),1)
    assert.equal(await page.evaluate(()=>window.__sentCommands.filter(c=>c.type==='gameAction').length),0)
    console.log('PASS',label,range)
    if (!mobile) await verifySharedInspector(page,label)

  } catch (err) {
    console.log('FAIL',label,err.message.slice(0,250))
    failed.push([label,err.message.slice(0,160)])
  } finally { await page.close() }
}
// The teleported rail must keep its scroll events in other modal dialogs
// without consuming the draft and full-row ordering controls above it.
async function verifySharedInspector(page,label) {
  for (const [kind,query,target,fullScreen] of [
    ['master','','.my-half .mini-master'],
    ['grave','','.my-half .pile.graveyard'],
    ['pick','card-choice=1&choice-count=20&mixed-orientation=1','.prompt-card-candidate'],
    ['split','order-direction-fixture=split-top-bottom','.placement-row .prompt-card-candidate'],
    ['draft','disaster-choice=1&choice-count=20','.disaster-stage .draft-option',true],
    ['order','order-direction-fixture=all-top-bottom','.order-stage .prompt-card-candidate',true],
  ]) {
    await page.goto(url+'?canvas=1&field=full&hand=6&'+query,{waitUntil:'domcontentloaded'})
    await page.locator('.formation-slot').first().waitFor()
    await page.evaluate(kind=>{
      const g=window.__l12State.game
      const me=g.players[g.you]
      // Short effects now fit beside the thumbnail. Use real overflowing content
      // for each inspector source, without changing rail height or hit targets.
      const longEffect='触发时，选择一张军团牌，然后执行效果。\n'.repeat(45)+'说明末行'
      if (kind==='draft') g.phase='DisasterPreparation'
      if (kind==='master') me.master.effectText=longEffect
      if (kind==='grave') me.graveyard=me.hand.slice(0,3).map(card=>({...card,instanceId:'grave-'+card.instanceId,effectText:longEffect}))
      if (kind==='split') me.hand.forEach(card=>{card.effectText=longEffect})
      if (kind==='pick') {
        const data=g.prompts[0].data
        for (const key of Object.keys(data)) if (key.endsWith(':effect')) data[key]=longEffect
      }
      g.revision++
    },kind)
    await page.waitForTimeout(310)
    const trigger=page.locator(target).first()
    if (kind==='master'||kind==='grave') {
      await trigger.click()
      await page.locator(kind==='master'?'.master-dialog .l12-card-image':'.graveyard-card-entry .card-tile').first().hover()
    } else await trigger.hover()
    await page.waitForTimeout(260)
    const rail=page.locator('.card-inspector-floating .card-inspector')
    if (fullScreen) {
      assert(await trigger.evaluate(el=>{
        const b=el.getBoundingClientRect()
        return el.contains(document.elementFromPoint(b.x+b.width/2,b.y+b.height/2))
      }),kind+' must stay above the inspector')
    } else {
      await rail.waitFor()
      assert(await rail.evaluate(el=>{
        const b=el.getBoundingClientRect()
        return ![...document.querySelectorAll('.l12-prompt-overlay button, .master-dialog button, .graveyard-window button')].some(button=>{
          const c=button.getBoundingClientRect()
          return c.width && c.height && c.right>b.left && c.left<b.right && c.top<b.bottom && c.bottom>b.top
        })
      }),kind+' overlaps a decision')
      const metrics=await rail.evaluate(el=>[el.clientHeight,el.scrollHeight,el.innerText.includes('说明末行')])
      assert(metrics[2] && metrics[1]>metrics[0]+5,kind+' long effect missing or not overflowing '+JSON.stringify(metrics))
      const b=await rail.boundingBox()
      await page.mouse.move(b.x+b.width/2,b.y+b.height/2)
      await page.mouse.wheel(0,760)
      await page.waitForFunction(el=>el.scrollTop>0,await rail.elementHandle())
    }
    console.log('PASS',label,kind)
  }
}
try {
  await Promise.all([0,1].map(async lane=>{for(const size of sizes.filter((s,i)=>i%2===lane)) await verify(size)}))
  assert.deepEqual(failed,[])
} finally { await browser.close() }
