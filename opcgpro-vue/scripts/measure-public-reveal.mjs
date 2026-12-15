// Loopback only. Observe the actual timer and transition hook. Do not record
// card text, identity, source URL, or any account or session fields.
export function observePublicReveal(code, inject) {
  const duration = 'const duration = publicRevealDuration(publicReveal.value.kind)'
  const timeout = 'if (scaleExit) preparePublicRevealExit(ownerKey)'
  const release = 'owner.release()'
  code = inject(code, duration, duration + "\n  window.revealMark?.('started', duration)")
  code = inject(code, timeout, "window.revealMark?.('elapsed'); " + timeout)
  return inject(code, release, "window.revealMark?.('released'); " + release)
}

export async function measurePublicReveal(page, requireArt) {
  return page.evaluate(async requireArt => {
    const prefs = await import('/src/l12/audioPreferences.ts')
    const original = prefs.audioPreferences.animation
    const frame = () => new Promise(resolve => requestAnimationFrame(resolve))
    const results = []
    const select = () => document.querySelectorAll('[data-ui-contract="public-card-reveal-animation"]')
    const setMode = mode => {
      prefs.audioPreferences.animation = mode
      prefs.syncAudioStore()
      if (document.documentElement.dataset.l12Animation !== mode) throw Error('Animation preference not applied')
    }
    try {
      for (const live of [true, false]) {
        const { show, snapshot, busy, dispose } = window.replayLab(live)
        try {
          // Only the fixture's own, already visible hand is a source of test art.
          const source = snapshot.players[snapshot.you].hand.find(card => card.cardType === 'legion')
            ?? snapshot.players[snapshot.you].hand[0]
          const card = { ...source, instanceId: 'public-sample' }
          const event = { sequence: 1, type: 'reveal', text: '展示1张牌', cards: [card], playerIndex: 1 - snapshot.you }
          for (const mode of ['standard', 'fast', 'off']) {
            setMode(mode)
            const base = { ...snapshot, phase: 'Main', matchId: 'sample-' + mode, revision: 1,
              recentEvents: [], prompts: [], waitingPrompt: null, pendingDefense: null, effectStack: [] }
            show(base)
            await frame()
            await frame()
            if (busy() || select().length || document.hidden) throw Error('Nonempty presentation baseline')
            const marks = {}
            window.revealMark = (key, ms) => {
              if (key in marks) throw Error('Duplicate reveal boundary')
              marks[key] = performance.now()
              if (key === 'started') marks.budget = ms
            }
            const start = performance.now()
            show({ ...base, recentEvents: [event], revision: 2 })
            let visible, leave, transitionMs, art = false
            while (true) {
              await frame()
              if (document.hidden || performance.now() - start > 8000) throw Error('Presentation never settled')
              const nodes = select()
              if (nodes.length > 1) throw Error('Duplicate reveal')
              const current = nodes[0]
              if (current) {
                if (current.dataset.presentationKind !== 'full-card') throw Error('Expected full-card sample')
                visible ??= performance.now()
                if (!leave && current.classList.contains('public-reveal-leave-active')) {
                  leave = performance.now()
                  transitionMs = Math.round(Math.max(...getComputedStyle(current).transitionDuration.split(',')
                    .map(duration => parseFloat(duration) * 1000)))
                }
                if (!marks.elapsed && Array.from(current.querySelectorAll('img')).some(image =>
                  image.complete && image.naturalWidth > 0 && image.src.includes('/card-assets/cards/'))) art = true
              }
              if (marks.released && !busy() && !current) break
              if (visible && !marks.elapsed && (!busy() || !current)) throw Error('Public reveal ended before timer')
            }
            const end = performance.now()
            if (!visible || !marks.elapsed || !(marks.started <= visible && visible < marks.elapsed
                && marks.elapsed <= marks.released && marks.released <= end) || (requireArt && !art))
              throw Error('Invalid public reveal order or missing image')
            const budget = (live ? { standard:3000, fast:1650, off:700 } : { standard:800, fast:440, off:300 })[mode]
            if (marks.budget !== budget || marks.elapsed - marks.started < budget - 5)
              throw Error('The required reveal duration changed')
            const expected = live ? { standard: 240, fast: 132, off: 0 }[mode] : 240
            if (transitionMs !== expected) throw Error('Unexpected exit transition ' + transitionMs + ' for ' + mode)
            const ms = value => Math.round(value * 10) / 10
            results.push({ mode, replay: !live, art, budgetMs: marks.budget,
              firstFrameMs: ms(visible - start), elapsedMs: ms(marks.elapsed - marks.started),
              leaveObserved: !!leave, transitionMs, exitMs: ms(marks.released - marks.elapsed),
              releaseToIdleMs: ms(end - marks.released), totalMs: ms(end - start) })
            delete window.revealMark
          }
        } finally { dispose() }
      }
    } finally {
      delete window.revealMark
      setMode(original)
    }
    return results
  }, requireArt)
}
