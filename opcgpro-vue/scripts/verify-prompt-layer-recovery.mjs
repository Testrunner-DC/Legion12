// Local synthetic board fixture from preview-l12-battle-layout.mjs.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = new URL(process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(base.hostname, '127.0.0.1')
const browser = await chromium.launch({channel: 'msedge', headless: true})
const errors = []
const original = ['甲号测试卡','乙号测试卡','丙号测试卡']
const reversed = [...original].reverse()
const settle = page => page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))))
try {
  for (const [width,height] of [[1280,720],[844,390],[390,844]]) {
    const mobile = width < 1000
    const page = await browser.newPage({viewport:{width,height}, hasTouch:mobile, isMobile:mobile})
    page.setDefaultTimeout(6500)
    page.on('pageerror', e => errors.push(e.message))
    await page.route('**/*',route => new URL(route.request().url()).hostname === '127.0.0.1' ? route.continue() : route.abort())
    const commands = () => page.evaluate(() => window.__sentCommands.map(c=>c.command))
    const cards = page.locator('.all-placement-row .prompt-card-candidate')
    const names = () => cards.locator('.prompt-card-candidate__name').allInnerTexts()
    const swap = async () => {
      await cards.first().click()
      await cards.nth(2).click()
      assert.deepEqual(await names(),reversed)
    }
    try {
      await page.goto(base.href+'?canvas=1&hand=6&order-direction-fixture=all-top-bottom'+(mobile?'&mobile=1':''))
      await cards.nth(2).waitFor()
      const ids = await page.evaluate(() => window.__l12State.game.prompts[0].validChoices)
      const expand = page.locator('.prompt-minimized-bar button')
      if (mobile) {
        const handle = page.locator('.mobile-card-inspector-handle-global')
        const detail = page.locator('.mobile-card-inspector')
        await page.evaluate(() => { window.savedPrompt = window.__l12State.game.prompts.pop() })
        await cards.first().waitFor({state:'detached'})
        await handle.focus()
        await page.evaluate(() => window.__l12State.game.prompts.push(window.savedPrompt))
        await cards.nth(2).waitFor()
        await handle.click()
        await detail.waitFor()
        await settle(page)
        assert(await detail.evaluate(d=>d.contains(document.activeElement)), 'initial drawer focus')
        await page.evaluate(() => {window.__l12State.game.prompts=[]})
        await cards.first().waitFor({state:'detached'})
        await settle(page)
        if (!await detail.evaluate(d=>d.contains(document.activeElement))) errors.push(width+' closed prompt took focus from inspector')
        await page.keyboard.press('Escape')
        await detail.waitFor({state:'detached'})
        await page.evaluate(() => window.__l12State.game.prompts.push(window.savedPrompt))
        await cards.nth(2).waitFor()
        await handle.click()
        await detail.waitFor()
        await page.keyboard.press('Escape')
        await detail.waitFor({state:'detached'})
        assert.equal(await expand.count(),0)
        assert.deepEqual(await names(),original)
      }
      await swap()
      await page.keyboard.press('Escape')
      await expand.waitFor()
      assert(await expand.evaluate(b => b === document.activeElement))
      await expand.click()
      await cards.nth(2).waitFor()
      await page.evaluate(() => {
        const game = window.__l12State.game
        game.prompts = JSON.parse(JSON.stringify(game.prompts))
        game.revision++
      })
      await settle(page)
      assert.deepEqual(await names(),reversed,'same decision after snapshot refresh')
      await page.evaluate(() => {window.__l12State.game.prompts[0].step=2})
      await settle(page)
      assert.deepEqual(await names(),original,'new decision step')
      await swap()
      await page.evaluate(() => {window.__l12State.game.prompts[0].controller=1})
      await settle(page)
      assert.deepEqual(await names(),original,'new controller must not inherit the old draft')
      await swap()
      await page.reload()
      await cards.nth(2).waitFor()
      assert.deepEqual(await names(),original,'fresh mount starts in authoritative order')
      await swap()
      assert.deepEqual(await commands(),[])
      await page.getByRole('button',{name:'全部放回牌库顶'}).click()
      const sent = await commands()
      assert.equal(sent.length,1)
      assert.deepEqual(sent[0].topCardInstanceIds,[...ids].reverse())
      assert.deepEqual(sent[0].bottomCardInstanceIds,[])
      console.log('PASS order and submit',width,height)
    } catch (e) { errors.push(width+' '+e.message.slice(0,380)) }
    finally { await page.close() }
  }
  assert.deepEqual(errors,[])
  console.log('PASS prompt and inspector focus ownership')
} finally {await browser.close()}
