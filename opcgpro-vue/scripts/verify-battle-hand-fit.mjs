// Real desktop hand fans, public zones and both clock lanes. Check before
// locator actions can move the fan or scroll a covered target into view.
import assert from 'node:assert/strict'
import { existsSync } from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__'
assert.equal(new URL(base).hostname,'127.0.0.1')
const art = process.env.L12_CARD_ASSET_ROOT
const browser = await chromium.launch({ channel:'msedge', headless:true })

async function verify(width, height, count) {
  const page = await browser.newPage({ viewport:{width,height} })
  page.setDefaultTimeout(8000)
  const label = width+'×'+height+' / '+count
  try {
    await page.goto(base+'?canvas=1&field=full&rankedClock=1&trials=2&myTrials=2&markers=5&morale=8&active=5&action-fixture=1&hand='+count, {waitUntil:'domcontentloaded'})
    const cards = page.locator('.hand-card-wrap .card-tile')
    const trial = page.locator('.my-half .trial-card').nth(1)
    await trial.waitFor()
    await cards.first().waitFor()
    await page.waitForTimeout(500)
    assert.equal(await cards.count(),count,label)
    assert.equal(await page.locator('.opponent-hand .card-back').count(),count,label)
    assert.equal(await page.locator('.trial-card').count(),4,label)
    assert.equal(await page.locator('.board-player-clock').count(),2,label)
    const issues = await page.evaluate(() => {
      const errors = []
      const nodes = selector => [...document.querySelectorAll(selector)]
      const rect = el => el.getBoundingClientRect()
      const hit = (el,x,y) => {
        const b = rect(el)
        return el.contains(document.elementFromPoint(b.left + b.width*x,b.top + b.height*y))
      }
      const points = Array.from({length:19},(_,i)=>(i+1)/20)
      const zones = nodes('.trial-card,.board-player-clock')
      for (const zone of zones) {
        const b = rect(zone)
        if (!b.width || !b.height || b.left<0 || b.right>innerWidth || b.top<0 || b.bottom>innerHeight)
          errors.push('zone clipped '+zone.className)
        if (zone.matches('.trial-card') && !points.every(x => points.every(y => hit(zone,x,y))))
          errors.push('trial blocked '+zone.title)
        for (const card of nodes('.l12-hand > .card-back,.hand-card-wrap .card-tile')) {
          const c = rect(card)
          if (c.bottom>b.top && c.top<b.bottom && c.left<b.right && c.right>b.left)
            errors.push('fan overlaps '+zone.className)
        }
      }
      for (const tile of nodes('.hand-card-wrap .card-tile')) {
        if (!hit(tile,.16,.5)) errors.push('hand edge blocked')
        const power = tile.querySelector('.card-power')
        if (power) {
          const text = document.createRange()
          text.selectNodeContents(power)
          const b = text.getBoundingClientRect()
          if (!tile.contains(document.elementFromPoint(b.left+.9*b.width,b.top+.5*b.height)))
            errors.push('power obscured '+power.innerText)
        }
      }
      if (innerHeight<600) {
        for (const sel of ['.record-log h3','.resource-faction-action','.l12-actions button','.l12-phase-track .active']) {
          const el = document.querySelector(sel)
          const font = parseFloat(getComputedStyle(el).fontSize)*rect(el).width/el.offsetWidth
          if (font<10 || el.scrollWidth>el.clientWidth+1) errors.push(sel+' '+font)
        }
      }
      return errors
    })
    assert.deepEqual(issues,[],label)
    // Real pointer travel across both faces. Check focus and clicks separately:
    // the right edge next to the fan must never select a hand card.
    for (const face of await page.locator('.trial-card').all()) {
      const box = await face.boundingBox()
      const title = await face.getAttribute('title')
      for (const x of [.07,.5,.93]) {
        await page.mouse.move(box.x+box.width*x,box.y+box.height*.5)
        await page.locator('.left-rail').getByText(title,{exact:true}).first().waitFor()
        await page.mouse.click(box.x+box.width*x,box.y+box.height*.5)
        assert.equal(await page.locator('.hand-card-wrap.selected').count(),0,label)
      }
    }
    const title = await trial.getAttribute('title')
    const b = await trial.boundingBox()
    await page.mouse.click(b.x+b.width/2,b.y+b.height/2)
    await page.locator('.left-rail').getByText(title,{exact:true}).first().waitFor()
    const first = await cards.first().boundingBox()
    await page.mouse.click(first.x+first.width*.16,first.y+first.height/2)
    await page.locator('.hand-card-wrap.selected').waitFor()
    await page.locator('.my-half .formation-slot').nth(5).click()
    assert.equal(await page.evaluate(()=>window.__sentCommands?.at(-1)?.command?.type),'playCard',label)
    console.log('PASS',label)
  } finally { await page.close() }
}
async function verifySecondTrial(width,height,count,clock,gm) {
  const page = await browser.newPage({ viewport:{width,height} })
  page.setDefaultTimeout(4500)
  await page.route('**/*', r => {
    const u = new URL(r.request().url())
    if (art && /^\/card-assets\/(?:card-assets\.manifest\.json|cards\/[\w\-./]+)$/.test(u.pathname)) {
      const file = path.join(art,u.pathname.slice(13))
      if (existsSync(file)) return r.fulfill({path:file})
    }
    return u.origin === new URL(base).origin && !u.pathname.startsWith('/api/') ? r.continue() : r.abort()
  })
  const label = [width,height,count,clock,gm].join('/')
  try {
    await page.goto(base+'?canvas=1&field=full&trials=2&myTrials=2&action-fixture=1&hand='+count+
      (clock?'&rankedClock=1':'')+(gm?'&gm=1':''), {waitUntil:'domcontentloaded'})
    await page.locator('.my-half .trial-card').nth(1).waitFor()
    await page.evaluate(()=>{
      const game=window.__l12State.game, me=game.players[game.you]
      Object.assign(me.master,{masterId:'S02-06M2',masterName:'安格斯·麦·奥格'})
      const [a,b]=me.specialZones.trials
      Object.assign(a,{cardId:'S02-06S6',trialProgress:8,trialCompleted:true})
      Object.assign(b,{cardId:'ST06-S1',name:'天空之城',trialProgress:7,trialCompleted:false,
        abilities:[{id:'completeTrial',label:'完成试炼',enabled:false}]})
      game.revision++
    })
    await page.waitForTimeout(450)
    const second=page.locator('.my-half .trial-card').nth(1)
    const blocked=await second.evaluate(el=>{
      const r=el.getBoundingClientRect(), blocked=new Set()
      for(let i=1;i<20;i++) for(let j=1;j<20;j++){
        const top=document.elementFromPoint(r.left+r.width*i/20,r.top+r.height*j/20)
        if(!el.contains(top)) blocked.add(top?.className)
      }
      return [...blocked]
    })
    assert.deepEqual(blocked,[],label)
    const first=await page.locator('.hand-card-wrap .card-tile').first().boundingBox()
    if (!gm) {
      await page.mouse.click(first.x+first.width*.16,first.y+first.height*.5)
      await page.locator('.hand-card-wrap.selected').first().waitFor()
    } else await page.mouse.move(first.x+3,first.y+10)
    const medal=await second.locator('.trial-progress').boundingBox()
    const x=medal.x+medal.width*.5,y=medal.y+medal.height*.5
    await page.mouse.move(x,y,{steps:6})
    await page.mouse.click(x,y)
    const action=page.locator('.faction-effect-actions [data-tutorial-card-instance="trial-showcase-my-2"][data-tutorial-ability="completeTrial"]')
    await action.waitFor()
    const image=page.locator('.trial-ability-dialog > .l12-card-image')
    // CardImage replaces the initial placeholder asynchronously. Wait for the
    // resolved landscape source before decoding, including with a cold cache.
    if (art) {
      await page.waitForFunction(async ()=>{
        const el=document.querySelector('.trial-ability-dialog > .l12-card-image img')
        if (!el?.complete || !el.currentSrc.includes('/ST06-S1/') || el.naturalWidth<=el.naturalHeight) return false
        const source=el.currentSrc
        // A board-size preview can be upgraded while decode is in flight.
        try { await el.decode() } catch { return false }
        return el.isConnected && el.currentSrc===source
      })
    }
    const frame=await image.boundingBox()
    assert(Math.abs(frame.width/frame.height - 1752/1255)<.02,label)
    assert(await action.isDisabled(),label)
    await page.evaluate(()=>{
      const game=window.__l12State.game, zone=game.players[game.you].specialZones
      const [a,b]=zone.trials
      zone.trials=[a,{...b,trialProgress:8,abilities:[{...b.abilities[0],enabled:true}]}]
      game.revision++
    })
    await action.click()
    const sent=await page.evaluate(()=>window.__sentCommands.map(item=>item.command).filter(Boolean))
    assert.equal(sent.length,1,label+JSON.stringify(sent))
    assert.equal(sent[0].cardInstanceId,'trial-showcase-my-2',JSON.stringify(sent))
    assert.equal(sent[0].ability,'completeTrial',JSON.stringify(sent))
    console.log('PASS second trial',label)
  } finally {await page.close()}
}
try {
  for (const n of Array.from({length:20},(_,i)=>i+1)) await verify(1280,720,n)
  for (const size of [[1280,400,20],[1280,500,12],[1366,768,15],[1600,1200,16],[1920,1080,15],[3440,1440,20]])
    await verify(...size)
  for (const [w,h] of [[1280,720],[1600,900]]) for (const n of [11,12,20])
    for (const gm of [false,true]) for (const timed of [false,true]) await verifySecondTrial(w,h,n,timed,gm)
} finally {await browser.close()}
