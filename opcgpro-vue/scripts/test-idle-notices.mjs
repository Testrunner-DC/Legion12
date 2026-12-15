import assert from 'node:assert/strict'
import path from 'node:path'
import { chromium } from 'playwright'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const cache = process.env.L12_VITE_CACHE_DIR
assert(cache && path.isAbsolute(cache), 'Set the checked Vite cache root before this browser test')
const entry = `
import { createApp, h, nextTick } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { platformState, authState, alternateArtApi, seasonSummaryApi, telemetryApi } from '/src/l12/platform.ts'
import { l12State } from '/src/l12/net.ts'
import SiteShell from '/src/l12/site/SiteShell.vue'

const router = createRouter({
  history: createMemoryHistory(),
  routes: ['/game', '/me'].map(path => ({ path, component: { render: () => null } })),
})
await router.push('/game')
await router.isReady()
const tasks = new Map()
let serial = 0
const calls = { art: 0, summary: 0, confirmed: 0 }
const limits = []
window.requestIdleCallback = (run, options) => {
  limits.push(options.timeout)
  tasks.set(++serial, run)
  return serial
}
window.cancelIdleCallback = id => tasks.delete(id)
let hidden = false
Object.defineProperty(document, 'hidden', { get: () => hidden })
function login(id) {
  platformState.account = { id, username: id, role: 'player', createdAt: '2026-10-01T00:00:00Z' }
  platformState.token = 'synthetic-' + id
}
login('first')
authState.initialized = authState.verified = true
telemetryApi.pageView = async () => {}
let release
alternateArtApi.notifications = async () => {
  calls.art++
  const id = platformState.account.id
  if (id === 'first') await new Promise(resolve => { release = resolve })
  return [{ id, displayName: id, builtIn: true, baseCardId: 'M1', artCode: 'X', reason: '' }]
}
alternateArtApi.acknowledgeNotification = async () => { calls.confirmed++ }
seasonSummaryApi.notifications = async () => {
  calls.summary++
  if (platformState.account.id === 'first') return []
  return [{id: 's', seasonName: '合成赛季', rankLabel: '初阶', faction: '秩序', placed: false,
    sevenValue: 1, wins: 1, losses: 1, winRate: 50, titles: [], masterTitles: []}]
}
const app = createApp({ render: () => h(SiteShell) }).use(router)
app.mount('#app')
window.fixture = {
  calls, limits, login, nextTick,
  busy(value) { l12State.pendingAction = value },
  unmount() { app.unmount() },
  hide(value) { hidden = value; document.dispatchEvent(new Event('visibilitychange')) },
  release() { release() },
  route: path => router.push(path),
  invalidate() {
    for (let i = 0; i < 50; i++) {
      window.dispatchEvent(new Event('l12-resource-alternateArtNotifications'))
      window.dispatchEvent(new Event('l12-resource-seasonSummaryNotifications'))
    }
  },
  size: () => tasks.size,
  async flush() {
    for (const [id, run] of [...tasks]) if (tasks.delete(id)) run()
    await nextTick()
    await nextTick()
  },
}
`

const server = await createServer({
  root, configLoader: 'runner', cacheDir: cache, logLevel: 'error',
  server: { host: '127.0.0.1', port: 0 },
  plugins: [{
    name: 'idle-notice-fixture',
    resolveId(id) { if (id === '/idle-notices.js') return id },
    load(id) { if (id === '/idle-notices.js') return entry },
    configureServer(vite) {
      vite.middlewares.use('/idle-test', (_, res) => {
        res.setHeader('Content-Type', 'text/html')
        res.end('<div id="app"></div><script type="module" src="/idle-notices.js"></script>')
      })
    },
  }],
})
let browser
try {
  await server.listen()
  const origin = 'http://127.0.0.1:' + server.httpServer.address().port
  browser = await chromium.launch({ headless: true })
  const page = await browser.newPage()
  const errors = []
  page.on('pageerror', e => errors.push(e.message))
  await page.route('**/*', r => r.request().url().startsWith(origin + '/') ? r.continue() : r.abort())
  await page.goto(origin + '/idle-test')
  await page.waitForFunction(() => window.fixture, null, { timeout: 10000 })
  const state = () => page.evaluate(() => ({
    ...window.fixture.calls, queued: window.fixture.size(),
    artText: document.querySelector('.alternate-art-reward')?.textContent || '',
    summaryVisible: !!document.querySelector('.season-summary-mask'),
  }))
  await page.evaluate(async () => {
    const f = window.fixture
    f.invalidate()
    await f.flush()
    f.hide(true)
    await f.route('/me')
    await f.flush()
  })
  assert.deepEqual(await state(), { art: 0, summary: 0, confirmed: 0, queued: 0, artText: '', summaryVisible: false })
  await page.evaluate(async () => {
    const f = window.fixture
    f.hide(false)
    f.invalidate()
    await f.flush()
  })
  assert.equal((await state()).art, 1)
  assert.equal((await state()).summary, 1)
  await page.evaluate(async () => {
    const f = window.fixture
    f.busy(true)
    await f.nextTick()
    f.login('second')
    f.release()
    await f.flush()
  })
  assert.equal((await state()).artText, '')
  assert.equal((await state()).art, 1)
  await page.evaluate(async () => {
    const f = window.fixture
    f.busy(false)
    await f.nextTick()
    await f.flush()
    await f.route('/game')
    await f.flush()
  })
  assert.equal((await state()).artText, '')
  assert.equal((await state()).summaryVisible, false)
  await page.evaluate(async () => {
    const f = window.fixture
    await f.route('/me')
    await f.flush()
  })
  assert.match((await state()).artText, /second/)
  assert.doesNotMatch((await state()).artText, /first/)
  assert.equal((await state()).summaryVisible, false)
  await page.locator('.alternate-art-confirm').click({ timeout: 4000 })
  assert.equal((await state()).confirmed, 1)
  await page.waitForFunction(() => window.fixture.size() > 0, null, { timeout: 4000 })
  await page.evaluate(() => window.fixture.flush())
  assert.equal((await state()).summaryVisible, true)
  assert.ok(await page.evaluate(() => window.fixture.limits.every(ms => ms > 0 && ms <= 30000)))
  await page.evaluate(() => { window.fixture.invalidate(); window.fixture.unmount() })
  assert.equal((await state()).queued, 0)
  assert.deepEqual(errors, [])
  console.log('Idle notices passed: game, hidden, burst, account switch, pending action, late response, acknowledgement, cleanup')
} finally {
  await browser?.close()
  await server.close()
}
