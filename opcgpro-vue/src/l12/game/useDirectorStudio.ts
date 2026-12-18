import { directorPulse } from './directorPulse'
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import type { GameState } from '../types'
import styles from './DirectorConsole.css?inline'

export type DirectorDetail = {
  cardId: string
  name: string
  imageUrl?: string
  effectText?: string
  opponent?: { cardId: string; name: string; imageUrl?: string }
}

// One authenticated room, one capture surface. Only the operator controls live in the popup.
export function useDirectorStudio(source: () => GameState | null, connected: () => boolean) {
  const target = shallowRef<HTMLElement | null>(null)
  const blocked = ref(false)
  const locked = ref(false)
  const delay = ref(0)
  const frame = shallowRef<GameState>()
  const waiting = computed(() => !!source() && delay.value > 0 && !frame.value)
  const game = computed(() => !connected() || !source()?.matchId ? null :
    delay.value ? frame.value ?? null : source())
  let popup: Window | null = null
  let poll: (() => void) | undefined
  function release() {
    poll?.()
    popup = null
    target.value = null
  }
  function close() {
    const child = popup
    release()
    child?.close()
  }
  function open() {
    if (popup && !popup.closed) { popup.focus(); return }
    const url = new URL(import.meta.env.BASE_URL+'director-studio.html', location.href)
    const child = window.open(url.href, '_blank', 'popup,width=1200,height=780,resizable=yes,scrollbars=yes')
    blocked.value = !child
    if (!child) return
    release()
    popup = child
    locked.value = true
    const started = performance.now()
    poll = directorPulse(() => {
      if (child.closed) { release(); return }
      if (target.value) return
      if (performance.now()-started > 10000) { close(); blocked.value = true; return }
      // Mount only in our fully navigated, script-free document.
      try {
        if (child.location.href !== url.href) return
        const doc = child.document
        const host = doc.getElementById('director-studio')
        if (!host) return
        const style = doc.createElement('style')
        style.textContent = styles
        doc.head.appendChild(style)
        target.value = host
        child.addEventListener('pagehide', () => { if (popup === child) release() }, { once:true })
      } catch { close(); blocked.value = true }
    }, 100)
  }

  // No live fallback while a delayed signal is priming, disconnected or changing rooms.
  const queue: { time: number; game: GameState }[] = []
  const epoch = ref(0)
  const firstDue = ref(0)
  let tick = 0
  function clearBuffer() {
    window.clearTimeout(tick)
    tick = 0
    queue.length = 0
    firstDue.value = 0
    frame.value = undefined
    epoch.value++
  }
  function deliver() {
    tick = 0
    const now = performance.now()
    while (queue[0] && queue[0].time <= now) frame.value = queue.shift()!.game
    if (queue.length) tick = window.setTimeout(deliver, Math.max(1, queue[0].time - now))
  }
  function identity() {
    const g = source()
    return g?.matchId && JSON.stringify([g.matchId,g.roomCode,g.tournamentId,g.tournamentMatchId,
      g.directorTable?.round,g.directorTable?.table])
  }
  watch([delay, connected, identity, () => source()?.revision, source],
    ([seconds,online,id,revision,current],[oldSeconds,wasOnline,oldId,previous]) => {
      if (seconds !== oldSeconds || !online || !wasOnline || id !== oldId ||
          (revision != null && previous != null && revision < previous)) clearBuffer()
      if (!seconds || !online || !id || !current) return
      // Keep at most 240 buckets, even at a 60 s delay during a burst. Replacement
      // snapshots keep their own due time and never inherit an earlier release.
      const time = performance.now() + seconds * 1000
      const bucket = Math.max(100, seconds * 1000 / 220)
      const last = queue.at(-1)
      if (last && Math.floor(time / bucket) === Math.floor(last.time / bucket)) queue.pop()
      queue.push({time,game:JSON.parse(JSON.stringify(current)) as GameState})
      if (queue.length > 240) queue.shift()
      firstDue.value = queue[0].time
      if (!tick) deliver()
    }, { immediate:true })
  window.addEventListener('pagehide', close)
  onBeforeUnmount(() => {
    window.removeEventListener('pagehide',close)
    close()
    clearBuffer()
  })
  return { target, open, close, blocked, locked, delay, waiting, game, epoch, firstDue }
}
