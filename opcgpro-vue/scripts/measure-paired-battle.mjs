import assert from 'node:assert/strict'
import { writeFileSync } from 'node:fs'
import { measureBattleFrames } from './measure-battle-frames.mjs'
import { execFileSync } from 'node:child_process'
import { createRequire } from 'node:module'
import path from 'node:path'
import { createInterface } from 'node:readline'
import { createServer } from 'vite'

// Only run through the paired test host. Instrument the real modules in the
// loopback dev server. No observers, tokens or tracking fields in deployed JS.
const root = path.resolve(import.meta.dirname, '..')
const cacheDir = process.env.L12_VITE_CACHE_DIR
const profile = process.env.L12_BROWSER_PROFILE
assert.ok(cacheDir && profile && process.env.TEMP && process.env.L12_PAIRED_OUT)
execFileSync(process.env.L12_PWSH || 'pwsh.exe', ['-NoProfile', '-Command',
  '. $env:L12_STORAGE_GUARD; @($env:L12_VITE_CACHE_DIR,$env:L12_BROWSER_PROFILE,$env:TEMP,$env:L12_PAIRED_OUT) | ForEach-Object { Assert-L12GeneratedPath -Path $_ -Purpose "Paired battle QA" }'],
{ env: { ...process.env, L12_STORAGE_GUARD: path.resolve(root, '../ops/windows/L12GeneratedStorage.ps1') } })
const input = createInterface({ input: process.stdin })
const lines = input[Symbol.asyncIterator]()
const read = async () => (await lines.next()).value
const { endpoint, tokens } = JSON.parse(await read())
assert.match(endpoint, /^ws:\/\/127\.0\.0\.1:\d+\/ws$/)
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const entry = `import { createApp, h, shallowRef } from 'vue'
import '/src/style.css'
import '/src/l12/motion.css'
import '/src/l12/site/uiSystem.css'
import * as net from '/src/l12/net'
import { deploymentStorageKey } from '/src/l12/deploymentBase'
import { probeBusy } from '/src/l12/perf/clientPerf'
import Board from '/src/l12/game/GameBoard.vue'
const state = net.l12State
const liveApp = createApp({ render: () => state.game ? h(Board, { game: state.game }) : null })
liveApp.mount('#app')
window.logVisits = 0
window.replayLab = () => {
  const snapshot = JSON.parse(JSON.stringify(state.game))
  const model = shallowRef()
  let busy = false
  liveApp.unmount()
  const lab = createApp({ render: () => model.value ? h(Board, {
    game: model.value, key: model.value.matchId, readOnly: true, replayPlaybackSpeed: 2,
    onReplayPresentationChange: value => { busy = value },
  }) : null })
  lab.mount('#app')
  return { show: game => { model.value = game }, snapshot, busy: () => busy, dispose: () => lab.unmount() }
}
const now = () => performance.timeOrigin + performance.now()
let trace
window.pair = {
  net,
  async open({ endpoint, token }) {
    localStorage.setItem(deploymentStorageKey('l12-auth-token'), token)
    state.endpoint = endpoint
    await net.connect()
  },
  idle: () => state.status === 'online' && !state.spectating && !state.pendingAction && probeBusy() === false,
  arm(actor) {
    if (!this.idle() || document.hidden) throw Error('Board unavailable')
    const { matchId, revision } = state.game
    const t = trace = { actor, revision }
    const fail = () => { t.failed = true }
    document.addEventListener('visibilitychange', fail, { once: true })
    t.cleanup = () => document.removeEventListener('visibilitychange', fail)
    if (actor) window.addEventListener('click', e => {
      if (!e.isTrusted) return fail()
      // A busy renderer may dispatch this trusted click well after it was queued.
      // Keep the original clock for all end-to-end stamps.
      t.click = performance.timeOrigin + e.timeStamp
      t.captured = now()
    }, { once: true, capture: true })
    window.sent = () => { if (actor && t.click && !t.sent) t.sent = now(); else fail() }
    window.ack = result => { if (actor && result === 'accepted' && t.sent) t.ack = now(); else fail() }
    window.published = (game, received) => {
      if (game.matchId !== matchId || game.revision !== revision + 1 || t.received) return fail()
      t.received = performance.timeOrigin + received
      t.published = now()
      const tick = () => {
        if (trace !== t || t.failed) return
        if (document.hidden || state.status !== 'online' || state.spectating ||
            state.game?.matchId !== matchId || state.game.revision !== revision + 1) return fail()
        t.paint ??= now()
        if (!this.idle() || (actor && !t.ack)) return requestAnimationFrame(tick)
        t.free = now()
      }
      requestAnimationFrame(tick)
    }
  },
  done: () => trace.failed || !!trace.free,
  finish() {
    trace.cleanup()
    window.sent = window.ack = window.published = undefined
    return trace
  }
}
`
function inject(code, marker, replacement) {
  assert.equal(code.split(marker).length, 2, 'Timing boundary changed')
  return code.replace(marker, replacement)
}
const server = await createServer({ root, configLoader: 'runner', cacheDir, logLevel: 'error',
  server: { host: '127.0.0.1', port: 0, hmr: false }, plugins: [{
    name: 'paired-battle-timing', enforce: 'pre',
    resolveId(id) { if (id === '/__pair.js') return id },
    load(id) { if (id === '/__pair.js') return entry },
    transform(code, id) {
      if (id.endsWith('/src/l12/perf/clientPerf.ts')) return code + '\nexport const probeBusy = () => boardBusy?.()'
      if (id.endsWith('/src/l12/game/logViewModel.ts'))
        return inject(code, 'pendingCombatId?: string): LogRow[] {', 'pendingCombatId?: string): LogRow[] { window.logVisits++;')
      if (!id.endsWith('/src/l12/net.ts')) return
      code = inject(code, 'l12State.socket.send(JSON.stringify(payload))', 'if (payload?.type === "gameAction") window.sent?.(); l12State.socket.send(JSON.stringify(payload))')
      code = inject(code, 'notePendingLockEnd(result, received)', 'window.ack?.(result); notePendingLockEnd(result, received)')
      return inject(code, 'l12State.game = incoming', 'l12State.game = incoming; window.published?.(incoming, perfStartedAt)')
    },
    configureServer(v) {
      v.middlewares.use((req, res, next) => {
        if (req.url !== '/__pair') return next()
        res.setHeader('Content-Type','text/html; charset=utf-8')
        res.end('<div id="app"></div><script type="module" src="/__pair.js"></script>')
      })
    },
  }] })
