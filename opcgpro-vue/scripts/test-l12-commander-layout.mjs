import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { parse, compileStyle } from '@vue/compiler-sfc'

// 2026-12-02：把「.master-marker-track 必须 absolute」从字符串断言升级为**计算样式断言**。
// 之前的字符串检查（check-ui-contracts 里 includes('.master-marker-track{position:absolute')）
// 在真实 bug 面前是绿的：基础规则确实写着 absolute，但后面一条 position:relative 覆盖了它，
// 字符串还在，布局已经错——圆形图标轨回到网格流，把主宰挤到圣物列、圣物挤到第二行。
// 这里改成把真实 SFC 样式注入页面，直接读 getComputedStyle 与几何。

const root = path.resolve(import.meta.dirname, '..')
const source = fs.readFileSync(path.join(root, 'src/l12/game/PlayerMat.vue'), 'utf8')
const { descriptor } = parse(source, { filename: 'PlayerMat.vue' })
assert.ok(descriptor.styles.length, 'PlayerMat.vue 必须包含样式块')

// 真实级联才有意义：组件的 display/grid 定义在全局 style.css 里，
// 只注入 SFC 样式会得到 static 的假绿/假红。这里把两者一起注入。
const globalCss = fs.readFileSync(path.join(root, 'src/style.css'), 'utf8')
const componentCss = descriptor.styles.map(style => compileStyle({
  source: style.content, filename: 'PlayerMat.vue', id: 'data-v-marker-check', scoped: false,
}).code).join('\n')
const css = globalCss + '\n' + componentCss

const require = createRequire(import.meta.url)
const { chromium } = require(process.env.L12_PLAYWRIGHT || 'playwright')

