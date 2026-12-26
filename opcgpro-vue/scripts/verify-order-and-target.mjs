// Run against preview-l12-battle-layout.mjs. No backend or player data.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const origin = process.argv[2] || 'http://127.0.0.1:5242/__l12_battle_preview__'
assert.ok(['localhost','127.0.0.1'].includes(new URL(origin).hostname))
const browser = await chromium.launch({ channel: 'msedge', headless: true })
let passed = 0
try {
  const page = await browser.newPage({ hasTouch: true })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  page.setDefaultTimeout(10000)
  await page.route('**/*', r => new URL(r.request().url()).origin === new URL(origin).origin ? r.continue() : r.abort())
  const cdp = await page.context().newCDPSession(page)
  const orders = page.locator('.all-placement-row')
  const ids = () => orders.locator('[data-order-id]').evaluateAll(items => items.map(item => item.dataset.orderId))
  const results = () => page.evaluate(() => window.__sentCommands.map(item => item.command || item))
  async function point(locator) {
    return locator.evaluate(el => {
      const r = el.getBoundingClientRect()
      const x = r.x+r.width/2, y = r.y+r.height/2
      if (!el.contains(document.elementFromPoint(x,y))) throw Error('Obscured control ' + el.outerHTML.slice(0,100))
      return {x,y}
    })
  }
  async function tap(locator) {
    await point(locator)
    await locator.tap()
  }
  async function touchDrag(from, to) {
    const a = await point(from), b = await point(to)
    await cdp.send('Input.dispatchTouchEvent',{type:'touchStart', touchPoints:[a]})
    for (const ratio of [.2,.7,1]) {
      await cdp.send('Input.dispatchTouchEvent',{type:'touchMove',
        touchPoints:[{x:a.x+(b.x-a.x)*ratio, y:a.y+(b.y-a.y)*ratio}]})
    }
    // End the drag at rest. A simulated flick suppresses the next tap in Chromium.
    await page.waitForTimeout(250)
    await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]})
  }
  const fixture = async (mode, count=1) => page.evaluate(({mode,count}) => {
    const g = window.__l12State.game
    window.__sentCommands.length = 0
    const order = mode.startsWith('all-')
    const choices = Array.from({length:count},(_,i) => 'order-'+i)
    const data = order ? {placementMode:mode,layout:'single-row',displayCardIds:choices.join('|'),sourceName:'观星'}
      : {sourceName:'英灵殿', 'mode:none':mode === 'optional' ? '不选择' : mode === 'zero' ? '没有费用为0的合法军团，继续结算' : '没有其他合法目标，继续结算'}
    if (order) choices.forEach((id,i) => { data[id+':name'] = '第'+(i+1)+'张'; data[id+':cardType'] = 'legion' })
    g.phase = 'Main'
    g.waitingPrompt = null
    g.prompts = [{promptId:mode+count, playerIndex:0, kind:order?'order':mode==='zero'?'active-target':'option',
      presentation:mode==='cancel'?{paymentStatus:'pending',paymentSummary:'弃置1张手牌'}:undefined,
      controller:0, createdRevision:17, activationId:'activation', step:2,
      text:order?'调整顺序':mode==='zero'?'选择对方费用为0的军团':'选择对方兵力不高于1000的军团',
      validChoices:order ? choices : mode==='cancel' ? ['mode:none','skip'] : mode==='extra' ? ['mode:none','mode:use'] : ['mode:none'],
      minChoose:count, maxChoose:count, choiceLabels:order?{}:{'mode:none':data['mode:none'],skip:'取消整次发动'}, data}]
    g.revision++
  },{mode,count})
  for (const [width,height] of [[1600,900],[1280,720],[844,390],[568,320],[390,844],[320,568]]) {
    await page.setViewportSize({width,height})
    await page.goto(origin+'?canvas=1&field=full&rankedClock=1'+(width<1000?'&mobile=1':''))
    await page.locator('.formation-slot').first().waitFor()
    await fixture('all-top-bottom',5)
    await orders.waitFor()
    const cards = orders.locator('[data-order-id]')
    const [a,b,c,d,e] = await ids()
    assert(e)
    await tap(cards.first())
    await tap(cards.last())
    assert.deepEqual(await ids(),[e,b,c,d,a])
    if (width === 1280) await page.keyboard.press('Escape')
    else await tap(page.locator('.order-stage .fold'))
    await tap(page.locator('.prompt-minimized-bar button',{hasText:'继续排序'}))
    assert.deepEqual(await ids(),[e,b,c,d,a])
    await touchDrag(cards.first(),cards.nth(2))
    assert.deepEqual(await ids(),[b,c,e,d,a])
    assert.deepEqual(await results(),[])
    await tap(page.locator('[data-tutorial-action="place-all-top"]'))
    const [cmd] = await results()
    assert.deepEqual(cmd.topCardInstanceIds,[b,c,e,d,a])
    assert.equal(cmd.promptId,'all-top-bottom5')
    assert.equal(cmd.activationId,'activation')
    assert.equal(cmd.step,2)
    passed++
    await fixture('all-bottom',12)
    assert.equal(await page.locator('[data-tutorial-action="place-all-top"]').count(),0)
    await tap(cards.first())
    assert.equal(await cards.first().getAttribute('aria-pressed'),'true')
    for (let i=0;i<4;i++) await tap(page.locator('.order-stage .next'))
    await point(cards.last())
    await tap(cards.last())
    assert.equal((await ids())[0],'order-11')
    assert.deepEqual(await results(),[])
    await tap(page.locator('[data-tutorial-action="place-all-bottom"]'))
    assert.deepEqual((await results())[0].bottomCardInstanceIds,await ids())
    passed++
    const dock = page.locator('.no-target')
    for (const mode of ['none','zero','cancel']) {
      await fixture(mode)
      await dock.waitFor()
      assert.equal(await dock.locator('.actions button').count(),mode==='cancel'?2:1)
      assert.match(await dock.innerText(),mode==='zero'?/费用为 0/:/兵力≤1000/)
      await point(dock.locator('.continue'))
      if (mode==='cancel') {
        assert.match(await dock.innerText(),/费用待支付/)
        await page.keyboard.press('Escape')
      } else await tap(dock.locator('header button'))
      await tap(dock.locator('.resume'))
      assert.deepEqual(await results(),[])
      await tap(dock.locator(mode==='cancel'?'.actions button:first-child':'.continue'))
      const commands = await results()
      assert.equal(commands.length,1)
      assert.deepEqual(commands[0].cardInstanceIds,[mode==='cancel'?'skip':'mode:none'])
      assert.equal(commands[0].promptId,mode+'1')
      passed++
    }
    for (const mode of ['optional','extra']) {
      await fixture(mode)
      assert.equal(await dock.count(),0)
      assert.deepEqual(await results(),[])
      passed++
    }
    console.log(width+'x'+height, 'passed')
  }
  assert.deepEqual(errors,[])
  console.log('Order and no-target scenarios passed:',passed)
} finally {
  await browser.close()
}
