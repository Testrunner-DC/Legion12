import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { parse, compileStyle } from '@vue/compiler-sfc'

// 2026-12-02：手牌区与数值浮标的**计算样式**守卫。
// 这两处都出过真实问题（手牌尺寸/溢出、浮标字号被固定成 14px 破坏语义令牌、
// 浮标动画不受 --l12-animation-scale 控制），而原守卫只检查源码字符串。

const root = path.resolve(import.meta.dirname, '..')
const globalCss = fs.readFileSync(path.join(root, 'src/style.css'), 'utf8')
const matSource = fs.readFileSync(path.join(root, 'src/l12/game/PlayerMat.vue'), 'utf8')
const { descriptor } = parse(matSource, { filename: 'PlayerMat.vue' })
const matCss = descriptor.styles.map(style => compileStyle({ source: style.content, filename: 'PlayerMat.vue', id: 'data-v-metrics', scoped: false }).code).join('\n')

const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const browser = await chromium.launch({ headless: true, channel: 'chrome' })
try {
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } })
  await page.setContent(`<!doctype html><html><head><style>${globalCss}\n${matCss}</style></head><body>
    <div class="l12-hand" data-cards="5">${Array.from({ length: 5 }, () => '<div class="card-tile"></div>').join('')}</div>
    <div class="value-badge"><b class="value-delta">+2</b></div>
    <div class="value-badge"><b class="value-delta gain">+3</b></div>
    </body></html>`)
  await page.waitForTimeout(60)

  const measure = () => page.evaluate(() => {
    const hand = document.querySelector('.l12-hand')
    const tile = document.querySelector('.l12-hand .card-tile')
    const loss = document.querySelector('.value-delta:not(.gain)')
    const gain = document.querySelector('.value-delta.gain')
    const lossStyle = getComputedStyle(loss)
    const handStyle = getComputedStyle(hand)
    const tileRect = tile.getBoundingClientRect()
    return {
      handHeight: Math.round(hand.getBoundingClientRect().height),
      handOverflowX: handStyle.overflowX,
      tileWidth: Math.round(tileRect.width),
      tileHeight: Math.round(tileRect.height),
      deltaPosition: lossStyle.position,
      deltaPointer: lossStyle.pointerEvents,
      deltaFontFamily: lossStyle.fontFamily.slice(0, 20),
      deltaDuration: lossStyle.animationDuration,
      lossColor: lossStyle.color,
      gainColor: getComputedStyle(gain).color,
      boardCopy: getComputedStyle(document.documentElement).getPropertyValue('--l12-board-copy').trim(),
    }
  })

  const atScale1 = await measure()
  await page.addStyleTag({ content: ':root{--l12-animation-scale:0}' })
  await page.waitForTimeout(60)
  const atScale0 = await measure()

  let assertions = 0
  const check = (condition, message) => { assertions += 1; assert.ok(condition, message) }
  const ratio = atScale1.tileWidth / atScale1.tileHeight
  // 手牌区高度必须是固定的：真实问题是"手牌一多就把棋盘顶上去"，
  // 所以判据不是某个具体数值，而是**加牌后高度不变**。
  await page.evaluate(() => {
    const hand = document.querySelector('.l12-hand')
    for (let i = 0; i < 7; i += 1) { const tile = document.createElement('div'); tile.className = 'card-tile'; hand.appendChild(tile) }
  })
  await page.waitForTimeout(60)
  const withTwelve = await page.evaluate(() => Math.round(document.querySelector('.l12-hand').getBoundingClientRect().height))
  check(Math.abs(withTwelve - atScale1.handHeight) <= 1, `手牌从 5 张加到 12 张时手牌区高度必须不变：5 张=${atScale1.handHeight}px，12 张=${withTwelve}px`)
  check(atScale1.handHeight >= 60 && atScale1.handHeight <= 160, `手牌区高度应在 60–160px 之间，实际 ${atScale1.handHeight}px`)
  check(Math.abs(ratio - 72 / 100) <= 0.03, `手牌卡牌必须保持 72:100 的卡面比例，实际 ${atScale1.tileWidth}x${atScale1.tileHeight}`)
  check(atScale1.deltaPosition === 'absolute', `数值浮标必须是绝对定位，实际 ${atScale1.deltaPosition}`)
  check(atScale1.deltaPointer === 'none', `数值浮标不得拦截点击，实际 pointer-events=${atScale1.deltaPointer}`)
  check(atScale1.deltaDuration === '1.1s', `关动画前浮标时长应为 1.1s（由 --l12-animation-scale 驱动），实际 ${atScale1.deltaDuration}`)
  check(Number(atScale0.deltaDuration.replace('s', '')) < 0.001, `--l12-animation-scale:0 时浮标时长必须归零，实际 ${atScale0.deltaDuration}`)
  check(atScale1.lossColor !== atScale1.gainColor, `掉血与恢复必须用不同颜色，实际都是 ${atScale1.lossColor}`)

  console.log(`L12 board metrics (computed) passed: ${assertions} assertions; hand=${atScale1.handHeight}px tile=${atScale1.tileWidth}x${atScale1.tileHeight} delta=${atScale1.deltaDuration}→${atScale0.deltaDuration}`)
} finally {
  await browser.close()
}
