import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'

// PD-01. The mobile panel's !important shorthand must leave room for the
// native arrow directive. Without overflow, retain the ordinary card spacing.
const css = readFileSync(new URL('../src/l12/mobileViewport.css', import.meta.url), 'utf8')
const strip = '.prompt-choices.prompt-card-strip'
const contract = () => {
  const rules = css.split('}').filter(x => x.includes(strip))
  const gutters = rules.find(x => x.includes('padding-inline: var(--l12-scroll-gutter-start) var(--l12-scroll-gutter-end) !important'))
  assert.ok(gutters, 'candidate row must respect both native arrow gutters')
  assert.ok(gutters.includes('[data-l12-native-scroll-arrows=true]'))
  assert.ok(gutters.includes('scroll-padding-inline:') && gutters.includes('clip-path: inset('))
  assert.ok(rules.some(x => x.includes('--l12-scroll-edge-clearance:')))
  assert.ok(rules.some(x => x.includes(':is(.l12-scroll-previous,.l12-scroll-next):disabled') && x.includes('pointer-events: none')))
}

// Optional interactive check with scripts/preview-l12-battle-layout.mjs.
async function checkBrowser(url) {
  const { chromium } = await import('playwright')
  const browser = await chromium.launch({ channel: process.env.L12_BROWSER_CHANNEL || 'msedge' })
  try {
    const page = await browser.newPage({ hasTouch: true })
    page.setDefaultTimeout(8000)
    await page.route('**/*', r => new URL(r.request().url()).origin === url.origin ? r.continue() : r.abort())
    for (const [width,height] of [[568,320],[667,375],[844,390],[390,844]]) {
      await page.setViewportSize({ width, height })
      for (const n of [10, 2]) {
        await page.goto(url + '?canvas=1&field=full&card-choice=1&choice-count=' + n)
        const row = page.locator(strip).last()
        await row.waitFor()
        await page.evaluate(() => {
          const p = window.__l12State.game.prompts[0]
          Object.assign(p, {
            kind: 'discard-or-decline', minChoose: 2, maxChoose: 2,
            presentation: { title: '〈狮心王理查一世〉、〈地主的胁迫〉', situation: '额外弃置2张手牌', instruction: '放弃则本次抵挡无效。' },
          })
          p.data.decline = '放弃'
          p.validChoices.push('decline')
        })
        await page.locator('.defense-cost-sources').waitFor()
        const cards = row.locator('.prompt-card-candidate')
        const arrows = page.locator('.l12-horizontal-scroll-arrows:has(+ ' + strip + ')')
        const next = arrows.locator('.l12-scroll-next')
        await page.waitForTimeout(100)
        if (n === 2) {
          assert.equal(await arrows.isVisible(), false)
          assert.equal(await row.evaluate(e => getComputedStyle(e).paddingLeft), '2px')
          continue
        }
        await next.waitFor()
        for (const [card,dir] of [[cards.first(),'previous'],[cards.last(),'next']]) {
          if (dir === 'next') {
            for (let i=0; i<12 && await next.isEnabled(); i++) {
              await next.tap()
              await page.waitForTimeout(70)
            }
          }
          const edge = arrows.locator('.l12-scroll-' + dir)
          assert.ok(await edge.isDisabled())
          assert.equal(await edge.evaluate(el => getComputedStyle(el).pointerEvents), 'none')
          const blocked = await card.evaluate(el => {
            const box = el.getBoundingClientRect()
            const arrow = el.parentElement.previousElementSibling.querySelector(':disabled').getBoundingClientRect()
            if (box.left < arrow.right && box.right > arrow.left && box.top < arrow.bottom && box.bottom > arrow.top) return 'overlap'
            for (const f of [0.05,0.5,0.95]) {
              for (const g of [0.05,0.5,0.95]) {
                const hit = document.elementFromPoint(box.left + box.width*f, box.top + box.height*g)
                if (!el.contains(hit)) return hit?.className || 'offscreen'
              }
            }
            return ''
          })
          assert.equal(blocked, '', width + ' ' + dir + ' hit target')
          await card.tap()
          assert.equal(await card.getAttribute('aria-pressed'), 'true')
          await card.press('Space')
          assert.equal(await card.getAttribute('aria-pressed'), 'false')
        }
        await cards.first().focus()
        for (let i = 0; i < n; i++) {
          if (i) await page.keyboard.press('Tab')
          await page.waitForTimeout(100)
          assert.ok(await cards.nth(i).evaluate(el => {
            const r = el.getBoundingClientRect()
            return document.activeElement === el && el.contains(document.elementFromPoint(r.x + r.width/2, r.y + r.height/2))
          }), 'focused candidate must be visible')
        }
        const box = await row.boundingBox()
        const x = box.x + box.width / 2, y = box.y + box.height / 2
        const end = await row.evaluate(el => el.scrollLeft)
        await page.mouse.move(x,y)
        await page.mouse.down()
        await page.mouse.move(width < height ? x : x+60, width < height ? y+60 : y, { steps: 6 })
        await page.mouse.up()
        await page.waitForFunction(n => document.querySelector('.prompt-choices.prompt-card-strip').scrollLeft < n - 20, end)
        assert.equal(await row.locator('.selected').count(), 0)
      }
      console.log('PASS candidate taps, drag, paging, keyboard and no overflow', width, height)
    }
  } finally {
    await browser.close()
  }
}

if (process.argv[2]?.startsWith('http://127.0.0.1:')) await checkBrowser(new URL(process.argv[2]))
contract()
console.log('PASS candidate scroll contract')
