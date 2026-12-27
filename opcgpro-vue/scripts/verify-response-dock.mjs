// Local GamePage preview. Its socket captures commands in memory and never joins a match.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const url = new URL(process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(url.hostname, '127.0.0.1')
assert.equal(url.pathname, '/__l12_battle_preview__')
const browser = await chromium.launch({ channel: 'msedge', headless: true })
const errors = []
let passes = 0
async function verify(width, height) {
  const page = await browser.newPage({ viewport: { width, height } })
  await page.addInitScript(() => localStorage.setItem('l12-battle-orientation-v1','auto'))
  // Fixtures have their own in-memory socket. Ignore dev-server reloads.
  await page.routeWebSocket('**/*', () => {})
  await page.route('**/*', route => {
    const request = new URL(route.request().url())
    return request.origin === url.origin && !request.pathname.startsWith('/api/') ? route.continue() : route.abort()
  })
  page.setDefaultTimeout(4800)
  page.on('pageerror', error => errors.push([width, 'page', error.message]))
  const opener = page.getByRole('button',{ name: '打开对局工具' })
  const tools = page.locator('.tools-dialog')
  const settings = tools.locator('.tool-menu button').first()
  const form = tools.locator('.response-settings-form')
  const save = form.locator('.primary')
  const choice = form.locator('[value="valid-only"]')
  const inFocus = locator => locator.evaluate(el => el.contains(document.activeElement))
  const result = (requestId, applied) => page.evaluate(({requestId, applied}) => {
    const confirmedMode = applied ? 'valid-only' : 'default'
    window.__l12State.responsePreference = { confirmedMode, syncPending:false }
    window.__l12State.responsePreferenceResult = {
      requestId, confirmedMode, matchApplied:applied, accountSynced:applied, syncPending:false,
    }
  }, {requestId, applied})
  async function send() {
    await choice.check()
    await save.click()
    const cmd = await page.evaluate(() => window.__sentCommands.filter(c => c.type === 'setResponsePreference').at(-1))
    assert.equal(cmd.mode,'valid-only')
    assert(cmd.requestId)
    assert(await save.isDisabled())
    return cmd.requestId
  }
  async function check(name, task) {
    try {
      const ordering = name.startsWith('escape')
      const query = '?canvas=1&field=full'+(width<1000?'&mobile=1':'')+(ordering?'&order-direction-fixture=all-top-bottom':'')
      await page.goto(url.href+query, { waitUntil:'domcontentloaded',timeout:18000 })
      if (ordering) {
        await page.locator('.order-stage').waitFor({timeout:18000})
      } else {
        await opener.waitFor({timeout:18000})
        await opener.click()
        if (name !== 'focus') await settings.click()
      }
      await task()
      console.log(width,name,'passed')
      passes++
    } catch(error) {
      const detail = error.message.split('\n')[0]
      console.error(width,name,'FAILED',error.message.slice(0,650))
      errors.push([width,name,detail])
    }
  }
  try {
    for (const kind of ['draw','surrender']) await check('escape '+kind,async () => {
      const overlay = page.locator(kind === 'draw' ? '.response-dialog' : '.battle-session[open]')
      if (kind === 'draw') {
        await page.evaluate(() => {
          window.__l12State.game.matchGovernance = {
            drawRequest:{ id:'qa-order',viewerCanRespond:true,requesterName:'测试席位',reason:'测试' },
          }
        })
      } else await page.locator('.battle-route-controls .surrender').click()
      await overlay.waitFor()
      assert(await inFocus(overlay),'top dialog lost focus')
      await page.evaluate(() => {
        const g = window.__l12State.game
        g.prompts = [{ ...g.prompts[0], promptId:'arrival-while-covered' }]
        g.revision++
      })
      await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))))
      assert(await inFocus(overlay),'incoming prompt stole focus')
      for (const key of ['Tab','Tab','Tab','Tab','Tab','Tab','Shift+Tab']) {
        await page.keyboard.press(key)
        assert(await inFocus(overlay),'background got '+key)
      }
      await page.keyboard.press('Escape')
      await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))))
      assert(await page.locator('.order-stage').isVisible(),'Escape minimized order below '+kind)
      assert(await overlay.isHidden(),'Escape did not dismiss '+kind)
      assert.deepEqual(await page.evaluate(() => window.__sentCommands.filter(c =>
        ['gameAction','resolveMatchDraw','teamAction','leaveRoom'].includes(c.type))),[])
    })
    await check('visible mode',async () => {
      for (const [i,key] of [[0],[1,'ArrowDown'],[2,'ArrowDown'],[1,'ArrowUp'],[0,'ArrowUp']]) {
        if (key) await page.keyboard.press(key)
        const state = await form.evaluate(async el => {
          await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))
          const selected = el.querySelector('input:checked')
          const row = selected.closest('label')
          const bounds = row.getBoundingClientRect()
          const rotated = document.documentElement.dataset.l12Rotated === 'true'
          const start = b => rotated ? -b.right : b.top
          const end = b => rotated ? -b.left : b.bottom
          const top = start(el.getBoundingClientRect())
          const bottom = start(el.querySelector('footer').getBoundingClientRect())
          return {
            index: [...el.querySelectorAll('input')].indexOf(selected),
            top, bottom, rowTop:start(bounds), rowBottom:end(bounds),
            visible: start(bounds) >= top - 1 && end(bounds) <= bottom + 1 &&
              row.contains(document.elementFromPoint(bounds.left+bounds.width/2,bounds.bottom-3)),
          }
        })
        assert.equal(state.index,i)
        assert(state.visible,JSON.stringify(state))
      }
    })
    await check('focus',async () => {
      assert(await inFocus(tools),'opening tools left focus on board')
      await settings.click()
      assert(await inFocus(form),'switching panel lost keyboard focus')
      await page.keyboard.press('ArrowDown')
      assert(await choice.isChecked(),'native radio keyboard navigation unavailable')
      await save.focus()
      await page.keyboard.press('Tab')
      assert(await inFocus(choice),'Tab did not return to selected radio')
      await page.keyboard.press('Shift+Tab')
      assert(await inFocus(save),'Shift+Tab did not return to Save')
      await page.evaluate(() => {
        window.__l12State.game.matchGovernance = {
          drawRequest:{ id:'qa-only',viewerCanRespond:true,requesterName:'测试席位',reason:'测试' },
        }
      })
      const draw = page.locator('.response-dialog')
      await draw.waitFor()
      assert(await inFocus(draw),'incoming draw did not take focus')
      await page.keyboard.press('Escape')
      await draw.waitFor({state:'hidden'})
      assert(await inFocus(form),'draw dismissal lost focus')
      await page.keyboard.press('Escape')
      await page.waitForFunction(() => document.activeElement?.getAttribute('aria-label') === '打开对局工具')
    })
    await check('draft',async () => {
      await choice.check()
      await page.evaluate(() => { window.__l12State.responsePreference = { confirmedMode:'default',syncPending:false } })
      assert(await choice.isChecked(),'late preference snapshot erased local choice')
    })
    await check('ack',async () => {
      const id = await send()
      await result('unrelated',false)
      assert(await save.isDisabled(),'unrelated preference unlocked form')
      await page.evaluate(() => {window.__l12State.matchGovernanceResult = {clientRequestId:'other',message:'无关回执'}})
      assert(await save.isDisabled(),'unrelated governance reply unlocked form')
      await result(id,true)
      assert(await save.isEnabled())
      assert(await choice.isChecked())
    })
    await check('reject',async () => {
      await result(await send(),false)
      assert(await save.isEnabled())
      assert(await form.locator('[value="default"]').isChecked())
    })
    await check('disconnect',async () => {
      await send()
      await page.evaluate(() => {window.__l12State.status='connecting'})
      await page.waitForFunction(() => !document.querySelector('.response-settings-form fieldset').disabled)
      await page.evaluate(() => {window.__l12State.status='online'})
      assert(await save.isEnabled(),'reconnect did not release saving state')
    })
    await check('report',async () => {
      await page.evaluate(() => { window.__l12State.game.matchGovernance = {canReportOpponent:true} })
      await form.locator('footer button').first().click()
      await tools.getByRole('button',{name:/举报对方/}).click()
      await tools.locator('textarea').fill('本地模拟')
      const submit = tools.locator('button[type="submit"]')
      await submit.click()
      const reportId = await page.evaluate(() => window.__sentCommands.find(c => c.type==='reportOpponent')?.reportId)
      assert(reportId)
      await result('stale',false)
      assert(await submit.isDisabled(),'stale response reply unlocked unrelated report')
      await page.evaluate(clientRequestId => {
        window.__l12State.matchGovernanceResult = {clientRequestId,action:'report-opponent',status:'submitted',message:'测试'}
      },reportId)
      assert(await settings.isEnabled())
    })
    await check('timeout',async () => {
      await page.clock.install()
      const first = await send()
      await page.clock.fastForward(13000)
      assert(await save.isEnabled(),'missing acknowledgement left tools locked')
      const retry = await send()
      assert.notEqual(first,retry)
      await result(first,false)
      assert(await save.isDisabled(),'late first receipt unlocked retry')
      await result(retry,true)
      assert(await save.isEnabled())
    })
  } finally { await page.close() }
}
try {
  await Promise.all([[1280,720],[568,320],[480,270],[390,844]].map(([w,h]) => verify(w,h)))
  console.log('Response dock',passes,'passed,',errors.length,'failed')
  assert.deepEqual(errors,[])
} finally { await browser.close() }
