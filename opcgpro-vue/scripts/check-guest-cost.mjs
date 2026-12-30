import assert from 'node:assert/strict'
import { readFileSync, existsSync } from 'node:fs'
import { createRequire } from 'node:module'
import { gzipSync } from 'node:zlib'
import { fileURLToPath } from 'node:url'
import { resolve, sep } from 'node:path'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const root = fileURLToPath(new URL('../dist', import.meta.url))
const origin = 'https://guest.invalid'
const costs = {
  '/': ['.official-home', 170000, 65000, 2],
  '/battle': ['.profile-page[data-guest="true"] input[type="password"]', 190000, 75000, 1],
  '/cards': ['.card-archive', 215000, 65000, 7],
  '/decks': ['.deck-page', 260000, 80000, 9],
}
// Compare against the same build and route so shared code is charged once.
// Split language bundles may shrink this delta without changing the test.
const maxTranslationBytes = 450000
const defaultJs = new Map()
const mock = {
  '/api/operations/effective-policy': {version:1,season:{},cardRestrictions:[],disasterCardIds:[]},
  '/api/alternate-arts': [],
  '/api/gallery/presentation': {regularCards:[],filters:[]},
  '/card-assets/card-assets.manifest.json': {schemaVersion:3,catalogVersion:'fixture',assets:{}},
  '/api/site/home-summary': { composition:'{}', legal:'{}', news:[], products:[], videos:[], media:[] },
  '/api/site/categories': [], '/api/articles/summaries': [],
}
const browser = await chromium.launch({ channel:'msedge', headless:true })
try {
  for (const language of ['zh', 'en', 'ja']) for (const [route, [selector, maxJs, maxCss, maxData]] of Object.entries(costs)) {
    const page = await browser.newPage({ serviceWorkers:'block' })
    if (language !== 'zh') {
      await page.addInitScript(value => localStorage.setItem('l12-language-v1', value), language)
    }
    const seen = new Set(), data = [], failures = []
    let js = 0, css = 0
    page.on('pageerror', err => failures.push(err.message))
    await page.routeWebSocket('**/*', socket => { failures.push('unexpected anonymous socket'); socket.close() })
    await page.route('**/*', async r => {
      const req = r.request(), url = new URL(req.url()), path = url.pathname
      if (url.origin !== origin) return r.abort()
      if (req.method()==='POST' && path==='/api/telemetry/page-view') {
        data.push(path)
        return r.fulfill({status:204})
      }
      if (req.method() !== 'GET') { failures.push(req.method()+' '+path); return r.abort() }
      if (path.startsWith('/api/') || path.endsWith('.json')) data.push(path)
      if (path==='/api/deck-library/summaries') return r.fulfill({json:{
        items:[], total:0, page:1, pageSize:Number(url.searchParams.get('pageSize') || 30),
        generation:'fixture',catalogVersion:'fixture',policyVersion:1,
        sourceAvailability:{public:'available',official:'available'},
        facets:{sources:[],masters:[],factions:[],environments:[],cards:[],legal:0,illegal:0},
      }})
      if (Object.hasOwn(mock,path)) return r.fulfill({json:mock[path]})
      if (path.startsWith('/api/')) { failures.push('unhandled '+path); return r.fulfill({status:404,json:{}}) }
      const file = resolve(root, req.isNavigationRequest() ? 'index.html' : '.'+decodeURIComponent(path))
      if (!file.startsWith(root+sep) || !existsSync(file)) {
        if (['script','stylesheet'].includes(req.resourceType())) failures.push(path)
        return r.abort()
      }
      if (/\.(?:css|js)$/.test(path) && !seen.has(url.href)) {
        seen.add(url.href)
        const bytes = gzipSync(readFileSync(file)).length
        if (path.endsWith('.css')) css += bytes
        else js += bytes
        if (/\/(GameBoard|GamePage)-/.test(path)) failures.push('battle loaded '+path)
      }
      return r.fulfill({path:file})
    })
    await page.goto(origin+route, {waitUntil:'domcontentloaded'})
    try { await page.locator(selector).first().waitFor({state:'visible',timeout:8000}) }
    catch (error) {
      console.log(JSON.stringify({route, data, failures, loaded: [...seen], page: (await page.locator('body').innerText()).slice(0,180)}))
      throw error
    }
    if (route==='/battle') assert.equal(new URL(page.url()).searchParams.get('redirect'),route)
    await page.waitForLoadState('networkidle',{timeout:10000})
    assert.equal(await page.evaluate(() => document.documentElement.lang), language === 'zh' ? 'zh-CN' : language)
    if (language === 'zh') defaultJs.set(route, js)
    const extraJs = js - defaultJs.get(route)
    console.log(JSON.stringify({language,route,js,extraJs,css,data,failures}))
    assert.deepEqual(failures,[])
    if (route==='/decks') assert.equal(data.filter(p=>p==='/api/operations/effective-policy').length,1)
    assert(js>0 && css>0)
    if (!process.argv.includes('--report')) {
      assert(defaultJs.get(route)<=maxJs && extraJs<=maxTranslationBytes && css<=maxCss && data.length<=maxData,
        'Guest route exceeded budget: '+language+' '+route)
    }
    await page.close()
  }
} finally { await browser.close() }
