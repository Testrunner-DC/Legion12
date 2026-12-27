// Run against preview-l12-battle-layout.mjs. All cards are local public fixtures.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__'
assert.equal(new URL(base).hostname, '127.0.0.1')
const browser = await chromium.launch({ headless: true })

async function verify(width, height, mobile = false) {
  const label = width + '×' + height
  const page = await browser.newPage({ viewport: { width, height }, isMobile: mobile, hasTouch: mobile })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  page.setDefaultTimeout(7500)
  const rail = page.locator('.card-inspector')
  const zoom = rail.locator('.inspector-zoom')
  const dialog = page.locator('dialog.inspector-art-dialog[open]')
  const tiles = page.locator('.my-half .formation-slot .card-tile')
  const settle = () => page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))))
  async function focus(target) {
    const b = await target.boundingBox()
    assert.ok(b && b.width && b.height, label)
    await page.mouse.move(b.x + b.width / 2, b.y + b.height / 2)
    await settle()
  }
  async function checkText(horizontal = false) {
    const reading = await rail.evaluate(el => {
      const box = selector => el.querySelector(selector).getBoundingClientRect()
      const frame = el.getBoundingClientRect()
      const thumb = box('.archive-detail-image'), name = box('h2')
      const effect = box('.archive-effect .l12-effect-body')
      const button = box('.inspector-zoom')
      return {
        visible: Math.min(effect.bottom, frame.bottom) - Math.max(effect.top, frame.top),
        thumbHeight: thumb.height / frame.height,
        horizontal: thumb.width > thumb.height,
        overlap: thumb.right > name.left + 1 && thumb.bottom > name.top + 1,
        startsAtTop: el.scrollTop === 0,
        overflow: el.scrollWidth - el.clientWidth,
        canClick: el.querySelector('.inspector-zoom').contains(document.elementFromPoint(
          button.left + button.width / 2, button.top + button.height / 2)),
      }
    })
    assert.ok(reading.visible >= 12, label + ' effect starts below the fold')
    assert.ok(reading.thumbHeight < .45 && !reading.overlap && reading.canClick, label + ' thumbnail')
    assert.equal(reading.horizontal, horizontal)
    assert.ok(reading.startsAtTop && reading.overflow <= 1, label + ' overflow or stale scroll')
  }
  async function enlarge(horizontal) {
    await zoom.click()
    await dialog.waitFor()
    assert.equal(await dialog.evaluate(el => el.classList.contains('horizontal')), horizontal)
    assert.ok(await dialog.evaluate(el => {
      const r = el.getBoundingClientRect()
      return r.width > 180 && r.top >= -1 && r.bottom <= innerHeight + 1 && r.right <= innerWidth + 1
    }), label + ' dialog clipped')
  }
  try {
    await page.goto(base + '?canvas=1&field=full&trials=2&myTrials=1&rankedClock=1&hand=7&morale=8&active=5'
      + (mobile ? '&mobile=1' : ''), {waitUntil:'domcontentloaded'})
    await tiles.first().waitFor()
    await page.waitForTimeout(480)
    if (mobile) {
      await tiles.first().tap()
      await settle()
      assert.equal(await zoom.count(), 0)
      assert.equal(await dialog.count(), 0)
      assert.equal(await page.locator('.card-inspector.wide-inspector').count(), 0)
      return
    }
    await focus(page.locator('.my-half .mini-master').first())
    await checkText()
    await enlarge(false)
    await page.keyboard.press('Escape')
    await dialog.waitFor({ state:'detached' })
    await focus(page.locator('.my-half .trial-card').first())
    await checkText(true)
    await enlarge(true)
    await dialog.getByRole('button', {name:'关闭大图'}).click()
    await dialog.waitFor({state:'detached'})

    await page.evaluate(() => {
      const game = window.__l12State.game
      Object.assign(game.players[0].field[0][0], {
        effectText:'登场时 抽取1张牌。'.repeat(40) + '末行检查', hasStrongAttack:true,
      })
      game.revision++
    })
    await focus(tiles.first())
    await checkText()
    await rail.getByText('当前状态', {exact:true}).waitFor({state:'attached'})
    assert.match(await rail.innerText(), /末行检查/)
    await rail.evaluate(el => { el.scrollTop = el.scrollHeight })
    await settle()
    assert.ok(await rail.evaluate(el => {
      const box = el.getBoundingClientRect(), status = el.querySelector('.battle-card-status').getBoundingClientRect()
      return el.scrollTop > 20 && status.top >= box.top && status.bottom <= box.bottom + 1
    }), label + ' long effect status unreachable')
    await page.evaluate(() => { window.__l12State.game.revision++ })
    await settle()
    assert.ok(await rail.evaluate(el => el.scrollTop > 20), label + ' unrelated update reset')
    await focus(tiles.nth(1))
    await checkText()
    assert.doesNotMatch(await rail.innerText(), /末行检查/)

    // A fresh snapshot may obscure an inspected face even while the dialog is open.
    await focus(tiles.first())
    await enlarge(false)
    await page.evaluate(() => {
      const game = window.__l12State.game
      const row = game.players[0].field[0]
      row[0] = { ...row[0], hidden:true, identityKnown:false }
      game.revision++
    })
    await dialog.waitFor({ state:'detached' })
    assert.equal(await zoom.count(), 0)
    assert.doesNotMatch(await rail.innerText(), /末行检查/)
    assert.equal(await page.evaluate(() => window.__sentCommands.length), 0)
  } finally {
    await page.close()
    assert.deepEqual(errors, [], label)
  }
}

try {
  for (const scenario of [[1280,720],[1366,768],[1920,1080],[1280,600],[2560,1080],[390,844,true],[844,390,true]]) {
    await verify(...scenario)
    console.log('PASS inspector', ...scenario)
  }
} finally {
  await browser.close()
}
