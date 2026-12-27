// Run against preview-l12-battle-layout.mjs. Exercise physical points before any auto-scroll.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
const {chromium} = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__'
assert.equal(new URL(base).hostname,'127.0.0.1')
const browser = await chromium.launch({channel:'msedge',headless:true})
const full = 'field=full&rankedClock=1&trials=2&myTrials=1&markers=5&hand=8&morale=8&active=5&action-fixture=1'

async function check(mode,width,height) {
  const mobile=mode!=='desktop'
  const label=[mode,width,height].join(' ')
  const page=await browser.newPage({viewport:{width,height},isMobile:mobile,hasTouch:mobile})
  page.setDefaultTimeout(7000)
  if(mobile)await page.addInitScript(m=>localStorage.setItem('l12-battle-orientation-v1',m),mode)
  async function load(query,ready) {
    await page.goto(base+'?canvas=1&'+(mobile?'mobile=1&':'')+query,{waitUntil:'domcontentloaded'})
    await page.locator(ready).first().waitFor()
    await page.waitForTimeout(490)
  }
  async function hit(selector,click=false,edge=.15) {
    const target=page.locator(selector).first()
    const box=await target.evaluate((el,edge)=>{
      const {left,top,width,height}=el.getBoundingClientRect()
      for(const x of [edge,.5,1-edge])for(const y of [edge,.5,1-edge]){
        const other=document.elementFromPoint(left+x*width,top+y*height)
        if(!el.contains(other))throw Error(el.className+' blocked by '+other?.className)
      }
      return [left+width/2,top+height/2]
    },edge)
    if(click){
      if(mobile)await page.touchscreen.tap(...box)
      else await page.mouse.click(...box)
      await page.waitForTimeout(140)
    }
  }
  try {
    await load('disaster-choice=1&choice-count=20&rankedClock=1&clockPhase=DisasterPreparation','.disaster-stage .clock strong')
    for(const n of [1,2]){
      await page.evaluate(n=>{
        const clock=window.__l12State.rankedClock
        clock.receivedAtMs=Date.now()
        clock.players.forEach((p,i)=>{p.acting=i<n;p.operationRemainingMs=i?8000:6001000})
      },n)
      await page.waitForTimeout(120)
      const digits=page.locator('.disaster-stage .clock strong')
      assert.equal(await digits.count(),n,label)
      assert(await digits.evaluateAll(items=>{
        const obstacles=document.querySelectorAll('.disaster-stage :is(.fold,h1,.kicker,.history),.battle-route-controls button')
        return items.every(el=>{
          const r=el.getBoundingClientRect()
          return r.width>0 && r.height>0 && r.left>=0 && r.right<=innerWidth+1 && r.top>=0 && r.bottom<=innerHeight+1 &&
            [...obstacles].every(o=>{
              const b=o.getBoundingClientRect()
              return !b.width || !b.height || b.right<=r.left || b.left>=r.right || b.bottom<=r.top || b.top>=r.bottom
            })
        })
      }),label+' clock obscured')
    }
    await hit('.disaster-stage .fold',true)
    await page.locator('.prompt-minimized-bar').waitFor()
    await hit('.prompt-minimized-bar button')
    const folded = page.locator('.prompt-minimized-bar .setup-clock-entry')
    assert.equal(await folded.count(),2,label)
    assert(await folded.evaluateAll(items=>items.every(item=>{
      const label=item.querySelector('span').getBoundingClientRect()
      const digits=item.querySelector('strong').getBoundingClientRect()
      const other=items.find(el=>el!==item).querySelector('strong').getBoundingClientRect()
      return label.width>0 && digits.width>0 &&
        (digits.bottom<=other.top || other.bottom<=digits.top || digits.right<=other.left || other.right<=digits.left) &&
        item.contains(document.elementFromPoint(digits.x+digits.width/2,digits.y+digits.height/2))
    })),label+' folded clock obscured')
    assert.equal(await page.locator('dialog[open]').count(),0,label)
    if(!mobile&&width===1280&&height===720){
      await load('field=full&modalFixture=1&option-fixture=1','.effect-option-list>button')
      const sizes=await page.locator('.effect-option-list>button').evaluateAll(es=>es.map(e=>e.offsetHeight))
      assert(sizes.length===4 && Math.max(...sizes)-Math.min(...sizes)<=1,label+' uneven choices')
    }
    if(mobile&&mode==='auto'&&width<height){
      await load('field=full&rankedClock=1&hand=12&markers=5&action-fixture=1','.mobile-primary-hand .card-power')
      assert(await page.locator('.mobile-primary-hand .card-power').evaluateAll(items => items.every(el=>{
        const style=getComputedStyle(el)
        const r=el.getBoundingClientRect()
        const tile=el.closest('.card-tile').getBoundingClientRect()
        return r.height>=parseFloat(style.fontSize)+1 && r.bottom<=tile.bottom-2
      })),label+' clipped hand power')
      await load('field=full&rankedClock=1&binary-effect-fixture=1','.decline-action')
      await hit('.decline-action',true)
      assert.equal(await page.locator('.mobile-card-inspector:visible').count(),0,label)
      assert.equal(await page.evaluate(()=>window.__sentCommands?.length),1,label+' decline did not submit')
      await load('field=full&rankedClock=1&markers=5&morale=5&morale-payment=1&payment-actions=1&inline-rich=1','.my-half button.resource-morale-summary')
      await hit('.my-half button.resource-morale-summary',true,.45)
      await page.locator('.mobile-morale-choice').first().waitFor()
    }
    if(mobile || width<=1180){
      await load(full,'.my-half .formation-slot .card-tile')
      assert(await page.evaluate(()=>{
        const box=el=>el.getBoundingClientRect()
        const intersects=(a,b)=>Math.min(a.right,b.right)>Math.max(a.left,b.left)+1 && Math.min(a.bottom,b.bottom)>Math.max(a.top,b.top)+1
        for(const side of document.querySelectorAll('.battlefield-half')){
          for(const [selector,obstacle] of [['.mobile-hand-count','.mobile-current-disaster-value'],['.mini-master .master-name','.canopic-orb']]){
            const el=side.querySelector(selector)
            if(el&&[...document.querySelectorAll(obstacle)].some(o=>intersects(box(el),box(o))))return false
          }
        }
        return true
      }),label+' resource or name occluded')
      if(mobile){
        await hit('.mobile-record-trigger',true,.45)
        await page.keyboard.press('Escape')
        await page.locator('.mobile-record-restore').waitFor()
        await page.waitForTimeout(260)
        await hit('.mobile-record-restore')
        await hit('.my-half .formation-slot .card-tile',true,.48)
        await hit('.field-actions [data-tutorial-action="attack"]',true,.4)
        const cancel='[data-ui-contract="cancel-local-attack-selection"] button'
        await hit(cancel,true)
        assert.equal(await page.locator(cancel).count(),0,label)
        assert.deepEqual(await page.evaluate(()=>window.__sentCommands),[],label+' unexpected command on cancel')
      }
    }
    if(width===320||width===480||width===1280||width===390){
      await load('game-over=win','.report-actions')
      await page.waitForTimeout(1200)
      for(const i of [1,2,3])await hit('.report-actions button:nth-child('+i+')')
      await hit('.game-over-minimize',true)
      await hit('.game-over-restore',true)
      await page.locator('.report-actions').waitFor()
    }
    console.log('PASS',label)
  } finally {await page.close()}
}

try {
  const cases=[
    ...[[960,540],[1024,768],[1152,864],[1280,400],[1280,720],[1920,1080],[2048,1152],
      [2304,1296],[2560,1080],[2560,1440],[2880,1620],[3200,1800],[3440,1440],[3840,2160]].map(s=>['desktop',...s]),
    ...[[320,480],[320,568],[360,640],[375,667],[390,844],[430,932],[768,1024],[820,1180],[1024,1366],
      [480,270],[568,320],[640,360],[844,390]].map(s=>['auto',...s]),
    ['landscape',270,480],['landscape',390,844]
  ]
  const errors=[]
  for(const args of cases) {
    try {await check(...args)}
    catch(e){console.error(args,e.message);errors.push(args)}
  }
  assert.deepEqual(errors,[])
} finally {await browser.close()}
