import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'

const require = createRequire(import.meta.url)
const { chromium } = require(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
const target = process.argv[2] || 'http://127.0.0.1:5237/__l12_battle_preview__'
const output = path.resolve('artifacts/stage2c-defense-information')
fs.mkdirSync(output, { recursive: true })
const viewports = [
  { width: 1280, height: 720, mobile: false },
  { width: 1696, height: 1184, mobile: false },
  { width: 320, height: 568, mobile: true },
  { width: 360, height: 800, mobile: true },
  { width: 390, height: 844, mobile: true },
  { width: 430, height: 932, mobile: true },
  { width: 568, height: 320, mobile: true },
  { width: 667, height: 375, mobile: true },
]
const browser = await chromium.launch({ headless: true, channel: 'msedge' })
const results = []
async function visibleHitbox(locator, label) {
  const evidence = await locator.evaluate(button => {
    const rect = button.getBoundingClientRect()
    const box = node => {
      const value = node.getBoundingClientRect()
      return { left: value.left, top: value.top, right: value.right, bottom: value.bottom }
    }
    const clippedBy = []
    for (let parent = button.parentElement; parent; parent = parent.parentElement) {
      const style = getComputedStyle(parent)
      if (!/(hidden|clip|auto|scroll)/.test(`${style.overflowX} ${style.overflowY}`)) continue
      const bound = parent.getBoundingClientRect()
      if (rect.left < bound.left - 1 || rect.top < bound.top - 1 || rect.right > bound.right + 1 || rect.bottom > bound.bottom + 1)
        clippedBy.push({ className: parent.className, rect: box(parent), overflow: `${style.overflowX}/${style.overflowY}` })
    }
    const center = document.elementFromPoint((rect.left + rect.right) / 2, (rect.top + rect.bottom) / 2)
    return { rect: box(button), clippedBy, hit: button.contains(center),
      insideViewport: rect.width > 0 && rect.height > 0 && rect.left >= -1 && rect.top >= -1 && rect.right <= innerWidth + 1 && rect.bottom <= innerHeight + 1 }
  })
  assert.ok(evidence.insideViewport && evidence.clippedBy.length === 0 && evidence.hit,
    `${label}: control must be initially visible and hit-testable without auto-scroll: ${JSON.stringify(evidence)}`)
  return evidence
}
async function visibleDecisionButtons(panel, decision, label) {
  const confirm = panel.getByRole('button', { name: `确认${decision}` })
  const decline = panel.getByRole('button', { name: `不${decision}` })
  const first = await visibleHitbox(confirm, `${label} confirm`)
  const second = await visibleHitbox(decline, `${label} decline`)
  assert.ok(first.rect.bottom <= second.rect.top + 1 || second.rect.bottom <= first.rect.top + 1
    || first.rect.right <= second.rect.left + 1 || second.rect.right <= first.rect.left + 1,
    `${label}: decision controls must not overlap`)
}
try {
  const page = await browser.newPage()
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  page.on('console', message => {
    if (message.type() === 'error' || /\[Vue warn\]/.test(message.text()))
      errors.push(`${message.text()} @ ${message.location().url}`)
  })
  page.setDefaultTimeout(10000)
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    if (url.host === '127.0.0.1:8080' && url.pathname === '/api/ranked/broadcasts/settings')
      return route.fulfill({ status: 200, contentType: 'application/json', body: '{}' })
    return ['127.0.0.1', 'localhost'].includes(url.hostname) ? route.continue() : route.abort()
  })
  for (const viewport of viewports) for (const kind of ['defense', 'support']) {
    await page.setViewportSize(viewport)
    const query = `${viewport.mobile ? 'mobile=1&canvas=1&' : ''}hand=6&field=full&${kind}=1`
    await page.goto(`${target}?${query}`, { waitUntil: 'domcontentloaded' })
    const panel = page.locator('.combat-resolution-panel')
    await panel.waitFor()
    const decision = kind === 'defense' ? '抵挡' : '支援'
    assert.equal(await panel.getByRole('button', { name: `不${decision}` }).count(), 1)
    await visibleDecisionButtons(panel, decision, `${viewport.width}x${viewport.height} ${kind} initial`)
    assert.equal(await page.locator('.combat-decision-info-trigger, .combat-decision-info-panel').count(), 0)
    const summary = panel.locator('.defense-explanation')
    await summary.waitFor({ state: 'visible' })
    const actor = panel.locator('.action-actor-badge')
    assert.equal(await actor.innerText(), '你在防守')
    assert.ok(await actor.isVisible())
    const actorBox = await actor.boundingBox(), summaryBox = await summary.boundingBox()
    // Portrait devices render the landscape board rotated clockwise by 90 degrees.
    const follows = viewport.mobile && viewport.height > viewport.width
      ? summaryBox.x + summaryBox.width <= actorBox.x + 1
      : actorBox.y + actorBox.height <= summaryBox.y + 1
    assert.ok(follows, 'defense summary must follow the actor row')
    const initial = await summary.innerText()
    assert.match(initial, /^进攻值\d+ \/ 已选0张，兵力\d+$/)
    assert.equal(await panel.locator('.defense-extra-cost').count(), 0)
    const before = Number(initial.split('兵力')[1])
    if (kind === 'defense') assert.equal(before, 0)
    else assert.ok(before > 0)
    const geometry = await page.evaluate(() => {
      const selector = document.querySelector('.combat-resolution-panel')
      const rect = selector.getBoundingClientRect()
      const root = document.documentElement
      return { rect: { left: rect.left, top: rect.top, right: rect.right, bottom: rect.bottom },
        scrollWidth: root.scrollWidth, viewportWidth: innerWidth, scrollHeight: selector.scrollHeight, clientHeight: selector.clientHeight }
    })
    assert.ok(geometry.scrollWidth <= geometry.viewportWidth + 1, `${viewport.width}x${viewport.height} ${kind}: horizontal overflow ${JSON.stringify(geometry)}`)
    assert.ok(geometry.rect.left >= -1 && geometry.rect.right <= viewport.width + 1 && geometry.rect.top >= -1 && geometry.rect.bottom <= viewport.height + 1,
      `${viewport.width}x${viewport.height} ${kind}: decision outside viewport ${JSON.stringify(geometry)}`)
    await page.screenshot({ path: path.join(output, `${kind}-${viewport.width}x${viewport.height}.png`) })
    if (viewport.mobile) {
      await page.locator('.combat-decision-minimize').click()
      await page.locator('.combat-decision-restore').click()
      assert.equal(await panel.getByRole('button', { name: `不${decision}` }).count(), 1)
      await visibleDecisionButtons(panel, decision, `${viewport.width}x${viewport.height} ${kind} restored`)
    }
    if (kind === 'defense') {
      await page.locator('.l12-hand[data-player-index="0"] .hand-card-wrap').first().click()
      const expected = await page.locator('.l12-hand[data-player-index="0"] .hand-card-wrap.selected').count()
      assert.equal(expected, 1, 'selected blocker must be retained before decline')
    } else {
      await page.locator('.my-half .formation-slot').nth(3).click()
    }
    const selected = await summary.innerText()
    if (!viewport.mobile) {
      assert.equal(await page.locator('.record-log .combat-resolution-panel.defense-docked').count(), 1)
      const minimize = page.locator('.defense-dock-fold')
      await visibleHitbox(minimize, 'defense minimize')
      await minimize.click()
      await page.locator('.defense-dock-restore').click()
      assert.equal(await summary.innerText(), selected)
    }
    assert.match(selected, /^进攻值\d+ \/ 已选1张，兵力\d+$/)
    assert.ok(Number(selected.split('兵力')[1]) > before)
    await visibleDecisionButtons(panel, decision, `${viewport.width}x${viewport.height} ${kind} before decline`)
    await panel.getByRole('button', { name: `不${decision}` }).click()
    const command = await page.evaluate(() => window.__sentCommands.at(-1)?.command)
    assert.equal(command?.type, 'resolveDefense')
    assert.deepEqual(command.cardInstanceIds, [], `${kind} decline must submit an empty choice despite local selection`)
    results.push({ viewport: `${viewport.width}x${viewport.height}`, kind, geometry, initial, selected })
  }
  await page.setViewportSize({ width: 1280, height: 720 })
  for (const kind of ['defense', 'support']) {
    await page.goto(`${target}?field=full&hand=6&${kind}=1&easy-defense=1&richard-tax=1`, { waitUntil: 'domcontentloaded' })
    await page.locator('.combat-resolution-panel').waitFor()
    assert.equal(await page.locator('.combat-resolution-panel .defense-extra-cost').innerText(), '另弃1张手牌')
    assert.match(await page.locator('.combat-resolution-panel .defense-explanation').innerText(), /^进攻值1000 /)
    const chosen = kind === 'defense'
      ? await page.locator('.l12-hand[data-player-index="0"] .hand-card-wrap').first().getAttribute('data-flip-id')
      : 'fixture-support-back-row'
    if (kind === 'defense') await page.locator('.l12-hand[data-player-index="0"] .hand-card-wrap').first().click()
    else await page.locator('.my-half .formation-slot').nth(3).click()
    await page.locator('.combat-resolution-panel .primary').click()
    const command = await page.evaluate(() => window.__sentCommands.at(-1)?.command)
    assert.deepEqual(command.cardInstanceIds, [chosen], `${kind} confirm must submit the chosen instance`)
  }
  for (const observer of ['spectator', 'referee']) {
    await page.goto(`${target}?field=full&hand=6&defense=1&${observer}=1`, { waitUntil: 'domcontentloaded' })
    await page.locator('.combat-versus').waitFor()
    assert.equal(await page.locator('.combat-decision-info-trigger').count(), 0, `${observer} must not receive private defense controls`)
    assert.equal(await page.locator('.combat-resolution-panel').count(), 0, `${observer} must not receive private defense choices`)
  }
  assert.deepEqual(errors, [], 'browser page errors')
  fs.writeFileSync(path.join(output, 'results.json'), JSON.stringify({ results, errors }, null, 2))
  console.log(`Stage2C browser: ${results.length}/${results.length} decisions passed`)
} finally {
  await browser.close()
}
