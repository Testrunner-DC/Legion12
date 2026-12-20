import assert from 'node:assert/strict'

// Exercise the real teaching layer without taking over the player's choice.
export async function inspectResponseCoach(page, sentCount) {
  const shell = page.locator('.tutorial-guidance-shell.coach')
  const locate = shell.locator('.coach-locate')
  const detail = shell.locator('.coach-detail')
  const copy = shell.locator('.tutorial-step-copy')
  const before = await sentCount()
  const selected = () => page.locator('[data-tutorial-choice][aria-pressed=true], [data-tutorial-choice].selected')
    .evaluateAll(items => items.map(item => item.dataset.tutorialChoice))
  const choices = await selected()
  await detail.click()
  const heading = await shell.locator('#response-explanation h2').innerText()
  assert.match(await shell.innerText(), /金色虚线/)
  await locate.click()
  await page.waitForSelector('.tutorial-guide-layer.located .tutorial-focus-ring')
  assert.equal(await detail.getAttribute('aria-expanded'), 'false')
  assert.deepEqual(await selected(), choices)
  assert.equal(await sentCount(), before, 'Locating a recommendation must not send a game command')
  for (const button of [locate, detail]) {
    const box = await button.boundingBox()
    assert(box && box.width >= 43.9 && box.height >= 43.9, 'Coach button below touch size')
  }
  const geometry = await shell.evaluate(el => {
    const bounds = el.getBoundingClientRect()
    const overlaps = item => {
      const r = item.getBoundingClientRect()
      return Math.min(r.bottom, bounds.bottom) - Math.max(r.top, bounds.top) > 2
        && Math.min(r.right, bounds.right) - Math.max(r.left, bounds.left) > 2
    }
    const rings = [...document.querySelectorAll('.tutorial-guide-layer.coach .tutorial-focus-ring')]
    return { rings: rings.length, blocked: rings.some(overlaps),
      dashed: rings.every(r => getComputedStyle(r).borderTopStyle === 'dashed'),
      fits: bounds.left >= -1 && bounds.top >= -1 && bounds.right <= innerWidth + 1 && bounds.bottom <= innerHeight + 1 }
  })
  assert(geometry.rings && geometry.dashed && geometry.fits && !geometry.blocked, JSON.stringify(geometry))
  return { title: heading, body: await copy.innerText(), geometry, bounds: await shell.boundingBox() }
}
