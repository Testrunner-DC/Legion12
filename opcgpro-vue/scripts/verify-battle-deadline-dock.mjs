// Run against preview-l12-battle-layout.mjs. Do not let Playwright auto-scroll a hidden action.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const preview = new URL(process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(preview.hostname, '127.0.0.1')
const browser = await chromium.launch({ channel: 'msedge', headless: true })
const viewports = [[320,666], [390,844], [412,820], [568,320], [480,270], [844,390], [390,844]]
let cases = 0
try {
  const page = await browser.newPage({ isMobile:true, hasTouch:true, viewport:{ width:320, height:666 } })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    return url.origin === preview.origin && !url.pathname.startsWith('/api/') ? route.continue() : route.abort()
  })
  await page.addInitScript(()=>localStorage.setItem('l12-battle-orientation-v1','auto'))
  await page.goto(preview+'?canvas=1&field=full&hand=20&rankedClock=1&mobile=1&action-fixture=1&operationMs=0')
  await page.locator('.operation-deadline-notice').waitFor({timeout:10000})
  for (const [width,height] of viewports) {
    await page.setViewportSize({width,height})
    await page.waitForTimeout(350)
    for (const [connected,operation,reconnect,text] of [
      [true,0,null,'行动超时'],[false,60000,90000,'已暂停'],[false,60000,0,'将判负'],[true,60000,null,''],
    ]) {
      await page.evaluate(([connected,operation,reconnect])=>{
        const clock=window.__l12State.rankedClock
        Object.assign(clock.players[0], {connected,operationRemainingMs:operation,reconnectRemainingMs:reconnect})
        clock.receivedAtMs=Date.now()
      },[connected,operation,reconnect])
      await page.waitForTimeout(90)
      const result=await page.evaluate(() => {
        const notice=document.querySelector('.operation-deadline-notice')
        const end=document.querySelector('.mobile-battle-dock__primary [data-tutorial-action="end-turn"]')
        const clock=document.querySelector('.mobile-rail-clock')
        const rect=el=>el?.getBoundingClientRect()
        const inside=el=>{
          const r=rect(el)
          return r && r.width>0 && r.height>0 && r.x>=-1 && r.y>=-1 && r.bottom<=innerHeight+1 && r.right<=innerWidth+1
            && el.scrollWidth<=el.clientWidth+1 && el.scrollHeight<=el.clientHeight+1
        }
        const hit=el=>[.15,.5,.85].every(x=>[.15,.5,.85].every(y=>{
          const r=rect(el)
          return el.contains(document.elementFromPoint(r.x+r.width*x,r.y+r.height*y))
        }))
        const box=el=>el && [rect(el).top,rect(el).bottom,el.clientWidth,el.scrollWidth,el.clientHeight,el.scrollHeight]
        return { portrait:document.documentElement.hasAttribute('data-l12-battle-portrait'), visible:notice?.innerText.trim() ?? '', notice:!notice||inside(notice),
          boxes:[box(notice),...[...clock.querySelectorAll('b')].map(box)],
          aligned:!notice || !document.documentElement.hasAttribute('data-l12-battle-portrait') ||
            (rect(notice).left>=rect(clock).left-1 && rect(notice).right<=rect(clock).right+1 &&
              rect(notice).top>=rect(clock).top-1 && rect(notice).bottom<=rect(clock).bottom+1),
          clock:!!clock && clock.querySelectorAll('b').length===2 && [...clock.querySelectorAll('b')].every(el=>inside(el)&&(!notice||
            rect(el).top>=rect(notice).bottom-1 || rect(el).bottom<=rect(notice).top+1)),
          end:!!end && inside(end) && hit(end) }
      })
      assert.ok(result.portrait===(height>width) && result.visible.includes(text) && Boolean(result.visible)===Boolean(text) && result.notice && result.aligned && result.clock && result.end,
        JSON.stringify({width,height,text,...result}))
      cases++
    }
  }
  assert.deepEqual(errors,[])
  console.log('Mobile deadline notice, numeric clocks, rotation and nine-point action hits passed:', cases)
} finally { await browser.close() }
