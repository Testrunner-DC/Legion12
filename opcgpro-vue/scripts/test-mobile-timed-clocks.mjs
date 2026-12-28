import assert from 'node:assert/strict'
import { chromium } from 'playwright'

// Run against preview-l12-battle-layout.mjs. A mounted clock can still be outside
// its scrollport. Check the actual glyphs before any user interaction.
const target = process.argv[2] || 'http://127.0.0.1:5191/__l12_battle_preview__'
const layouts = [
  [568, 320], [667, 375], [844, 390], [320, 568], [390, 844],
  [320, 568, 'portrait'], [360, 640, 'portrait'], [390, 844, 'portrait'],
]
const cases = [
  ['本次', 'activePlayer=0&operationMs=240000&totalMs=7200000'],
  ['本次', 'activePlayer=1&disconnected=0&reconnectMs=120000'],
  ['重连', 'activePlayer=1&disconnected=1&reconnectMs=120000'],
  ['准备', 'clockPhase=Mulligan&activePlayer=0&operationMs=90000'],
  ['重连', 'clockPhase=Mulligan&disconnected=0&activePlayer=0'],
  ['', ''],
]

function checkClocks({ label, query }) {
  const clocks = [...document.querySelectorAll('.mobile-timed-clocks .mobile-rail-clock')]
  if (!label) return clocks.length ? ['untimed room shows clocks'] : []
  const results = []
  const problems = []
  if (clocks.length !== 1) problems.push('expected a single shared clock')
  const expected = query.includes('activePlayer=1') ? 'side-opponent' : 'side-my'
  for (const side of [expected]) {
    const clock = clocks.find(node => node.classList.contains(side))
    if (!clock || clock.querySelectorAll('b').length !== 2) {
      problems.push(side + ' missing values')
      continue
    }
    if (!clock.innerText.includes(label)) problems.push('missing ' + label)
    const portrait = document.documentElement.hasAttribute('data-l12-battle-portrait')
    const notice = clock.parentElement.querySelector('.operation-deadline-notice .deadline-short')
    const heading = clock.querySelector('strong')
    const status = portrait && notice ? notice : heading
    if (!status?.innerText.trim()) problems.push('missing visible status')
    if (portrait && query.includes('clockPhase=Mulligan') && query.includes('disconnected=0')
      && !notice?.innerText.includes('重连')) problems.push('missing compact reconnect notice')
    if (portrait && document.querySelector('.l12-prompt-overlay:is(.waiting,.mulligan-open):not(.minimized)')) {
      const overlay = document.querySelector('.l12-prompt-overlay:is(.waiting,.mulligan-open):not(.minimized)')
      const veil = getComputedStyle(overlay, '::before')
      if (getComputedStyle(overlay).backdropFilter !== 'none'
        || (veil.backdropFilter !== 'none' && parseFloat(veil.top) < clock.getBoundingClientRect().bottom - 1))
        problems.push('clock obscured by prompt blur')
    }
    for (const node of [status, ...clock.querySelectorAll('small, b')].filter(Boolean)) {
      const range = document.createRange()
      range.selectNodeContents(node)
      const box = range.getBoundingClientRect()
      const id = side + ' ' + node.innerText
      if (!box.width || !box.height || box.left < -1 || box.top < -1 ||
          box.right > innerWidth + 1 || box.bottom > innerHeight + 1) problems.push(id + ' offscreen')
      for (let parent = node; parent; parent = parent.parentElement) {
        const css = getComputedStyle(parent)
        const rect = parent.getBoundingClientRect()
        if (css.visibility === 'hidden' || css.opacity === '0' ||
            (css.overflowX !== 'visible' && (box.left < rect.left - 1 || box.right > rect.right + 1)) ||
            (css.overflowY !== 'visible' && (box.top < rect.top - 1 || box.bottom > rect.bottom + 1))) {
          problems.push(id + ' clipped by ' + parent.className)
          break
        }
      }
      results.push({ id, box })
    }
  }
  for (const node of document.querySelectorAll('.mobile-battle-dock button, .mobile-battle-dock .player-panel')) {
    results.push({ id: node.className, box: node.getBoundingClientRect(), control: true })
  }
  for (const [i, a] of results.entries()) {
    if (a.control) continue
    for (const b of results.slice(i + 1)) {
      if (Math.min(a.box.right, b.box.right) - Math.max(a.box.left, b.box.left) > 1 &&
          Math.min(a.box.bottom, b.box.bottom) - Math.max(a.box.top, b.box.top) > 1)
        problems.push(a.id + ' overlaps ' + b.id)
    }
  }
  return problems
}

const browser = await chromium.launch({ channel: 'msedge', headless: true })
try {
  for (const [width, height, orientation = 'landscape'] of layouts) {
    const page = await browser.newPage({ viewport: { width, height }, isMobile: true, hasTouch: true })
    await page.route('**/*', route => new URL(route.request().url()).hostname === '127.0.0.1'
      ? route.continue() : route.abort())
    await page.addInitScript(mode => localStorage.setItem('l12-battle-orientation-v1', mode), orientation)
    for (const [label, query] of cases) {
      const clock = query ? '&rankedClock=1&' + query : ''
      await page.goto(target + '?mobile=1&canvas=1&field=full&hand=15' + clock, { waitUntil: 'domcontentloaded' })
      await page.locator('.mobile-battle-dock__route button').first().waitFor()
      if (label) await page.locator('.mobile-timed-clocks b').first().waitFor({ state: 'attached' })
      await page.evaluate(() => document.fonts.ready)
      await page.waitForTimeout(260)
      assert.equal(await page.locator('html[data-l12-battle-portrait]').count(), Number(orientation === 'portrait'))
      assert.deepEqual(await page.evaluate(checkClocks, {label,query}), [], [width, height, orientation, query].join(' '))
    }
    await page.close()
  }
  console.log('Visible mobile clocks:', layouts.length * cases.length, 'cases passed')
} finally {
  await browser.close()
}
