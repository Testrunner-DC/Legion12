import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { execFileSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'
import { createServer } from 'vite'

// Real editor, locally intercepted read-only season catalog, no article writes or publication.
const root = fileURLToPath(new URL('../', import.meta.url))
const output = process.env.L12_ARTICLE_SEASON_OUTPUT, cache = process.env.L12_WORK_CACHE
const guarded = [output, cache, process.env.TEMP, process.env.TMP, process.env.TMPDIR]
assert.ok(guarded.every(value => value && /^D:[\\/]/i.test(value)), 'Set D-only article output, cache and temp roots')
const quote = value => "'" + value.replaceAll("'", "''") + "'"
execFileSync(process.env.L12_PWSH || 'pwsh', ['-NoProfile', '-NonInteractive', '-Command',
  '. ' + quote(path.resolve(root, '../ops/windows/L12GeneratedStorage.ps1')) + '\n'
  + guarded.map(value => '$null=Assert-L12GeneratedPath -Path ' + quote(value) + " -Purpose 'season article editor'").join('\n')],
{stdio: 'pipe', timeout: 15000, windowsHide: true})
fs.mkdirSync(output, {recursive: true})
fs.mkdirSync(cache, {recursive: true})
const cards = JSON.parse(fs.readFileSync(path.join(root, 'public/data/l12/cards.s1.json'), 'utf8').replace(/^\uFEFF/, ''))
const cardId = cards.find(card => card.cardType === 'legion').id
const [master, exception] = cards.filter(card => card.cardType === 'master').map(card => card.id)
const disasters = ['01','02','03','04','05','06','07','08','10'].map(n => 'S01-DS' + n)
const season = (name, seasonId, revision) => ({
  name, seasonId, revision, createdBy: 'private-account', configuration: {
    disasterPool: {cardIds: disasters},
    ranked: {message: 'private-config'},
    cardRestrictions: [{cardId, maxCopies: 2, excludedMasterIds: [exception], reason: 'private-note'},
      {cardId, maxCopies: 1, masterId: master, reason: 'private-note'}],
  },
})
const catalog = {current: season('现赛季', 'S1', 9), next: season('春季预告', '', 3)}
const text = (id, value) => ({id, type: 'paragraph', text: value, align: 'left', marks: []})
const initial = [text('intro', '公告开头'), text('tail', '公告结尾'), {id: 'card', type: 'card', cardId},
  {id: 'deck', type: 'publicDeck', reference: '23456789ABCD'}]
const entry = `
import {createApp,h,ref} from 'vue'
import {createRouter,createMemoryHistory} from 'vue-router'
import {l12State} from '/src/l12/net'
import {authState,platformState} from '/src/l12/platform'
import Editor from '/src/l12/site/ArticleDocumentEditor.vue'
import '/src/style.css'
l12State.endpoint=location.origin.replace(/^http/,'ws')+'/ws'
platformState.token='local-fixture'
platformState.account={id:'editor',role:'admin',permissions:['admin.operations.read']}
authState.initialized=authState.verified=true
const router=createRouter({history:createMemoryHistory(),routes:[{path:'/',component:{render:()=>null}},{path:'/decks/:deckId',name:'public-deck-detail',component:{render:()=>null}}]})
await router.push('/')
const key=ref(0), body=ref(JSON.stringify({format:'l12-blocks',version:1,blocks:${JSON.stringify(initial)}}))
window.fixture={body,reopen(){key.value++},revoke(){platformState.account.permissions=[]}}
createApp({render:()=>h(Editor,{key:key.value,modelValue:body.value,'onUpdate:modelValue':value=>body.value=value})}).use(router).mount('#app')
`
const data = {reads: 0, blocked: [], errors: [], passed: []}
let server, context, page, unavailable = false
try {
  server = await createServer({root, configLoader: 'runner', cacheDir: path.join(cache, 'vite'),
    server: {host: '127.0.0.1', port: 0, hmr: false}, plugins: [{
      name: 'local-season-article-fixture',
      resolveId(id) { if (id === '/__season_editor.js') return id },
      load(id) { if (id === '/__season_editor.js') return entry },
      configureServer(vite) { vite.middlewares.use((req, res, next) => {
        if (req.url !== '/__season_editor') return next()
        res.setHeader('Content-Type', 'text/html')
        res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><body style="margin:0;background:#080d12;color:#eee"><div id="l12-landscape-teleports"></div><div id="app"></div><script type="module" src="/__season_editor.js"></script>')
      }) },
    }]})
  await server.listen()
  const origin = 'http://127.0.0.1:' + server.httpServer.address().port
  const {chromium} = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT
    || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
  context = await chromium.launchPersistentContext(path.join(cache, 'browser-profile'), {
    channel: 'msedge', headless: true, viewport: {width: 1360, height: 880}, reducedMotion: 'reduce',
  })
  await context.routeWebSocket(/.*/, socket => socket.close())
  await context.route('**/*', route => {
    const request = route.request(), url = new URL(request.url())
    if (url.origin !== origin || request.method() !== 'GET') { data.blocked.push(url.pathname); return route.abort() }
    if (url.pathname === '/api/admin/seasons') {
      data.reads++
      return unavailable ? route.fulfill({status: 400, json: {}}) : route.fulfill({json: catalog})
    }
    if (url.pathname === '/api/public-decks/23456789ABCD/current') return route.fulfill({status: 404, json: {}})
    if (url.pathname.startsWith('/api/')) { data.blocked.push(url.pathname); return route.abort() }
    if (url.pathname.startsWith('/card-assets/')) {
      const base = path.resolve('D:/L12-assets/published/current')
      const file = path.resolve(base, decodeURIComponent(url.pathname.slice('/card-assets/'.length)))
      return file.startsWith(base + path.sep) && fs.existsSync(file) ? route.fulfill({path: file}) : route.abort()
    }
    return route.continue()
  })
  page = await context.newPage()
  page.setDefaultTimeout(12000)
  page.on('pageerror', error => data.errors.push(error.message))
  await page.goto(origin + '/__season_editor')
  const blocks = () => page.evaluate(() => JSON.parse(window.fixture.body.value).blocks)
  const button = (name, parent = page) => parent.getByRole('button', {name, exact: typeof name === 'string'})
  const panel = page.locator('.season-picker')
  const next = button(/下赛季草稿/, panel)
  const checkFit = async selector => assert.ok(await page.locator(selector).evaluate(node => node.scrollWidth <= node.clientWidth + 1), selector)
  await page.locator('[data-block-id="intro"]').click()
  assert.equal(data.reads, 0)
  await button('＋ 赛季天灾').click()
  await next.click()
  assert.match(await next.innerText(), /春季预告 · 待编号 · r3/)
  await panel.locator('.disaster-grid button:enabled').first().click()
  await page.locator('.catalog-detail-dialog').waitFor()
  await page.keyboard.press('Escape')
  await page.locator('.catalog-detail-dialog').waitFor({state: 'hidden'})
  await panel.waitFor()
  await checkFit('.season-scroll')
  await page.screenshot({path: path.join(output, 'disaster.png')})
  await button('插入赛季天灾', panel).click()
  const inserted = await blocks()
  assert.deepEqual(inserted[1].disasterCardIds, disasters)
  assert.equal(inserted[1].sourceSlot, 'next')
  assert.deepEqual(inserted.filter(block => block.type !== 'seasonDisasters'), initial)
  data.passed.push('cursor insertion, disaster order, details and old content')
  await page.setViewportSize({width: 375, height: 740})
  await button('＋ 赛季禁限').click()
  await next.click()
  assert.doesNotMatch(await panel.innerText(), /private-/)
  await checkFit('.season-scroll')
  await page.screenshot({path: path.join(output, 'restrictions.png')})
  await button('插入赛季禁限', panel).click()
  const saved = await blocks()
  assert.equal(saved[2].type, 'seasonRestrictions')
  assert.deepEqual(saved[2].cardRestrictions, [{cardId, maxCopies: 2, excludedMasterIds: [exception]}, {cardId, maxCopies: 1, masterId: master}])
  assert.doesNotMatch(JSON.stringify(saved), /private-/)
  await checkFit('.editor-canvas')
  await page.locator('[data-block-id="tail"]').click()
  await page.keyboard.type('!')
  const edited = await blocks()
  assert.deepEqual(edited.slice(1, 3), saved.slice(1, 3))
  assert.equal(edited[3].text.length, 5)
  await page.evaluate(() => window.fixture.reopen())
  await page.locator('.season-placeholder').first().waitFor()
  assert.deepEqual(await blocks(), edited)
  await button('预览文章').click()
  await page.locator('.editor-preview .article-season-summary').nth(1).waitFor()
  assert.equal(data.reads, 2)
  for (const width of [320,390,844,1440]) {
    await page.setViewportSize({width, height: width === 844 ? 390 : 844})
    const preview = page.locator('.editor-preview .article-season-summary').nth(1)
    await checkFit('.editor-preview .restriction-group')
    const card = preview.locator('.restriction-group > .rules-card')
    await card.scrollIntoViewIfNeeded()
    if (width <= 390) {
      const positions = await card.evaluate(el => {
        const first = el.firstElementChild.getBoundingClientRect()
        return [first.right, el.querySelector('b').getBoundingClientRect().left]
      })
      assert.ok(positions[0] < positions[1], 'compact header should place the card name next to its art')
    }
    if (width === 320 || width === 1440) await preview.screenshot({path:path.join(output,'preview-' + width + '.png')})
  }
  await page.setViewportSize({width:375,height:740})
  assert.equal(data.reads, 2)
  await button('返回编辑').click()
  data.passed.push('mobile restrictions, filtering, text editing, model reopen and read-only preview')
  catalog.next = season('春季修订', 'S2', 4)
  await button('更新赛季禁限').click()
  await next.waitFor()
  assert.match(await next.innerText(), /春季修订 · S2 · r4/)
  assert.deepEqual(await blocks(), edited)
  catalog.next.revision = 5
  await button('刷新赛季').click()
  await panel.getByText(/春季修订 · S2 · r5/).waitFor()
  assert.deepEqual(await blocks(), edited)
  await button('更新赛季禁限', panel).click()
  const updated = await blocks()
  assert.equal(updated[2].id, edited[2].id)
  assert.equal(updated[2].revision, 5)
  assert.deepEqual(updated[1], edited[1])
  await button('删除赛季天灾').click()
  assert.deepEqual(await blocks(), updated.filter(block => block.type !== 'seasonDisasters'))
  await button(/撤销/).click()
  assert.deepEqual(await blocks(), updated)
  data.passed.push('explicit refresh and update, stable id, no cross-update, delete and undo')
  catalog.next = undefined
  await button('更新赛季天灾').click()
  await next.waitFor()
  assert.ok(await next.isDisabled())
  assert.ok(await button('更新赛季天灾', panel).isDisabled())
  await button(/当前赛季/, panel).click()
  await button('更新赛季天灾', panel).click()
  assert.equal((await blocks())[1].sourceSlot, 'current')
  unavailable = true
  await button('＋ 赛季天灾').click()
  await panel.getByRole('alert').waitFor()
  unavailable = false
  await button('刷新赛季').click()
  await next.waitFor()
  await page.evaluate(() => window.fixture.revoke())
  await panel.waitFor({state: 'hidden'})
  const reads = data.reads
  await page.locator('.season-placeholder').first().click()
  assert.equal(await button('＋ 赛季天灾').count(), 0)
  assert.equal(await button('更新赛季天灾').count(), 0)
  await button('预览文章').click()
  await page.locator('.article-season-summary').nth(1).waitFor()
  assert.equal(data.reads, reads)
  data.passed.push('missing draft, current season, retry and revoked access')
  assert.deepEqual(data.errors, [])
  assert.deepEqual(data.blocked, [])
  data.ok = true
} finally {
  if (!data.ok && page) await page.screenshot({path: path.join(output, 'failure.png')}).catch(() => {})
  await context?.close()
  await server?.close()
  fs.writeFileSync(path.join(output, 'result.json'), JSON.stringify(data, null, 2))
  console.log(data)
}
