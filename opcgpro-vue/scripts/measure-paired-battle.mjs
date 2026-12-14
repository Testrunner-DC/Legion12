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
    const t = trace = { actor, revision, earlierAudioInit: window.pairedAudioInit ?? 0 }
    const audioStarts = window.pairedAudioStarts = []
    // Only keep numeric intervals inside this test. Do not collect URLs,
    // attribution, content, user identifiers or raw input.
    const tasks = []
    const frames = []
    const frameSupport = actor && PerformanceObserver.supportedEntryTypes.includes('long-animation-frame')
    const collectFrames = entries => {
      for (const entry of entries) {
        const end = entry.startTime + entry.duration
        if (entry.styleAndLayoutStart > 0) frames.push(['layout', entry.styleAndLayoutStart, end])
        for (const item of entry.scripts ?? []) frames.push(['script', item.startTime, item.startTime + item.duration])
      }
    }
    const frameObserver = frameSupport ? new PerformanceObserver(list => collectFrames(list.getEntries())) : null
    frameObserver?.observe({ type: 'long-animation-frame' })
    const supported = actor && PerformanceObserver.supportedEntryTypes.includes('longtask')
    const record = entries => {
      for (const entry of entries) {
        const start = performance.timeOrigin + entry.startTime
        tasks.push([start, start + entry.duration])
      }
    }
    const observer = supported ? new PerformanceObserver(list => record(list.getEntries())) : null
    observer?.observe({ type: 'longtask' })
    const fail = () => { t.failed = true }
    document.addEventListener('visibilitychange', fail, { once: true })
    t.cleanup = () => {
      document.removeEventListener('visibilitychange', fail)
      t.audioInit = audioStarts.reduce((sum, [a, b]) => sum + b - a, 0)
      t.audioOverlap = audioStarts.reduce((sum, [a, b]) =>
        sum + Math.max(0, Math.min(t.captured, b) - Math.max(t.click, a)), 0)
      if (frameObserver) {
        collectFrames(frameObserver.takeRecords())
        frameObserver.disconnect()
        const from = t.click - performance.timeOrigin, to = t.captured - performance.timeOrigin
        const sum = type => frames.reduce((total, [key, start, end]) =>
          total + (key === type ? Math.max(0, Math.min(end, to) - Math.max(start, from)) : 0), 0)
        t.inputScript = sum('script')
        t.inputLayout = sum('layout')
      }
      if (!observer) return
      record(observer.takeRecords())
      observer.disconnect()
      const overlap = (from, to) => tasks.reduce((sum, [start, end]) =>
        sum + Math.max(0, Math.min(to, end) - Math.max(from, start)), 0)
      t.longTaskInput = overlap(t.click, t.captured)
      t.longTaskHandler = overlap(t.captured, t.sent)
      t.longTaskAfter = overlap(t.sent, t.free)
    }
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
    trace.audioRunning = Number(window.pairedAudioContext?.state === 'running')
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
// Optional CPU samples only on this synthetic loopback page. Discard the
// raw trace, script URLs, arguments and sources. Retain local module/line
// counts and generic runtime buckets only for the pre-dispatch interval.
async function startInputSampling(page, base) {
  if (process.env.L12_PAIRED_INPUT_SAMPLES !== '1') return
  assert.equal(new URL(page.url()).origin, base)
  const session = await page.context().newCDPSession(page)
  await session.send('Performance.enable')
  await session.send('Profiler.enable')
  const origin = await page.evaluate(() => performance.timeOrigin)
  const navigation = (await session.send('Performance.getMetrics')).metrics.find(x => x.name === 'NavigationStart')
  assert.ok(navigation?.value)
  await session.send('Profiler.start')
  return async (trace, actor) => {
    const { profile } = await session.send('Profiler.stop')
    await session.detach()
    const parent = new Map(), labels = new Map()
    for (const node of profile.nodes) {
      for (const child of node.children ?? []) parent.set(child, node.id)
      const { url, lineNumber, functionName } = node.callFrame
      const local = url.startsWith(base + '/') ? new URL(url).pathname : ''
      const pathLabel = local.match(/^\/(?:src\/l12|node_modules|@fs)\/.*\/([a-zA-Z0-9_.-]+)$/)?.[1]
      const known = ['(idle)', '(program)', '(garbage collector)'].includes(functionName)
      labels.set(node.id, pathLabel ? pathLabel + ':' + (lineNumber + 1) : known ? functionName : 'other')
    }
    const start = (trace.click - origin) * 1000 + navigation.value * 1e6
    const end = start + (trace.captured - trace.click) * 1000
    const counts = new Map()
    let at = profile.startTime
    for (const [i, id] of profile.samples.entries()) {
      at += profile.timeDeltas[i]
      if (at < start || at > end) continue
      const stack = []
      for (let key = id; key != null && stack.length < 6; key = parent.get(key)) {
        const label = labels.get(key)
        if (label && label !== 'other' && label !== stack.at(-1)) stack.push(label)
      }
      const key = stack.join(' <- ') || 'other'
      counts.set(key, (counts.get(key) ?? 0) + 1)
    }
    const samples = [...counts.entries()].sort((a,b) => b[1] - a[1]).slice(0, 12)
    writeFileSync(path.join(process.env.L12_PAIRED_OUT, 'input-' + actor + '.json'),
      JSON.stringify({ delay: trace.captured - trace.click, samples }))
  }
}

