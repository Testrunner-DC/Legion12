// Run only in the paired loopback host. Start from a projected synthetic seat,
// then drive a synthetic board with live or replay timing. Event histories
// here measure rendering only, never combat outcomes or the remote service.
// Keep the historical stress samples first and comparable. Live snapshots
// also need a full rolling window, where appending evicts the oldest group.
export const snapshotLimit = 128
export async function measureBattleFrames(page, traceWindows, frameMode, motion) {
  if (!['live', 'replay'].includes(frameMode) || !['standard', 'fast', 'off'].includes(motion))
    throw Error('Invalid battle measurement settings')
  return page.evaluate(async ({ traceWindows, frameMode, motion, snapshotLimit }) => {
    const assertMotion = () => {
      if (window.pair.motion() !== motion) throw Error('Unexpected motion during frame sample')
    }
    assertMotion()
    const mark = name => { if (traceWindows) performance.mark('l12-lab-' + name) }
    const live = frameMode === 'live'
    if (document.documentElement.dataset.l12Viewport !== 'landscape'
      || !document.querySelector('.l12-landscape-surface .game-page')
      || !document.getElementById('l12-landscape-teleports')) throw Error('Missing battle viewport')
    const frame = () => new Promise(resolve => requestAnimationFrame(() => resolve(performance.now())))
    const rounded = value => Math.round(value * 100) / 100
    const card = { instanceId: 'scenario', cardId: 'synthetic', name: '合成军团', cardType: 'legion', troops: 4000 }
    const action = (sequence, type, fields = {}) => ({
      sequence, type, text: type === 'draw' ? '摸1张' : '合成效果', cards: [card], playerIndex: 0, ...fields,
    })
    function batch(kind, start) {
      if (kind === 'combat' || kind === 'rolling-combat') {
        const combat = (offset, eventKind, outcomeCode) => action(start + offset, eventKind, {
          playerIndex: offset === 0 ? 0 : 1,
          playerCombat: { combatId: 'attack-' + start, eventKind, outcomeCode, attackerTroops: 4000 },
        })
        return [combat(0, 'attack', 'declared'), combat(1, 'defense', 'unblocked')]
      }
      const group = { playerLogGroupId: 'play:' + start, playerLogTiming: 'enter' }
      return [action(start, 'play', group),
        ...[1, 2, 3].map(i => action(start + i, 'effect-result',
          { ...group, causeSequence: start, effectText: '摸' + i + '张' }))]
    }
    // Distinguish a Vue flush from the wait for the next frame. Long-frame
    // attribution is partial. Never store browser entries, URLs or card text.
    const intervals = [], forced = []
    const observe = entries => {
      for (const entry of entries) {
        const end = entry.startTime + entry.duration
        if (entry.styleAndLayoutStart > 0) intervals.push(['render', entry.styleAndLayoutStart, end])
        for (const script of entry.scripts ?? []) {
          const until = script.startTime + script.duration
          intervals.push(['script', script.startTime, until])
          // Forced layout has no separate timestamp. Only attribute fully
          // contained scripts so an unrelated task cannot inflate the total.
          forced.push([script.startTime, until, script.forcedStyleAndLayoutDuration || 0])
        }
      }
    }
    const observer = PerformanceObserver.supportedEntryTypes.includes('long-animation-frame')
      ? new PerformanceObserver(list => observe(list.getEntries())) : null
    observer?.observe({ type: 'long-animation-frame' })
    function phases(from, flushed, until) {
      const afterFlushMs = rounded(until - flushed)
      if (!observer) return { afterFlushMs, longFrame: null }
      observe(observer.takeRecords())
      const overlap = kind => rounded(intervals.reduce((total, [type, start, end]) =>
        type === kind ? total + Math.max(0, Math.min(until, end) - Math.max(from, start)) : total, 0))
      const forcedMs = rounded(forced.reduce((sum, [start, end, duration]) =>
        start >= from && end <= until ? sum + duration : sum, 0))
      return { afterFlushMs, longFrame: { scriptMs: overlap('script'), renderTailMs: overlap('render'), forcedMs } }
    }
    const { nextTick, show, snapshot, dispose, busy, boardProps } = window.replayLab(live)
    const checkBoard = () => {
      assertMotion()
      const { readOnly, replayPlaybackSpeed } = boardProps()
      if (readOnly !== !live || replayPlaybackSpeed !== (live ? null : 2))
        throw Error('Unexpected board timing during frame sample')
      return replayPlaybackSpeed
    }
    const results = []
    const scenarios = [['combat', 80], ['chain', 80], ['long', 400]]
    if (live) scenarios.push(['rolling-combat', snapshotLimit / 2], ['rolling-chain', snapshotLimit / 4])
    // Match the immutable network projection. Freeze only the synthetic
    // events and do it outside the renderer timing window.
    function freezeEvents(value) {
      if (!value || typeof value !== 'object' || Object.isFrozen(value)) return value
      Object.freeze(value)
      for (const child of Object.values(value)) freezeEvents(child)
      return value
    }
    try {
      for (const [kind, count] of scenarios) {
        const rolling = kind.startsWith('rolling-')
        const events = []
        for (let i = 0; i < count; i++)
          events.push(...batch(kind, events.length + 1))
        if (rolling) {
          if (events.length !== snapshotLimit) throw Error('Incorrect live snapshot size')
          freezeEvents(events)
        }
        const base = { ...snapshot, matchId: 'lab-' + kind, phase: 'Main', pendingPrompt: null, pendingDefense: null,
          effectStack: [], revision: 1, recentEvents: events }
        await frame()
        const beforeMount = window.logProjectionMs
        const start = performance.now()
        mark(kind + '-mount-start')
        show(base)
        await nextTick()
        const patched = performance.now()
        mark(kind + '-mount-flush')
        const mounted = await frame()
        mark(kind + '-mount-end')
        await frame()
        const readLog = () => [...document.querySelectorAll('.battle-event-log [data-event-sequence]')]
          .map(row => row.getAttribute('data-event-sequence') + ':' + row.textContent).join('|')
        const playbackSpeed = checkBoard()
        const text = readLog()
        if (!text || document.hidden) throw Error('Unobservable board')
        const rowCount = document.querySelectorAll('.battle-event-log [data-event-sequence]').length
        const logElements = document.querySelectorAll('.battle-event-log .event-content *').length
        const measured = []
        const afterMount = window.logProjectionMs
        const samples = window.logVisits
        let last = await frame()
        for (let i = 0; i < 12; i++) {
          // Re-publish the same event window on otherwise changing board snapshots.
          const begin = performance.now()
          show({ ...base, players: base.players.map(player => ({ ...player })), revision: i + 2 })
          const pendingFrame = frame()
          await nextTick()
          const flush = performance.now() - begin
          const at = await pendingFrame
          measured.push({ flush: rounded(flush), gap: rounded(at - last) })
          last = at
        }
        if (text !== readLog() || document.hidden) throw Error('Unchanged events altered the log')
        const repeats = window.logVisits - samples
        const extra = batch(kind, events.length + 1)
        const nextWindow = rolling ? freezeEvents(events.slice(extra.length).concat(extra)) : null
        // This synthetic update changes only the log, not the hand or viewport.
        // Rewriting inherited variables can invalidate styles across the whole board.
        const stage = document.querySelector('.board-stage')
        const slots = stage?.querySelectorAll('.hand-card-wrap, .l12-hand > .card-back')
        if (!stage?.style.getPropertyValue('--l12-board-unit') || !slots?.length
          || !slots[0].style.getPropertyValue('--fan-angle')) throw Error('Missing board or fan layout')
        let layoutWrites = 0
        const changes = new MutationObserver(records => { layoutWrites += records.length })
        for (const node of [stage, ...slots]) changes.observe(node, { attributeFilter: ['style'] })
        const logList = document.querySelector('.battle-event-log .event-list')
        const viewportHeight = Object.getOwnPropertyDescriptor(Element.prototype, 'clientHeight').get
        let logViewportReads = 0
        // Local to the fixture. Reading a dirty log during the Vue flush can
        // force style/layout for the entire board before the browser paints.
        Object.defineProperty(logList, 'clientHeight', { configurable: true, get() {
          logViewportReads++
          return viewportHeight.call(this)
        } })
        const beforeAppend = window.logProjectionMs
        const updateAt = await frame()
        mark(kind + '-start')
        show({ ...base, revision: 14, recentEvents: nextWindow ?? events.concat(extra) })
        await nextTick()
        const updatePatched = performance.now()
        mark(kind + '-flush')
        const updated = await frame()
        mark(kind + '-end')
        layoutWrites += changes.takeRecords().length
        changes.disconnect()
        if (layoutWrites) throw Error('Log append rewrote unchanged stage or hand styles: ' + layoutWrites)
        const afterAppend = window.logProjectionMs
        if (text === readLog()) throw Error('New events never reached log')
        const deadline = updated + 8000
        let end = await frame()
        const secondFrameMs = rounded(end - updateAt)
        delete logList.clientHeight
        if (logList.scrollHeight - logList.scrollTop - logList.clientHeight > 2)
          throw Error('Rolling log did not follow the latest event')
        while (busy() && end < deadline) end = await frame()
        if (busy() || document.hidden) throw Error('Presentation did not finish')
        // Read back the entire history separately from initial paint and append
        // timing. Its digest must still match the non-windowed reference.
        const list = document.querySelector('.battle-event-log .event-list')
        const countRows = () => list.querySelectorAll('[data-event-sequence]').length
        if (!list || !list.clientHeight || list.scrollTop <= 0) throw Error('Hidden log window')
        const viewport = list.clientHeight, scrollHeight = list.scrollHeight
        const tail = readLog()
        list.dispatchEvent(new WheelEvent('wheel', { deltaY: -1 }))
        list.scrollTop = 1
        list.dispatchEvent(new Event('scroll'))
        await frame()
        await frame()
        // A 128-event chain may already fit the loaded rows on a tall board.
        // Only demand expansion if there really is an earlier group to load.
        if ((!rolling || rowCount < count) && (countRows() <= rowCount || list.scrollTop <= 1))
          throw Error('Earlier log was not anchored')
        // Synthetic keyboard events do not perform the browser's default
        // scroll when all rows have already loaded and Home is not intercepted.
        if (list.dispatchEvent(new KeyboardEvent('keydown', { key: 'Home', cancelable: true }))) list.scrollTop = 0
        await frame()
        await frame()
        const historyRows = countRows()
        if (list.scrollTop > 1 || !readLog().endsWith(tail)) throw Error('History mismatch ' + [kind, historyRows, list.scrollTop, readLog().endsWith(tail)])
        if (rolling) {
          const ids = [...list.querySelectorAll('[data-event-sequence]')].map(row => Number(row.dataset.eventSequence))
          if (ids.length !== count || ids.some((id, i) => id !== nextWindow[i * extra.length].sequence))
            throw Error('Incorrect rolling log boundaries')
        }
        const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(readLog()))
        checkBoard()
        results.push({ kind, frameMode, motion, playbackSpeed, layoutWrites, events: events.length, rows: rowCount, logElements, viewport, scrollHeight, historyRows, repeats, initialMs: rounded(mounted - start),
          initialFlushMs: rounded(patched - start), updateFlushMs: rounded(updatePatched - updateAt),
          initialProjectionMs: rounded(afterMount - beforeMount), updateProjectionMs: rounded(afterAppend - beforeAppend),
          initialPhases: phases(start, patched, mounted), updatePhases: phases(updateAt, updatePatched, updated),
          updateMs: rounded(updated - updateAt), logViewportReads, secondFrameMs, settledMs: rounded(end - updateAt),
          workload: rolling ? 'rolling' : 'stress', appended: extra.length, evicted: rolling ? extra.length : 0,
          unchangedFlushMs: measured.map(sample => sample.flush),
          gapsMs: measured.map(sample => sample.gap), above50ms: measured.filter(sample => sample.gap > 50).length,
          logHash: Array.from(new Uint8Array(digest), b => b.toString(16).padStart(2, '0')).join('') })
      }
    } finally {
      observer?.disconnect()
      dispose()
    }
    return results
  }, { traceWindows, frameMode, motion, snapshotLimit })
}