const browser = await chromium.launch(process.env.L12_CHROMIUM_EXECUTABLE ? { headless: true, executablePath: process.env.L12_CHROMIUM_EXECUTABLE } : { headless: true, channel: 'chrome' })
try {
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } })
  await page.setContent(`<!doctype html><html><head><style>${css}</style></head><body>
    <section class="l12-player-mat" data-player-index="0" data-tutorial-player-index="0">
      <div class="commander-zone">
        <div class="master-marker-track canopic"><button class="canopic-orb"><img alt="x"></button><button class="canopic-orb"><img alt="y"></button></div>
        <div class="master-column"><button class="mini-master"></button></div>
        <div class="relic-zone"></div>
      </div>
      <div class="battle-zone"><div class="formation"></div></div>
    </section></body></html>`)
  await page.waitForTimeout(60)

  const report = await page.evaluate(() => {
    const box = selector => {
      const element = document.querySelector(selector)
      if (!element) return null
      const rect = element.getBoundingClientRect()
      return { left: Math.round(rect.left), top: Math.round(rect.top), width: Math.round(rect.width), height: Math.round(rect.height), right: Math.round(rect.right), bottom: Math.round(rect.bottom) }
    }
    const track = document.querySelector('.master-marker-track')
    return { position: getComputedStyle(track).position, commander: box('.commander-zone'), master: box('.mini-master'), relic: box('.relic-zone'), track: box('.master-marker-track') }
  })

  let assertions = 0
  const check = (condition, message) => { assertions += 1; assert.ok(condition, message) }

  check(report.position === 'absolute', `圆形图标轨的计算样式必须是 absolute，实际是 ${report.position}（出现覆盖规则会让它回到网格流）`)
  const overlapY = Math.min(report.master.bottom, report.relic.bottom) - Math.max(report.master.top, report.relic.top)
  const minHeight = Math.min(report.master.height, report.relic.height)
  check(overlapY >= minHeight * 0.5, `主宰与圣物必须并排（纵向重叠过半），实际重叠 ${overlapY}px / 较小高度 ${minHeight}px：master=${JSON.stringify(report.master)} relic=${JSON.stringify(report.relic)}`)
  check(report.master.right <= report.relic.left + 1, '主宰不得与圣物区域重叠')
  check(report.master.width > report.relic.width, `主宰列必须比圣物宽（140 vs 132.25 的网格列）：master=${report.master.width}, relic=${report.relic.width}`)
  check(report.track.bottom <= report.master.top + 1, '圆形图标轨必须压在主宰上方，不得占掉主宰的网格单元')
  check(report.track.left >= report.commander.left - 1 && report.track.right <= report.commander.right + 1, '圆形图标轨横向必须仍在指挥官区内')

  // 灵敏度自检：把历史上的错误覆盖规则临时加回页面，断言本守卫确实会变红。
  // 没有这一步，"6 条断言全绿"无法区分"布局正确"和"断言根本没生效"。
  await page.addStyleTag({ content: '.master-marker-track{position:relative}' })
  await page.waitForTimeout(60)
  const regression = await page.evaluate(() => {
    const track = document.querySelector('.master-marker-track')
    const master = document.querySelector('.mini-master').getBoundingClientRect()
    const relic = document.querySelector('.relic-zone').getBoundingClientRect()
    return { position: getComputedStyle(track).position, sideBySide: Math.abs(master.top - relic.top) < 40 }
  })
  check(regression.position !== 'absolute', '灵敏度自检：重新加入 position:relative 覆盖后，计算样式必须不再是 absolute')
  console.log('  （灵敏度自检通过：错误覆盖会被本守卫识别）')

  console.log(`L12 commander layout (computed) passed: ${assertions} assertions; master=${report.master.width}px relic=${report.relic.width}px track=${report.position}`)

  // 战场六格：取 GameBoard.vue 里那条**真实声明**，注入后测几何。
  // 只查 "justify-content:center" 这个字符串是不够的——之前正是别的覆盖规则让 end 生效。
  const boardSource = fs.readFileSync(path.join(root, 'src/l12/game/GameBoard.vue'), 'utf8')
  const formationRule = boardSource.match(/\.felt-board :deep\(\.formation\)\{([^}]*)\}/)
  assert.ok(formationRule, 'GameBoard.vue 必须保留 .felt-board :deep(.formation) 规则')
  // display:grid 来自全局 style.css；只注入组件规则会得到 display:block 的假结果。
  const globalCssForGrid = fs.readFileSync(path.join(root, 'src/style.css'), 'utf8')
  await page.setContent(`<!doctype html><html><head><style>
    ${globalCssForGrid}
    .felt-board{width:636px}
    .formation{${formationRule[1]}}
  </style></head><body>
    <div class="felt-board"><div class="battle-zone"><div class="formation">${'<div class="formation-slot"></div>'.repeat(6)}</div></div></div>
  </body></html>`)
  await page.waitForTimeout(60)
  const grid = await page.evaluate(() => {
    const formation = document.querySelector('.formation')
    const box = formation.getBoundingClientRect()
    const slots = [...formation.querySelectorAll('.formation-slot')].slice(0, 3).map(item => item.getBoundingClientRect())
    const left = Math.min(...slots.map(item => item.left))
    const right = Math.max(...slots.map(item => item.right))
    const steps = slots.slice(1).map((item, index) => Math.round(item.left - slots[index].left))
    return { justify: getComputedStyle(formation).justifyContent, leftGap: Math.round(left - box.left), rightGap: Math.round(box.right - right), steps }
  })
  check(Math.abs(grid.leftGap - grid.rightGap) <= 1, `战场六格必须在战场列内居中：左空 ${grid.leftGap} / 右空 ${grid.rightGap}（原始实现是 end，会变成左大右 0）`)
  check(grid.steps.every(step => step === grid.steps[0]), `六格必须等距排布：实测步距 ${grid.steps.join('/')}`)
  check(grid.steps[0] <= 181, `六格必须保持贴合（步距不得因居中而被拉开）：实测 ${grid.steps[0]}px`)

  // 灵敏度自检：用同一段声明的历史版本（end）重渲染，居中断言必须失败。
  assert.ok(formationRule[1].includes('justify-content:center'), '战场列规则必须显式写 justify-content:center')
  await page.setContent(`<!doctype html><html><head><style>
    ${globalCssForGrid}
    .felt-board{width:636px}
    .formation{${formationRule[1].replace('justify-content:center', 'justify-content:end')}}
  </style></head><body>
    <div class="felt-board"><div class="battle-zone"><div class="formation">${'<div class="formation-slot"></div>'.repeat(6)}</div></div></div>
  </body></html>`)
  await page.waitForTimeout(60)
  const regressed = await page.evaluate(() => {
    const formation = document.querySelector('.formation')
    const box = formation.getBoundingClientRect()
    const slots = [...formation.querySelectorAll('.formation-slot')].slice(0, 3).map(item => item.getBoundingClientRect())
    return Math.round(Math.min(...slots.map(item => item.left)) - box.left)
  })
  check(regressed > 1, '灵敏度自检：改回 justify-content:end 后左空必须大于 1px')
  console.log(`L12 formation layout (computed) passed: justify=${grid.justify} leftGap=${grid.leftGap} rightGap=${grid.rightGap} step=${grid.steps[0]}px`)
} finally {
  await browser.close()
}