const server = await createServer({ root, configLoader: 'runner', cacheDir, logLevel: 'error',
  server: { host: '127.0.0.1', port: 0, hmr: false }, plugins: [{
    name: 'paired-battle-timing', enforce: 'pre',
    resolveId(id) { if (id === '/__pair.js') return id },
    load(id) { if (id === '/__pair.js') return entry },
    transform(code, id) {
      if (id.endsWith('/src/l12/perf/clientPerf.ts')) return code + '\nexport const probeBusy = () => boardBusy?.()'
      if (id.endsWith('/src/l12/game/useL12ActionAudio.ts'))
        return inject(code, 'context = new Constructor()', 'const start = performance.timeOrigin + performance.now(); context = new Constructor(); window.pairedAudioContext = context; window.pairedAudioInit = performance.timeOrigin + performance.now() - start; window.pairedAudioStarts?.push([start, performance.timeOrigin + performance.now()])')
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
    const stopSampling = await startInputSampling(pages[actor], base)
    await both((p, i) => p.evaluate(active => window.pair.arm(active), i === actor))
    console.log('arm')
    assert.equal(await read(), 'ready')
    await button.click()
    await both(p => p.waitForFunction(() => window.pair.done()))
    // Allow timing entries to be delivered after both free stamps are sealed.
    const traces = await both(p => p.evaluate(() =>
      new Promise(resolve => requestAnimationFrame(() => resolve(window.pair.finish())))))
    const own = traces[actor], peer = traces[1 - actor]
    await stopSampling?.(own, actor)
    assert.equal(own.revision, peer.revision)
    assert.ok(own.click && own.captured >= own.click && own.sent >= own.captured)
    assert.ok(own.ack >= own.received && own.free >= own.ack)
    for (const t of traces) {
      assert.ok(!t.failed && t.received >= own.click && t.published >= t.received && t.paint >= t.published && t.free >= t.paint)
    }
    const ms = stamp => Math.round((stamp - own.click) * 100) / 100
    console.log('sample ' + JSON.stringify({
      longTaskSupported: Number(own.longTaskInput !== undefined),
      longFrameSupported: Number(own.inputScript !== undefined),
      earlierAudioInit: own.earlierAudioInit, audioRunning: own.audioRunning,
      audioInit: own.audioInit, audioOverlap: own.audioOverlap,
      inputScript: own.inputScript ?? 0, inputLayoutAndPaint: own.inputLayout ?? 0,
      inputBlocked: own.longTaskInput ?? 0, handlerBlocked: own.longTaskHandler ?? 0,
      afterSendBlocked: own.longTaskAfter ?? 0,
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
