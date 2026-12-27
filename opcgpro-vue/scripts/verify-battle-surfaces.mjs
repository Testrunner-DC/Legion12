// Run with preview-l12-battle-layout.mjs and local card assets. No live matches.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
import { existsSync } from 'node:fs'
import path from 'node:path'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = new URL(process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(base.hostname, '127.0.0.1')
const art = process.env.L12_CARD_ASSET_ROOT
const browser = await chromium.launch({ channel: 'msedge', headless: true })
const errors = []
const sizes = [[1600,900],[1280,720],[844,390],[390,844],[568,320],[320,568],[390,844,'landscape']]
const routes = ['.surrender', '.balanced-copy-button']
const inspectors = [
  ['master', '.my-half .mini-master', '.master-minimized button'],
  ['faction', '.my-half .resource-faction-action', '.faction-minimized-bar button'],
  ['graveyard', '.my-half .pile.graveyard', '.graveyard-minimized button']
]
const readyFor = {
  choice: '.prompt-choices', many: '.prompt-card-candidate', target: '.board-target-controls',
  cost: '.resource-payment-controls', ordered: '.order-stage', sort: '.placement-row',
  guard: '.master-defense', support: '.support-defense', draft: '.disaster-stage', mulligan: '.mulligan-stage',
  library: '.library-stage'
}
const decisions = {
  library: 'card-choice=1&choice-count=6',
  choice: 'option-fixture=1', many: 'card-choice=1&choice-count=20&mixed-orientation=1',
  target: 'board-target=1', cost: 'morale-payment=1&payment-actions=1',
  ordered: 'order-direction-fixture=all-top-bottom', sort: 'order-direction-fixture=split-top-bottom', guard: 'defense=1',
  support: 'support=1', draft: 'disaster-choice=1&choice-count=20',
  mulligan: 'opening-fixture=1&opening-phase=Mulligan'
}
let count = 0
async function check([width,height,mode='auto']) {
  const mobile = width < 1000
  const id = [width,height,mode].join('/')
  const page = await browser.newPage({ viewport: {width,height}, isMobile:mobile, hasTouch:mobile })
  page.setDefaultTimeout(4000)
  page.on('pageerror', e => errors.push([id, e.message]))
  await page.addInitScript(mode => localStorage.setItem('l12-battle-orientation-v1',mode), mode)
  await page.route('**/*', r => {
    const u = new URL(r.request().url())
    if (art && /^\/card-assets\/(?:card-assets\.manifest\.json|cards\/[\w\-./]+)$/.test(u.pathname)) {
      const file = path.join(art,u.pathname.slice(13))
      if (existsSync(file)) return r.fulfill({path:file})
    }
    return u.origin === base.origin && !u.pathname.startsWith('/api/') ? r.continue() : r.abort()
  })
  const first = s => page.locator(s).first()
  const settle = () => page.evaluate(() => new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r()))))
  async function load(query) {
    await page.goto(base+'?canvas=1&field=full&'+(mobile?'mobile=1&':'')+query, {waitUntil:'domcontentloaded'})
    await first('.formation-slot').waitFor()
    await page.waitForTimeout(350)
  }
  async function hit(selector, click = false) {
    const element = first(selector)
    await element.waitFor()
    const problem = await element.evaluate(el => {
      const b = el.getBoundingClientRect()
      if (b.x < -1 || b.y < -1 || b.right > innerWidth+1 || b.bottom > innerHeight+1) return 'outside viewport'
      for (const [x,y] of [[.5,.5],[.17,.17],[.83,.17],[.17,.83],[.83,.83]]) {
        const top = document.elementFromPoint(b.x+b.width*x,b.y+b.height*y)
        if (!el.contains(top)) return 'blocked by '+top?.className
      }
    })
    assert(!problem, selector+' '+problem)
    if (click) {
      if (mobile) await element.tap()
      else await element.click()
      await settle()
    }
  }
  async function branch(name, test) {
    try { await test(); ++count; console.log('PASS',id,name) }
    catch (e) {
      errors.push([id,name,e.message.split('\n')[0]])
      console.log('FAIL',...errors.at(-1))
    }
  }
  async function interrupt(underlay) {
    for (const route of routes) {
      await hit('.battle-route-controls '+route,true)
      await hit('.battle-session[open] .dialog-accept')
      assert(await first('.dialog-decline').evaluate(e=>e===document.activeElement))
      await hit('.battle-session[open] .dialog-decline',true)
      if (underlay) await hit(underlay)
    }
    assert.equal(await page.evaluate(()=>window.__sentCommands.filter(c=>['gameAction','leaveRoom','teamAction'].includes(c.type)).length),0)
  }
  try {
    for (const motion of ['standard','fast','off']) await branch('opening '+motion,async()=>{
      await load('opening-fixture=1&opening-role=owner&motion='+motion)
      const visible = () => page.locator('.mini-master .master-art').evaluateAll(els=>els.map(e=>getComputedStyle(e).visibility==='visible'))
      if (motion !== 'off') {
        await first('.opening-faceoff.ready').waitFor()
        for (const [progress,landed] of [[.66,0],[.70,1],[.75,2]]) {
          await page.evaluate(progress=>{
            const flights = document.getAnimations().filter(a=>a.animationName?.startsWith('opening-master-sequence'))
            if (flights.length!==2) throw Error('missing flight')
            for (const a of flights) { a.pause(); a.currentTime = a.effect.getComputedTiming().duration*progress }
          },progress)
          await settle()
          assert.equal((await visible()).filter(Boolean).length,landed,'landed '+progress)
        }
        await hit('.initiative-skip',true)
      }
      assert.deepEqual(await visible(),[true,true])
    })
    await branch('interrupted opening',async()=>{
      await load('opening-fixture=1&opening-you=1&opening-role=waiting')
      await first('.opening-faceoff.ready').waitFor()
      await page.waitForFunction(()=>document.querySelectorAll('.master-visual-body[style*="hidden"]').length===2)
      await hit('.initiative-skip',true)
      assert.equal(await page.locator('.master-visual-body[style*="hidden"]').count(),0)
    })
    for (const [kind,trigger,restore] of inspectors) {
      for (const n of kind==='graveyard'?[0,1,20]:[1]) await branch(kind+' '+n,async()=>{
        await load('modalFixture=1&rankedClock=1&hand=16&morale=8&active=5')
        if (kind==='graveyard') await page.evaluate(n=>{
          const g=window.__l12State.game, player=g.players[g.you]
          player.graveyard=Array.from({length:n},(_,i)=>({...player.hand[0],instanceId:'grave-'+i}))
          player.graveyardCount=n
          g.revision++
        },n)
        await settle()
        await hit(trigger,true)
        const close='.'+kind+'-close', minimize='.'+kind+'-minimize'
        await hit(close)
        await hit(minimize)
        if (n===20) {
          const last=page.locator('.graveyard-card-entry').last()
          await last.scrollIntoViewIfNeeded()
          assert(await last.evaluate(el=>{const r=el.getBoundingClientRect();return el.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))}))
        }
        await interrupt(close)
        await hit(minimize,true)
        await hit(restore,true)
        await hit(close,true)
        await first(close).waitFor({state:'hidden'})
      })
    }
    await branch('block confirmation',async()=>{
      await load('rankedClock=1')
      await page.evaluate(()=>{window.__l12State.game.matchGovernance={opponentAccountId:'fixture',opponentName:'离线对手'}})
      await hit('[aria-label="打开对局工具"]',true)
      const block=page.locator('.tool-menu button').filter({hasText:'屏蔽对方'})
      await block.click()
      await hit('.battle-session[open] .dialog-decline')
      await page.keyboard.press('Escape')
      await first('.battle-session').waitFor({state:'hidden'})
      await hit('[aria-label="关闭对局工具"]')
      const settings=page.locator('.tool-menu button').filter({hasText:'响应设置'})
      await settings.click()
      await hit('.response-settings-form footer .primary')
      await hit('.response-settings-form footer button',true)
      await block.click()
      await page.evaluate(()=>{window.__l12State.game.matchGovernance=null})
      await first('.battle-session').waitFor({state:'hidden'})
    })
    await branch('social link',async()=>{
      await load('rankedClock=1')
      await hit('[aria-label="打开好友功能"]',true)
      const link=first('.battle-social-popover a[href*="friends"]')
      await link.scrollIntoViewIfNeeded()
      assert(await link.evaluate(el=>{
        const range=document.createRange()
        range.selectNodeContents(el)
        const r=range.getBoundingClientRect()
        return el.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))
      }),'visible link text covered')
    })
    for (const [name,query] of Object.entries(decisions)) await branch(name,async()=>{
      await load(query+'&rankedClock=1&hand=16&morale=8&active=5')
      if (name==='draft') {
        await page.evaluate(()=>{const g=window.__l12State.game;g.phase='DisasterPreparation';g.revision++})
        await settle()
      }
      if (name==='library') {
        await page.evaluate(()=>{
          const g=window.__l12State.game,p=g.prompts[0]
          p.kind='library-search'
          p.data.cardSelection='true'
          p.data.displayCardIds=p.validChoices.join('|')
          for (const item of p.validChoices) p.data[item+':zone']='牌库'
          g.revision++
        })
        await settle()
      }
      const owner = page.locator(readyFor[name]+':visible').first()
      await owner.waitFor()
      if (name==='ordered'||name==='library') {
        await hit(name==='ordered'?'.order-stage footer button':'.library-fold')
        const overlap = await page.evaluate(()=>{
          const handle=document.querySelector('.mobile-card-inspector-handle-global')
          if (!handle) return false
          const h=handle.getBoundingClientRect()
          return [...document.querySelectorAll('.order-stage button,.library-stage button')].some(el=>{
            const b=el.getBoundingClientRect()
            return b.width && b.left<h.right && b.right>h.left && b.top<h.bottom && b.bottom>h.top
          })
        })
        assert(!overlap,'detail trigger intersects order controls')
      }
      if (name==='sort') {
        const last = page.locator('.placement-row .prompt-card-candidate').last()
        await last.scrollIntoViewIfNeeded()
        await last.click({trial:true})
      }
      await interrupt()
      await owner.waitFor()
    })
  } finally { await page.close() }
}
try {
  await Promise.all([0,1,2].map(async lane=>{
    for (const size of sizes.filter((_,i)=>i%3===lane)) await check(size)
  }))
  console.log('Battle layers passed',count,'failed',errors.length)
  assert.deepEqual(errors,[])
} finally { await browser.close() }
