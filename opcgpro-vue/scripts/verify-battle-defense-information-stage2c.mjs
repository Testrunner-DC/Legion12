import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'

const require = createRequire(import.meta.url)
const { chromium } = require(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
const target = process.argv[2] || 'http://127.0.0.1:5237/__l12_battle_preview__'
const output = path.resolve(process.env.L12_DEFENSE_OUT || 'artifacts/stage2c-defense-information')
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
  // A navigation can discard a rejected update before pageerror is delivered.
  // Capture the phase and viewport synchronously, without suppressing any warning.
  await page.addInitScript(() => {
    const trace = reason => console.info('defense-diagnostic', location.search, innerWidth, innerHeight,
      window.__l12State?.game?.revision, String(reason?.stack ?? reason))
    addEventListener('unhandledrejection', e => trace(e.reason))
    addEventListener('error', e => { if (e.error) trace(e.error) })
  })
  page.on('pageerror', error => errors.push(error.stack || error.message))
  page.on('console', message => {
    if (message.text().startsWith('defense-diagnostic')) errors.push(message.text())
    if (message.type() === 'error' || /\[Vue warn\]/.test(message.text()))
      errors.push(`${message.text()} @ ${message.location().url}`)
  })
  page.setDefaultTimeout(10000)
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    if (url.host === '127.0.0.1:8080' && url.pathname === '/api/alternate-arts')
      return route.fulfill({ json: [] })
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
    const initial = await summary.innerText()
    const readTroops = async () => Number(await summary.locator('span b').last().innerText())
    const before = await readTroops()
    if (kind === 'defense') {
      assert.match(initial,/选择抵挡手牌[\s\S]*进攻值[\s\S]*抵挡兵力[\s\S]*已选 0 张/)
      assert.equal(before,0)
      assert(await panel.getByRole('button',{name:'确认抵挡'}).isDisabled())
      if (!viewport.mobile) assert.match(await actor.innerText(),/进攻主宰/)
    } else {
      assert.match(await actor.innerText(), /进攻/)
      // In the compact dock the versus header replaces the repeated actor badge.
      const context = viewport.mobile ? page.locator('.defense-versus') : actor
      assert.ok(await context.isVisible())
      const actorBox = await context.boundingBox(), summaryBox = await summary.boundingBox()
      const follows = viewport.mobile && viewport.height > viewport.width
        ? summaryBox.x + summaryBox.width <= actorBox.x + 1
        : actorBox.y + actorBox.height <= summaryBox.y + 1
      assert.ok(follows, 'support summary must follow the actor row')
      assert.match(initial, /支援[\s\S]*进攻值[\s\S]*合计兵力[\s\S]*选择后排军团/)
      assert.ok(before > 0)
    }
    assert.equal(await panel.locator('.defense-extra-cost').count(), 0)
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
    assert.match(selected, kind === 'defense' ? /已选 1 张/ : /合计兵力[\s\S]*(将阵亡|已选 1 个)/)
    assert.ok(await readTroops() > before)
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
    assert.match(await page.locator('.combat-resolution-panel .defense-explanation').innerText(), /进攻值\s*1000/)
    const chosen = kind === 'defense'
      ? await page.locator('.l12-hand[data-player-index="0"] .hand-card-wrap').first().getAttribute('data-flip-id')
      : 'fixture-support-back-row'
    if (kind === 'defense') await page.locator('.l12-hand[data-player-index="0"] .hand-card-wrap').first().click()
    else await page.locator('.my-half .formation-slot').nth(3).click()
    await page.locator('.combat-resolution-panel .primary').click()
    const command = await page.evaluate(() => window.__sentCommands.at(-1)?.command)
    assert.deepEqual(command.cardInstanceIds, [chosen], `${kind} confirm must submit the chosen instance`)
  }
  for (const viewport of viewports) {
    await page.setViewportSize(viewport)
    await page.goto(target + '?' + (viewport.mobile ? 'mobile=1&canvas=1&' : '') + 'hand=6&field=full&defense=1&richard-tax=1')
    const panel = page.locator('.combat-resolution-panel.master-defense')
    await panel.waitFor()
    const ids = await page.evaluate(() => {
      const game = window.__l12State.game
      const hand = game.players[0].hand
      game.pendingDefense.attackValue = 5000
      game.players[1].field[0][0].tapped = true
      hand[0].troops = 3000
      hand[1].troops = 2000
      hand[2].cardType = 'tactic'
      return hand.map(c => c.instanceId)
    })
    const cards = page.locator('.l12-hand[data-player-index="0"] .hand-card-wrap')
    const confirm = panel.getByRole('button',{ name:'确认抵挡' })
    const tally = panel.locator('.guard-tally')
    await cards.nth(2).click()
    assert.match(await tally.innerText(),/已选 0 张/)
    await cards.first().click()
    assert.match(await tally.innerText(),/还差 2000/)
    assert(await confirm.isDisabled())
    await cards.nth(1).click()
    assert.equal(await cards.locator('.hand-check').count(),2)
    assert.equal(await tally.locator('span b').last().innerText(),'5000')
    assert(await confirm.isEnabled())
    assert.equal(await panel.locator('.defense-extra-cost').innerText(),'另弃1张手牌')
    await visibleDecisionButtons(panel,'抵挡','multi with tax')
    await page.locator(viewport.mobile ? '.combat-decision-minimize' : '.defense-dock-fold').click()
    await page.evaluate(() => {
      const game = window.__l12State.game
      game.pendingDefense = {...game.pendingDefense}
      game.revision++
    })
    const restore = page.locator(viewport.mobile ? '.combat-decision-restore' : '.defense-dock-restore')
    assert.match(await restore.innerText(),/2 张/)
    await visibleHitbox(restore,'folded defense')
    await restore.click()
    assert.match(await tally.innerText(),/已选 2 张/)
    await cards.nth(1).click()
    assert(await confirm.isDisabled())
    await cards.nth(1).click()
    assert.equal(await page.evaluate(() => window.__sentCommands?.length ?? 0),0)
    await confirm.click()
    const command = await page.evaluate(() => window.__sentCommands.at(-1)?.command)
    assert.equal(command.type,'resolveDefense')
    assert.deepEqual(command.cardInstanceIds,ids.slice(0,2))
    results.push({viewport:viewport.width+'x'+viewport.height,kind:'multi'})
  }
  for (const viewport of viewports) {
    await page.setViewportSize(viewport)
    await page.goto(target + '?' + (viewport.mobile ? 'mobile=1&canvas=1&' : '') + 'field=full&support=1&richard-tax=1')
    const panel = page.locator('.combat-resolution-panel.support-defense')
    await panel.waitFor()
    const ids = await page.evaluate(() => {
      const g = window.__l12State.game
      const [front, back] = g.players[0].field
      g.pendingDefense.attackValue = 9000
      g.pendingDefense.target.instanceId = front[1].instanceId
      front[1].troops = 4000
      back[0].activeKeywords = []
      back[1] = { ...back[0], name:'同列', instanceId:'same-column', troops:3000 }
      back[2] = { ...back[0], name:'协防', instanceId:'cooperative', troops:2000, activeKeywords:['协防'] }
      g.revision++
      return [back[1].instanceId,back[2].instanceId]
    })
    const slots = page.locator('.my-half .formation-slot')
    const links = page.locator('.support-connection')
    const confirm = panel.getByRole('button',{name:'确认支援'})
    await slots.nth(3).click()
    assert.equal(await page.locator('.my-half .prompt-selected').count(),0)
    await slots.nth(4).click()
    assert.match(await panel.innerText(),/还差 2000/)
    assert(await confirm.isDisabled())
    await slots.nth(5).click()
    await links.nth(1).waitFor()
    assert.equal(await slots.nth(5).getAttribute('aria-pressed'),'true')
    assert.equal(await panel.locator('.guard-tally span b').last().innerText(),'9000')
    assert.match(await panel.innerText(),/所选 2 个军团将阵亡/)
    assert(await confirm.isEnabled())
    await visibleDecisionButtons(panel,'支援','joint support with tax')
    await page.locator(viewport.mobile ? '.combat-decision-minimize' : '.defense-dock-fold').click()
    await page.evaluate(() => { window.__l12State.game.revision++ })
    const restore = page.locator(viewport.mobile ? '.combat-decision-restore' : '.defense-dock-restore')
    assert.match(await restore.innerText(),/恢复支援.*2 个/)
    await restore.click()
    await page.evaluate(() => { window.__l12State.game.players[0].field[1][2].cannotSupport = true })
    await links.nth(1).waitFor({ state:'detached' })
    assert(await confirm.isDisabled())
    await page.evaluate(() => { window.__l12State.game.players[0].field[1][2].cannotSupport = false })
    await slots.nth(5).click()
    await page.evaluate(() => {
      const game = window.__l12State.game
      game.players[0].field[1][0].activeKeywords = ['协防']
      game.revision++
    })
    await slots.nth(3).click()
    await links.nth(2).waitFor()
    assert.match(await panel.innerText(),/所选 3 个军团将阵亡/)
    await slots.nth(3).click()
    await confirm.click()
    const command = await page.evaluate(() => window.__sentCommands.at(-1)?.command)
    assert.equal(command.type,'resolveDefense')
    assert.deepEqual(command.cardInstanceIds,ids)
    results.push({viewport:viewport.width+'x'+viewport.height,kind:'joint-support'})
  }
  await page.goto(target + '?field=full&support=1')
  await page.locator('.my-half .formation-slot').nth(3).click()
  await page.locator('.support-connection').waitFor()
  await page.evaluate(() => {
    const g = window.__l12State.game
    g.pendingDefense.combatId = 'another-attack'
    g.revision++
  })
  await page.locator('.support-connection').waitFor({ state:'detached' })
  assert.equal(await page.locator('.my-half .prompt-selected').count(),0)
  await page.evaluate(() => { window.__l12State.game.players[0].field[1].fill(null) })
  assert.match(await page.locator('.support-defense').innerText(), /没有可支援的军团/)
  assert(await page.locator('.support-defense .primary').isDisabled())
  assert(await page.locator('.support-defense .danger').isEnabled())
  for (const observer of ['spectator', 'referee']) for (const kind of ['defense', 'support']) {
    await page.goto(`${target}?field=full&hand=6&${kind}=1&${observer}=1`, { waitUntil: 'domcontentloaded' })
    await page.locator('.combat-versus').waitFor()
    assert.equal(await page.locator('.support-connection,.my-half .formation-slot.targetable').count(),0)
    assert.equal(await page.locator('.combat-decision-info-trigger').count(), 0, `${observer} must not receive private defense controls`)
    assert.equal(await page.locator('.combat-resolution-panel').count(), 0, `${observer} must not receive private defense choices`)
  }
  fs.writeFileSync(path.join(output, 'results.json'), JSON.stringify({ results, errors }, null, 2))
  assert.deepEqual(errors, [], 'browser page errors')
  console.log(`Stage2C browser: ${results.length}/${results.length} decisions passed`)
} finally {
  await browser.close()
}