let context
try {
  await server.listen()
  context = await chromium.launchPersistentContext(profile, { channel: 'msedge', headless: true,
    args: ['--disable-background-networking', '--disable-background-timer-throttling',
      '--disable-renderer-backgrounding', '--disable-backgrounding-occluded-windows'] })
  const base = 'http://127.0.0.1:' + server.httpServer.address().port
  const errors = []
  const pages = await Promise.all(tokens.map(async token => {
    const seat = await context.browser().newContext({ viewport: { width: 1680, height: 1050 } })
    await seat.route('**/*', r => r.request().url().startsWith(base + '/') ? r.continue() : r.abort())
    const page = await seat.newPage()
    page.on('pageerror', error => { errors.push(error.name) })
    page.setDefaultTimeout(15000)
    await page.goto(base + '/__pair')
    await page.waitForFunction(() => !!window.pair)
    await page.evaluate(args => window.pair.open(args), { endpoint, token })
    return page
  }))
  const both = fn => Promise.all(pages.map(fn))
  await pages[0].evaluate(() => window.pair.net.createRoom({ disasterMode: 'none' }))
  await pages[0].waitForFunction(() => window.pair.net.l12State.room?.roomCode)
  const room = await pages[0].evaluate(() => window.pair.net.l12State.room.roomCode)
  await pages[1].evaluate(code => window.pair.net.joinRoom(code), room)
  await both(p => p.waitForFunction(() => window.pair.net.l12State.room?.players?.length === 2))
  await both(p => p.evaluate(() => window.pair.net.setReady(true)))
  const first = await Promise.any(pages.map(async page => {
    const button = page.getByRole('button', { name: '选择先攻', exact: true })
    await button.waitFor({ state: 'visible' })
    return button
  }))
  await first.click()
  for (const actor of [0, 1]) {
    const button = pages[actor].locator('[data-tutorial-action="keep-all-mulligan"]:visible')
    await button.click({ trial: true })
    await both(p => p.waitForFunction(() => window.pair.idle()))
    await both((p, i) => p.evaluate(active => window.pair.arm(active), i === actor))
    console.log('arm')
    assert.equal(await read(), 'ready')
    await button.click()
    await both(p => p.waitForFunction(() => window.pair.done()))
    const traces = await both(p => p.evaluate(() => window.pair.finish()))
    const own = traces[actor], peer = traces[1 - actor]
    assert.equal(own.revision, peer.revision)
    assert.ok(own.click && own.captured >= own.click && own.sent >= own.captured)
    assert.ok(own.ack >= own.received && own.free >= own.ack)
    for (const t of traces) {
      assert.ok(!t.failed && t.received >= own.click && t.published >= t.received && t.paint >= t.published && t.free >= t.paint)
    }
    const ms = stamp => Math.round((stamp - own.click) * 100) / 100
    console.log('sample ' + JSON.stringify({
      clickToCapture: ms(own.captured), captureToSend: Math.round((own.sent - own.captured) * 100) / 100,
      send: ms(own.sent), actorRx: ms(own.received),
      actorPublish: ms(own.published), ack: ms(own.ack), actorFrame: ms(own.paint), actorFree: ms(own.free),
      peerRx: ms(peer.received), peerPublish: ms(peer.published), peerFrame: ms(peer.paint), peerFree: ms(peer.free),
      bothFree: ms(Math.max(own.free, peer.free)) }))
    assert.equal(await read(), 'recorded')
  }
  if (process.env.L12_PAIRED_SCENARIOS === '1') {
    const frames = await measureBattleFrames(pages[0])
    assert.deepEqual(errors, [])
    writeFileSync(path.join(process.env.L12_PAIRED_OUT, 'battle-frames.json'), JSON.stringify(frames), { flag: 'wx' })
  }
  assert.deepEqual(errors, [])
} finally {
  input.close()
  await context?.close()
  await server.close()
}
