import assert from 'node:assert/strict'
import { startPairedTiming } from '../../scripts/paired-battle/paired-timing.mjs'
import { frameGates } from '../../scripts/paired-battle/paired-recovery.mjs'
import { observeRecoveryGates, recoveryBreakdown } from './measure-recovery-gates.mjs'
import { readFileSync, realpathSync, writeFileSync } from 'node:fs'
import { measurePublicReveal, observePublicReveal } from './measure-public-reveal.mjs'
import { measureBattleFrames } from './measure-battle-frames.mjs'
import { execFileSync } from 'node:child_process'
import { createRequire } from 'node:module'
import path from 'node:path'
import { createInterface } from 'node:readline'
import { createServer } from 'vite'

// Only run through the paired test host. Instrument the real modules in the
// loopback dev server. No observers, tokens or tracking fields in deployed JS.
const measureThreads = process.env.L12_PAIRED_THREAD_TIMING === '1'
const measurePlay = process.env.L12_PAIRED_PLAY === '1'
const measureGates = process.env.L12_PAIRED_RECOVERY_GATES === '1'
const motion = process.env.L12_PAIRED_MOTION ?? 'standard'
const motionIndex = ['standard', 'fast', 'off'].indexOf(motion)
assert.ok(motionIndex >= 0)
const frameMode = process.env.L12_PAIRED_FRAME_MODE ?? 'replay'
assert.ok(['live', 'replay'].includes(frameMode))
const cpuRate = Number(process.env.L12_PAIRED_CPU ?? 1)
assert.ok(cpuRate === 1 || cpuRate === 4)
const root = path.resolve(import.meta.dirname, '..')
// Optional local published art, without exposing arbitrary files from the
// checkout. Only the catalog and its listed WebP variants are routable.
const artRoot = process.env.L12_PAIRED_ART_ROOT && realpathSync(process.env.L12_PAIRED_ART_ROOT)
const artFiles = new Set()
if (artRoot) {
  const manifest = 'card-assets.manifest.json'
  artFiles.add(manifest)
  const catalog = JSON.parse(readArt(manifest))
  assert.ok(catalog.complete && Object.keys(catalog.cards).length)
  for (const card of Object.values(catalog.cards)) {
    for (const file of Object.values(card.variants)) {
      if (typeof file === 'string' && /^cards\/[a-zA-Z0-9_/-]+\.webp$/.test(file)) artFiles.add(file)
    }
  }
}
function readArt(file) {
  assert.ok(artFiles.has(file))
  const full = realpathSync(path.join(artRoot, file))
  assert.ok(full.startsWith(artRoot + path.sep))
  return readFileSync(full)
}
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
const entry = `import { createApp, h, shallowRef, nextTick } from 'vue'
import '/src/style.css'
import '/src/l12/mobileViewport.css'
import { useLandscapeViewport } from '/src/l12/mobileViewport'
import '/src/l12/motion.css'
import '/src/l12/site/uiSystem.css'
import * as net from '/src/l12/net'
import { audioPreferences, syncAudioStore } from '/src/l12/audioPreferences.ts'
import { deploymentStorageKey } from '/src/l12/deploymentBase'
import { probeBusy } from '/src/l12/perf/clientPerf'
import Board from '/src/l12/game/GameBoard.vue'
const state = net.l12State
// Keep the same viewport controller, surface and teleport host as /game.
// Keep the viewport mounted when switching to the synthetic board.
const viewportApp = createApp({
  setup() {
    useLandscapeViewport(shallowRef(true), shallowRef(true))
    return () => [
      h('div', { class:'l12-landscape-surface', 'data-l12-landscape-canvas':'' }, [
        h('div', { id:'paired-board', class:'game-page', tabindex:-1 }),
      ]),
      h('div', { id:'l12-landscape-teleports' }),
    ]
  },
})
viewportApp.mount('#app')
const liveApp = createApp({ render: () => state.game ? h(Board, { game: state.game }) : null })
liveApp.mount('#paired-board')
window.logVisits = window.logProjectionMs = 0
let liveMounted = true
window.replayLab = (liveTiming = false) => {
  const snapshot = JSON.parse(JSON.stringify(state.game))
  const board = shallowRef()
  const model = shallowRef()
  let busy = false
  if (liveMounted) { liveApp.unmount(); liveMounted = false }
  const lab = createApp({ render: () => model.value ? h(Board, {
    ref: board, game: model.value, key: model.value.matchId,
    readOnly: !liveTiming, replayPlaybackSpeed: liveTiming ? null : 2,
    [liveTiming ? 'onPresentationChange' : 'onReplayPresentationChange']: value => { busy = value },
  }) : null })
  lab.mount('#paired-board')
  return {
    nextTick, snapshot, show: game => { model.value = game },
    boardProps: () => board.value.$props,
    busy: () => busy, dispose: () => lab.unmount(),
  }
}
const now = () => performance.timeOrigin + performance.now()
let trace
window.pair = {
  net,
  setMotion(mode) {
    audioPreferences.animation = mode
    syncAudioStore()
  },
  motion() {
    if (document.documentElement.dataset.l12Animation !== audioPreferences.animation)
      throw Error('Motion setting and document disagree')
    return audioPreferences.animation
  },
  async open({ endpoint, token }) {
    localStorage.setItem(deploymentStorageKey('l12-auth-token'), token)
    state.endpoint = endpoint
    await net.connect()
  },
  idle: () => state.status === 'online' && !state.spectating && !state.pendingAction && probeBusy() === false,
  arm({ actor, play, decision }) {
    if (!this.idle() || document.hidden) throw Error('Board unavailable')
    const { matchId, revision } = state.game
    const t = trace = { actor, revision, earlierAudioInit: window.pairedAudioInit ?? 0 }
    if (decision && (actor ? !this.decline() : !state.game.waitingPrompt))
      throw Error('The optional entry decision changed before the reply')
    const expected = decision ? 'resolvePrompt' : play ? 'playCard' : 'mulligan'
    if (${measureThreads}) {
      const prefix = actor ? 'l12-pair-actor-' : 'l12-pair-peer-'
      window.pairedMark = key => performance.mark(prefix + key)
      t.reveals = []
      t.revealOrigin = performance.timeOrigin
      window.revealMark = (phase, budget) => t.reveals.push({ phase, budget, at: performance.now() })
    }
    window.pairedScene = undefined
    window.pairedHandReads = 0
    window.pairedSourceArt = false
    window.pairedArt = 0
    window.pairedStages = {}
    if (${measureGates}) {
      t.gates = window.pairedGates = []
      t.frames = []
    }
    window.pairedEntryDuration = window.pairedFacts = window.pairedPlain = 0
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
      t.longTaskAfter = overlap(t.sent, t.stop)
      t.longTaskBeforeFeedback = overlap(t.sent, t.feedbackFrame)
      t.longTaskPublishedBeforeFeedback = overlap(t.published, t.feedbackFrame)
    }
    if (actor) window.addEventListener('click', e => {
      if (!e.isTrusted) return fail()
      // A busy renderer may dispatch this trusted click well after it was queued.
      // Keep the original clock for all end-to-end stamps.
      t.click = performance.timeOrigin + e.timeStamp
      t.captured = now()
      // Callback time is not a paint receipt. Compare native rAF timestamps
      // only within this document, never between the two players' clocks.
      requestAnimationFrame(stamp => {
        t.feedbackFrame = now()
        t.feedbackRaf = stamp
        t.pendingAtFeedback = Number(!!state.pendingAction)
        t.advancedAtFeedback = Number(state.game?.revision === revision + 1)
        t.ackAtFeedback = Number(t.ack != null)
        if (play) t.slotAvailableAtFeedback = Number(!!document.querySelector('.formation-slot.available'))
      })
    }, { once: true, capture: true })
    window.sent = command => {
      if (actor && t.click && !t.sent && command === expected) t.sent = now()
      else fail()
    }
    window.ack = result => { if (actor && result === 'accepted' && t.sent) t.ack = now(); else fail() }
    window.published = (game, received) => {
      if (game.matchId !== matchId || game.revision !== revision + 1 || t.received) return fail()
      t.received = performance.timeOrigin + received
      t.published = now()
      if (${measureThreads}) {
        window.pairedMark('Publish')
        nextTick(() => window.pairedMark('Tick'))
      }
      const tick = stamp => {
        if (trace !== t || t.failed) return
        if (document.hidden || state.status !== 'online' || state.spectating ||
            state.game?.matchId !== matchId || state.game.revision !== revision + 1) return fail()
        if (${measureThreads} && t.paint == null) window.pairedMark('Frame')
        t.paint ??= now()
        t.actorRaf ??= stamp
        t.frames?.push(now())
        if (!this.idle() || (actor && !t.ack)) return requestAnimationFrame(tick)
        // An unblocked presentation alone does not grant permission to play.
        // Observe the actual decision and wait panels before timing a reply.
        if (play && (game.prompts?.length || game.waitingPrompt)) {
          if (game.prompts?.length) {
            const prompt = game.prompts[0]
            const decline = this.decline()
            if (!decline || prompt.playerIndex !== game.you) return requestAnimationFrame(tick)
            t.choice = true
          } else {
            if (!game.waitingPrompt || game.waitingPrompt.playerIndex === game.you
              || !document.querySelector('.passive-wait-panel')?.getClientRects().length)
              return requestAnimationFrame(tick)
            t.waiting = true
          }
        } else if (decision && (game.prompts?.length || game.waitingPrompt)) {
          return fail()
        }
        t.stop = now()
        if (${measureThreads}) window.pairedMark('Free')
      }
      requestAnimationFrame(tick)
    }
  },
  decline() {
    const prompts = state.game?.prompts ?? []
    const p = prompts[0]
    if (prompts.length !== 1 || p?.minChoose !== 1 || p.maxChoose !== 1
      || p.validChoices.length !== 2) return null
    // Only a public two-way optional effect in the isolated fixture. No
    // targets, named hand cards or gameplay decisions are inferred here.
    const pair = [['mode:none', 'mode:use'], ['no', 'yes']].find(ids =>
      ids.every(id => p.validChoices.includes(id)))
    if (!pair) return null
    const button = document.querySelector('button[data-tutorial-choice="' + pair[0] + '"]:enabled')
    if (!button?.getClientRects().length) return null
    const rect = button.getBoundingClientRect()
    return button.contains(document.elementFromPoint(rect.x + rect.width / 2, rect.y + rect.height / 2))
      ? pair[0] : null
  },
  phase: () => ({ captured:!!trace.captured, sent:!!trace.sent, received:!!trace.received,
    ack:!!trace.ack, paint:!!trace.paint, busy:probeBusy(), pending:!!state.pendingAction,
    entry:window.pairedEntryDuration, facts:window.pairedFacts, stages:Object.keys(window.pairedStages),
    prompts:state.game?.prompts?.length ?? 0, waiting:!!state.game?.waitingPrompt,
    decline:!!window.pair.decline(),
    waitingPanel:!!document.querySelector('.waiting-panel')?.getClientRects().length, ...window.pairedScene?.() }),
  done: () => trace.failed || !!trace.stop,
  finish() {
    trace.handReads = window.pairedHandReads
    trace.art = window.pairedArt
    trace.stages = window.pairedStages
    trace.entryDuration = window.pairedEntryDuration
    trace.facts = window.pairedFacts
    trace.plain = window.pairedPlain
    trace.audioRunning = Number(window.pairedAudioContext?.state === 'running')
    trace.cleanup()
    if (${measureThreads}) {
      window.pairedMark = undefined
      window.revealMark = undefined
    }
    window.pairedGates = undefined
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
// counts and generic runtime buckets for input or ordinary entry work.
// Detaching a second debugging session can reset CPU emulation. Reuse
// the throttling session so sampling never changes the next click's rate.
const throttlingSessions = new WeakMap()
async function startInputSampling(page, base) {
  if (process.env.L12_PAIRED_INPUT_SAMPLES !== '1') return
  assert.equal(new URL(page.url()).origin, base)
  const existing = throttlingSessions.get(page)
  const session = existing ?? await page.context().newCDPSession(page)
  await session.send('Performance.enable')
  await session.send('Profiler.enable')
  const origin = await page.evaluate(() => performance.timeOrigin)
  const navigation = (await session.send('Performance.getMetrics')).metrics.find(x => x.name === 'NavigationStart')
  assert.ok(navigation?.value)
  await session.send('Profiler.start')
  return async (trace, actor) => {
    const { profile } = await session.send('Profiler.stop')
    if (!existing) await session.detach()
    else {
      await session.send('Profiler.disable')
      await session.send('Performance.disable')
    }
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
    const from = trace.plain ? trace.published : trace.click
    const until = trace.plain ? trace.stop : trace.captured
    const begin = start + (from - trace.click) * 1000
    const end = start + (until - trace.click) * 1000
    const counts = new Map()
    let at = profile.startTime
    for (const [i, id] of profile.samples.entries()) {
      at += profile.timeDeltas[i]
      if (at < begin || at > end) continue
      const stack = []
      for (let key = id; key != null && stack.length < 6; key = parent.get(key)) {
        const label = labels.get(key)
        if (label && label !== 'other' && label !== stack.at(-1)) stack.push(label)
      }
      const key = stack.join(' <- ') || 'other'
      counts.set(key, (counts.get(key) ?? 0) + 1)
    }
    const samples = [...counts.entries()].sort((a,b) => b[1] - a[1]).slice(0, 12)
    writeFileSync(path.join(process.env.L12_PAIRED_OUT, (trace.plain ? 'entry-' : 'input-') + actor + '.json'),
      JSON.stringify({ delay: until - from, samples }))
  }
}

// Only the loopback QA transform can force the old timer-only scheduler.
const entryTimerOnly = process.env.L12_PAIRED_ENTRY_TIMER_ONLY === '1'
const server = await createServer({ root, configLoader: 'runner', cacheDir, logLevel: 'error',
  server: { host: '127.0.0.1', port: 0, hmr: false }, plugins: [{
    name: 'paired-battle-timing', enforce: 'pre',
    resolveId(id) { if (id === '/__pair.js') return id },
    load(id) { if (id === '/__pair.js') return entry },
    transform(code, id) {
      if (id.endsWith('/src/l12/game/GameBoard.vue')) {
        const observed = measureGates ? observeRecoveryGates(code, inject) : code
        if (measureThreads || process.env.L12_PAIRED_REVEAL === '1') return observePublicReveal(observed, inject)
        if (measureGates) return observed
      }
      if (id.endsWith('/src/l12/perf/clientPerf.ts')) return code + '\nexport const probeBusy = () => boardBusy?.()'
      if (id.endsWith('/src/l12/useFlip.ts')) {
        const read = 'element.getBoundingClientRect()'
        assert.equal(code.split(read).length, 3)
        return code.replaceAll(read, '(window.pairedHandReads++, element.getBoundingClientRect())')
      }
      if (id.endsWith('/src/l12/game/useL12ActionAudio.ts'))
        return inject(code, 'context = new Constructor()', 'const start = performance.timeOrigin + performance.now(); context = new Constructor(); window.pairedAudioContext = context; window.pairedAudioInit = performance.timeOrigin + performance.now() - start; window.pairedAudioStarts?.push([start, performance.timeOrigin + performance.now()])')
      if (id.endsWith('/src/l12/game/presentationSequenceCoordinator.ts')) {
        const marker = 'entryFrame = requestAnimationFrame(() => {'
        const shortcut = "if (typeof queueMicrotask === 'function') queueMicrotask(() => {"
        const scheduled = process.env.L12_PAIRED_ENTRY_FRAME_ONLY === '1'
          ? inject(code, shortcut, 'if (false) queueMicrotask(() => {') : code
        const slots = inject(scheduled, 'active = next', `active = next
          const stageLog = window.pairedStages
          const stageSlot = stageLog && Object.keys(stageLog).filter(k => k.startsWith('GrantSlot')).length
          const slot = stageSlot + 'P' + next.priority
          if (stageLog) stageLog['GrantSlot' + slot] = performance.timeOrigin + performance.now()`)
        const traced = inject(slots, 'releaseVisualOwner(next)', `
          if (stageLog && stageLog === window.pairedStages)
            stageLog['ReleaseSlot' + slot] = performance.timeOrigin + performance.now()
          releaseVisualOwner(next)`)
        return inject(traced, marker, marker + `
          if (window.pairedStages) window.pairedStages.EntryFrame ??= performance.timeOrigin + performance.now()`)
      }
      if (id.endsWith('/src/l12/game/ZoneMovementPresentationLayer.vue')) {
        const original = 'function movementDuration(movement: Movement) {'
        const gate = 'if (transactionBatch) finalizeMovementTransactionBatch'
        // Count the facts independently of which timing branch the UI takes.
        // Test-only boundaries. Record the first visit, including time spent
        // waiting for image preparation and a grant before creating the flight.
        const preference = 'preferEntryFrame: draft.ordinaryPlayStartedAt !== undefined || wakeMixedEntry'
        let timed = inject(code, preference, entryTimerOnly ? 'preferEntryFrame: false' : preference)
        const mark = name => `if (window.pairedStages) window.pairedStages.${name} ??= performance.timeOrigin + performance.now()`
        timed = inject(timed, 'activeGhostAnimation.onfinish = finish', `
          const stages = window.pairedStages
          animation.ready.then(() => {
            if (stages && stages === window.pairedStages && stages.AnimationReady == null) {
              stages.AnimationReady = performance.timeOrigin + performance.now()
              ${measureThreads ? "window.pairedMark?.('AnimationReady')" : ''}
            }
          }, () => {})
          activeGhostAnimation.onfinish = () => { ${mark('NaturalFinish')}; finish() }`)
        const timer = 'setTimeout(finish, duration + replayDuration(80, 20))'
        assert.equal(timed.split(timer).length, 3)
        timed = timed.replaceAll(timer, `setTimeout(() => { ${mark('TimeoutFinish')}; finish() }, duration + replayDuration(80, 20))`)
        for (const [name, marker] of [
          ['Draft', gate], ['Reserved', 'await nextTick()'],
          ['Rendered', 'if (movement?.holderWrapper && movement.visualOwner)'],
          ['Prepared', 'const release = await waitForReservationGrant('],
          ['Granted', 'movement.presentationRelease = release'],
          ['Decoded', 'if (!decoded || !coverDestination())'],
          ['Animate', 'const animationCreatedAt = performance.now()'],
          ['Template', 'activeEventFaceReady.value = true'],
          ['Finish', "dbgStep('FINISH t="],
        ]) {
          timed = inject(timed, marker, `if (window.pairedStages) window.pairedStages.${name} ??= performance.timeOrigin + performance.now()
            ${marker}`)
        }
        const snapshot = 'snapshotDecodedAuthoritativeCardVisual(pixelSource, sourceGhost)'
        timed = inject(timed, snapshot, snapshot + `
          if (draft.legionEntry && window.pairedStages) window.pairedSourceArt = [...pixelSource.querySelectorAll('img')].some(img =>
            img.complete && img.naturalWidth > 0 && (img.currentSrc || img.src).includes('/card-assets/cards/'))`)
        const start = 'const animationCreatedAt = performance.now()'
        timed = inject(timed, start, `if (movement.legionEntry) {
            window.pairedArt = Number((window.pairedSourceArt && !!wrapper.querySelector('canvas[data-l12-pixel-snapshot]')) ||
              [...wrapper.querySelectorAll('img')].some(img =>
              img.complete && img.naturalWidth > 0 && img.src.includes('/card-assets/cards/')))
          }
          ${start}`)
        const marked = inject(timed, gate, `
          if (drafts.some(item => item.draft.legionEntry)) {
            window.pairedScene = () => ({ paused:props.paused, active:!!active.value, queued:queue.length,
              reservations:pendingReservations.size })
            window.pairedFacts = fresh.length
            window.pairedPlain = Number(fresh.length === 1 && fresh[0].type === 'play'
              && fresh[0].playerLogTiming === 'enter' && !fresh[0].effectSceneId
              && drafts.length === 1 && drafts[0].draft.entryTransactionKey != null
              && !drafts[0].draft.covered && !drafts[0].draft.concealed
              && !props.paused && !props.prompts.length && props.ordinaryEntryPlayer === fresh[0].playerIndex)
          }
        ` + gate)
        return inject(marked, original, original + `
          const ms = measuredDuration(movement)
          if (movement.legionEntry) window.pairedEntryDuration = ms
          return ms
        }
        function measuredDuration(movement: Movement) {`)
      }
      if (id.endsWith('/src/l12/game/logViewModel.ts'))
        return inject(inject(code, 'pendingCombatId?: string): LogRow[] {',
          'pendingCombatId?: string): LogRow[] { window.logVisits++; const projectedAt = performance.now();'),
        '  return visibleRows', '  window.logProjectionMs += performance.now() - projectedAt; return visibleRows')
      if (!id.endsWith('/src/l12/net.ts')) return
      code = inject(code, 'l12State.socket.send(JSON.stringify(payload))', 'if (payload?.type === "gameAction") window.sent?.(payload.command.type); l12State.socket.send(JSON.stringify(payload))')
      code = inject(code, 'notePendingLockEnd(result, received)', 'window.ack?.(result); notePendingLockEnd(result, received)')
      return inject(code, 'l12State.game = incoming', 'l12State.game = incoming; window.published?.(incoming, perfStartedAt)')
    },
    configureServer(v) {
      v.middlewares.use((req, res, next) => {
        if (artRoot && req.url.startsWith('/card-assets/')) {
          const file = req.url.split('?')[0].slice('/card-assets/'.length)
          if (!artFiles.has(file)) { res.writeHead(404).end(); return }
          res.setHeader('Content-Type', file.endsWith('.webp') ? 'image/webp' : 'application/json')
          res.end(readArt(file))
          return
        }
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
    if (cpuRate > 1) {
      const cdp = await seat.newCDPSession(page)
      throttlingSessions.set(page, cdp)
      await cdp.send('Emulation.setCPUThrottlingRate', { rate: cpuRate })
    }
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
  const seekDecision = process.env.L12_PAIRED_SEEK_DECISION === '1'
  const first = await Promise.any(pages.map(async (page, i) => {
    const button = page.getByRole('button', { name: seekDecision && i === 0 ? '选择后攻' : '选择先攻', exact: true })
    await button.waitFor({ state: 'visible' })
    return button
  }))
  await first.click()
  const targetEntry = process.env.L12_PAIRED_ENTRY_TARGET
  assert.ok(!targetEntry || (!seekDecision && ['S01-0002', 'S01-0109'].includes(targetEntry)))
  let targetMatched = false
  async function measureClick(actor, button, play = false, decision = false) {
    await button.click({ trial: true })
    await both(p => p.waitForFunction(() => window.pair.idle()))
    const stopSampling = await startInputSampling(pages[actor], base)
    const stopTiming = measureThreads ? await startPairedTiming(context.browser()) : null
    await both((p, i) => p.evaluate(mode => window.pair.arm(mode), { actor: i === actor, play, decision }))
    console.log('arm')
    assert.equal(await read(), 'ready')
    await button.click()
    await both(async (page, i) => {
      try { await page.waitForFunction(() => window.pair.done()) }
      catch (error) {
        const phases = await both(p => p.evaluate(() => window.pair.phase()))
        throw new Error('Pair timeout ' + JSON.stringify({ play, actor, timedOut:i, phases }), { cause:error })
      }
    })
    // Drain observers only after both endpoints have been recorded.
    const traces = await both(p => p.evaluate(() =>
      new Promise(resolve => requestAnimationFrame(() => resolve(window.pair.finish())))))
    await checkMotion()
    const own = traces[actor], peer = traces[1 - actor]
    await stopSampling?.(own, actor)
    const timing = await stopTiming?.(own, peer)
    assert.equal(own.revision, peer.revision)
    const choice = traces.find(side => side.choice)
    const waiting = traces.find(side => side.waiting)
    assert.equal(!!choice, !!waiting)
    if (choice) {
      assert.ok(play && !own.plain && !peer.plain && choice !== waiting)
      for (const side of traces) {
        assert.ok(side.entryDuration > 0 && side.stages.Finish <= side.stop, 'Choice must not strand either entry')
        if (artRoot) assert.equal(side.art, 1)
      }
    }
    if (play && own.plain && peer.plain) {
      for (const side of traces) {
        const min = [820, 80, 50][motionIndex], max = [820, 190, 80][motionIndex]
        if (motion === 'off') assert.equal(side.handReads, 0)
        if (side.stages.Animate) {
          assert.ok(side.stages.Animate >= side.stages.Granted)
          assert.ok(side.stages.Finish >= side.stages.Animate && side.stages.Finish <= side.stop)
        }
        assert.ok(side.entryDuration >= min && side.entryDuration <= max)
        if (artRoot) assert.equal(side.art, 1, 'Published entry must have a decoded face')
      }
    }
    assert.ok(own.click && own.captured >= own.click && own.sent >= own.captured)
    assert.ok(own.feedbackFrame >= own.captured && own.feedbackFrame <= own.stop)
    assert.ok(Number.isFinite(own.feedbackRaf) && Number.isFinite(own.actorRaf))
    assert.ok(own.ack >= own.received && own.stop >= own.ack)
    for (const t of traces) {
      assert.ok(!t.failed && t.received >= own.click && t.published >= t.received && t.paint >= t.published && t.stop >= t.paint)
    }
    const ms = stamp => Math.round((stamp - own.click) * 100) / 100
    const stages = (prefix, trace) => Object.fromEntries(
      Object.entries(trace.stages).map(([name, stamp]) => [prefix + name, ms(stamp)]))
    console.log('sample ' + JSON.stringify({
      ...timing,
      ...stages('actor', own), ...stages('peer', peer),
      ...(measureGates ? recoveryBreakdown('actor', own) : {}),
      ...(measureGates ? recoveryBreakdown('peer', peer) : {}),
      ...(measureGates ? frameGates('actor', own) : {}),
      ...(measureGates ? frameGates('peer', peer) : {}),
      play: Number(play), decision: Number(decision), cpuRate, motionIndex, entryTimerOnly: Number(entryTimerOnly),
      entryFrameOnly: Number(process.env.L12_PAIRED_ENTRY_FRAME_ONLY === '1'),
      targetMatched: Number(play && targetMatched),
      publishedArt: Number(!!artRoot), ownArt: own.art, peerArt: peer.art,
      actorHandReads: own.handReads, peerHandReads: peer.handReads,
      ownEntryMs: own.entryDuration, peerEntryMs: peer.entryDuration,
      ownFacts: own.facts, peerFacts: peer.facts, plainPlay: Number(own.plain && peer.plain),
      longTaskSupported: Number(own.longTaskInput !== undefined),
      longFrameSupported: Number(own.inputScript !== undefined),
      earlierAudioInit: own.earlierAudioInit, audioRunning: own.audioRunning,
      audioInit: own.audioInit, audioOverlap: own.audioOverlap,
      inputScript: own.inputScript ?? 0, inputLayoutAndPaint: own.inputLayout ?? 0,
      inputBlocked: own.longTaskInput ?? 0, handlerBlocked: own.longTaskHandler ?? 0,
      afterSendBlocked: own.longTaskAfter ?? 0,
      clickToCapture: ms(own.captured), captureToSend: Math.round((own.sent - own.captured) * 100) / 100,
      // These callbacks can share the same frame opportunity.
      sameFeedbackRaf: Number(own.feedbackRaf === own.actorRaf),
      pendingAtFeedback: own.pendingAtFeedback, advancedAtFeedback: own.advancedAtFeedback,
      ackAtFeedback: own.ackAtFeedback, slotAvailableAtFeedback: own.slotAvailableAtFeedback,
      sendToFeedbackBlocked: own.longTaskBeforeFeedback,
      publishToFeedbackBlocked: own.longTaskPublishedBeforeFeedback,
      inputToFeedbackFrame: ms(own.feedbackFrame), send: ms(own.sent), actorRx: ms(own.received),
      actorPublish: ms(own.published), ack: ms(own.ack), actorFrame: ms(own.paint),
      peerRx: ms(peer.received), peerPublish: ms(peer.published), peerFrame: ms(peer.paint),
      bothPaint: ms(Math.max(own.paint, peer.paint)),
      ...(choice ? { choiceReadyMs: ms(choice.stop), waitReadyMs: ms(waiting.stop), choiceByActor: Number(choice === own) } : {
        actorFree: ms(own.stop), peerFree: ms(peer.stop),
        postPaintWait: Math.round((Math.max(own.stop, peer.stop) - Math.max(own.paint, peer.paint)) * 100) / 100,
        bothFree: ms(Math.max(own.stop, peer.stop)),
      }) }))
    assert.equal(await read(), 'recorded')
    return choice ? traces.indexOf(choice) : -1
  }
  // Apply the requested speed even for frame-only runs, before either
  // player's first timed interaction. Reject drift instead of relabeling it.
  await both(p => p.evaluate(mode => window.pair.setMotion(mode), motion))
  const checkMotion = async () => {
    for (const applied of await both(p => p.evaluate(() => window.pair.motion())))
      assert.equal(applied, motion, 'Paired motion changed during measurement')
  }
  await checkMotion()
  for (const actor of [0, 1])
    await measureClick(actor, pages[actor].locator('[data-tutorial-action="keep-all-mulligan"]:visible'))
  if (measurePlay) {
    // This is a real initial hand. Advance only through legal end-turn controls
    // until a deployable legion appears. No state edits or direct command injection.
    let played = false
    for (let turn = 0; turn < 6 && !played; turn++) {
      await both(p => p.waitForFunction(() => window.pair.idle()))
      const sides = await both(p => p.evaluate(() => {
        const game = window.pair.net.l12State.game
        return { active: game.activePlayer, seat: game.you }
      }))
      const actor = sides.findIndex(side => side.seat === side.active)
      assert.ok(actor >= 0 && sides[0].active === sides[1].active)
      const page = pages[actor]
      const index = await page.evaluate(({ seekDecision, turn, targetEntry }) => {
        const { game } = window.pair.net.l12State
        if (game.phase !== 'Main' || game.you !== game.activePlayer) return -1
        const hand = game.players[game.you].hand
        const buttons = [...document.querySelectorAll('.hand-card-wrap.playable')]
        const find = id => buttons.findIndex(node => hand.some(card => card.instanceId === node.dataset.tutorialCardInstance
          && card.cardType === 'legion' && (!id || card.cardId === id)))
        // The regression's host can play the optional four-cost entry on
        // turn four. Never force the draw or count a miss as a hit.
        if (seekDecision && turn < 4) return find('S01-0108')
        if (targetEntry && turn < 4) return find(targetEntry)
        return find()
      }, { seekDecision, turn, targetEntry })
      if (index >= 0) {
        targetMatched = !!targetEntry && turn < 4
        await page.locator('.hand-card-wrap.playable').nth(index).click()
        const slot = page.locator('.formation-slot.available[data-tutorial-player-index="' + sides[actor].seat + '"]').first()
        const responder = await measureClick(actor, slot, true)
        if (seekDecision && turn < 4) assert.equal(responder, actor, 'Expected an optional entry decision')
        if (responder >= 0) {
          const owner = pages[responder]
          const decline = await owner.evaluate(() => window.pair.decline())
          assert.ok(decline)
          const button = owner.locator('button[data-tutorial-choice="' + decline + '"]:visible')
          await measureClick(responder, button, false, true)
        }
        played = true
      } else {
        const rev = await page.evaluate(() => window.pair.net.l12State.game.revision)
        await page.locator('[data-tutorial-action="end-turn"]:visible').click()
        await both(p => p.waitForFunction(before => window.pair.net.l12State.game.revision > before, rev))
      }
    }
    assert.ok(played, 'No legal legion play available within six turns')

    // Break the two test transports together. Compare private projections inside
    // each browser only. Never export hands, match ids, session ids or tokens.
    const recovery = await both(p => p.evaluate(async () => {
      const { net, idle } = window.pair
      const state = net.l12State
      const fingerprint = () => {
        const game = state.game
        const me = game.players[game.you]
        return JSON.stringify([state.accountId, game.matchId, game.you, game.revision,
          game.activePlayer, game.phase, me.hand.map(card => card.instanceId),
          me.field.map(row => row.map(card => card?.instanceId ?? null))])
      }
      if (!state.accountId || !state.game.matchId) throw Error('Missing live seat')
      const before = fingerprint()
      const generation = state.connectionGeneration
      const old = state.socket
      net.startAutomaticConnection()
      const start = performance.now()
      old.close(4000, 'local paired recovery')
      let disconnected, reopened
      for (;;) {
        await new Promise(resolve => requestAnimationFrame(resolve))
        const elapsed = performance.now() - start
        if (elapsed > 12000) throw Error('Paired recovery did not complete')
        if (state.status === 'offline') disconnected ??= elapsed
        if (state.socket && state.socket !== old) reopened ??= elapsed
        if (state.connectionGeneration <= generation || state.recoveryPhase !== 'snapshot-acknowledged'
          || !state.game || !idle()) continue
        if (before !== fingerprint() || state.connectionGeneration !== generation + 1
          || disconnected === undefined || reopened === undefined)
          throw Error('Reconnected player view or transport did not match')
        return { disconnected, reopened, restored: elapsed, generationDelta: state.connectionGeneration - generation }
      }
    }))
    writeFileSync(path.join(process.env.L12_PAIRED_OUT, 'recovery.json'), JSON.stringify(recovery), { flag: 'wx' })
  }
  if (process.env.L12_PAIRED_REVEAL === '1') {
    const reveal = await measurePublicReveal(pages[0], !!artRoot)
    assert.deepEqual(errors, [])
    writeFileSync(path.join(process.env.L12_PAIRED_OUT, 'public-reveal.json'), JSON.stringify(reveal), { flag: 'wx' })
  }
  if (process.env.L12_PAIRED_SCENARIOS === '1') {
    // Keep the original measurement ahead of any tracing overhead or warmup.
    const measure = (page, trace = false) => measureBattleFrames(page, trace, frameMode, motion)
    const frames = await measure(pages[0])
    assert.deepEqual(errors, [])
    writeFileSync(path.join(process.env.L12_PAIRED_OUT, 'battle-frames.json'), JSON.stringify(frames), { flag: 'wx' })
    if (process.env.L12_PAIRED_PHASES === '1') {
      const { traceAppends } = await import('./trace-battle-appends.mjs')
      const phases = await traceAppends(pages[0], measure, throttlingSessions.get(pages[0]))
      assert.deepEqual(phases.hashes, frames.map(row => row.logHash))
      assert.deepEqual(errors, [])
      writeFileSync(path.join(process.env.L12_PAIRED_OUT, 'append-phases.json'), JSON.stringify({ ...phases, frameMode, motion }), { flag: 'wx' })
    }
  }
  assert.deepEqual(errors, [])
} finally {
  input.close()
  await context?.close()
  await server.close()
}
