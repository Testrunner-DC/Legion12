// Real desktop hand fans, public zones and both clock lanes. Check before
// locator actions can move the fan or scroll a covered target into view.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__'
const browser = await chromium.launch({ channel:'msedge', headless:true })

async function verify(width, height, count) {
  const page = await browser.newPage({ viewport:{width,height} })
  page.setDefaultTimeout(8000)
  const label = width+'×'+height+' / '+count
  try {
    await page.goto(base+'?canvas=1&field=full&rankedClock=1&trials=2&myTrials=1&markers=5&morale=8&active=5&action-fixture=1&hand='+count, {waitUntil:'domcontentloaded'})
    const cards = page.locator('.hand-card-wrap .card-tile')
    const trial = page.locator('.opponent-half .trial-card').nth(1)
    await trial.waitFor()
    await cards.first().waitFor()
    await page.waitForTimeout(500)
    assert.equal(await cards.count(),count,label)
    assert.equal(await page.locator('.opponent-hand .card-back').count(),count,label)
    assert.equal(await page.locator('.trial-card').count(),3,label)
    assert.equal(await page.locator('.board-player-clock').count(),2,label)
    const issues = await page.evaluate(() => {
      const errors = []
      const nodes = selector => [...document.querySelectorAll(selector)]
      const rect = el => el.getBoundingClientRect()
      const hit = (el,x,y) => {
        const b = rect(el)
        return el.contains(document.elementFromPoint(b.left + b.width*x,b.top + b.height*y))
      }
      const zones = nodes('.trial-card,.board-player-clock')
      for (const zone of zones) {
        const b = rect(zone)
        if (!b.width || !b.height || b.left<0 || b.right>innerWidth || b.top<0 || b.bottom>innerHeight)
          errors.push('zone clipped '+zone.className)
        if (zone.matches('.trial-card') && ![.2,.5,.8].every(x => [.2,.5,.8].every(y => hit(zone,x,y))))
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
try {
  for (const n of [8,11,12,13,14,15,16,17,18,19,20]) await verify(1280,720,n)
  for (const size of [[1280,400,20],[1280,500,12],[1366,768,15],[1600,1200,16],[1920,1080,15],[3440,1440,20]])
    await verify(...size)
} finally { await browser.close() }
