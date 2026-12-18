import { inject, nextTick, onBeforeUnmount, onMounted, provide, watch, type InjectionKey } from 'vue'
import type { ActionEvent, GameState } from '../types'
import { createDirectorSound, type Cue } from './directorSound'
import { directorMix, retrySound } from './directorMix'
import { createPresentationSequenceCoordinator, type PresentationSequenceCoordinator } from './presentationSequenceCoordinator'

export type DirectorAudioScene = 'standby'|'rankings'|'video'|'intro'|'draft'|'play'|'result'|'replay'|'off'
type CueClaim = (sequence:number, priority?:number) => (() => void) | undefined
const claimKey: InjectionKey<CueClaim> = Symbol('director-audio')

// Only director boards install this adapter. Waiting for the actual presentation
// grant keeps a queued hit behind the preceding attack/rest or zone movement.
export function useDirectorSequence(busy:(value:boolean)=>void):PresentationSequenceCoordinator {
  const claim = inject(claimKey, undefined)
  const coordinator = createPresentationSequenceCoordinator(busy)
  if (!claim) return coordinator
  return {
    ...coordinator,
    reserve(sequence, priority, options) {
      const reservation = coordinator.reserve(sequence, priority, options)
      const fire = claim(sequence, priority)
      if (!fire) return reservation
      let cancelled = false
      return {
        ...reservation,
        cancel() { cancelled = true; reservation.cancel() },
        async waitUntilGranted() {
          const release = await reservation.waitUntilGranted()
          // The owner can decline a grant if its visual vanished while waiting.
          queueMicrotask(() => queueMicrotask(() => { if (!cancelled) fire() }))
          return presented => { if (presented === false) cancelled = true; release(presented) }
        },
      }
    },
  }
}

function eventCue(event: ActionEvent): Cue | undefined {
  const combat = event.playerCombat
  if (event.type==='defense' && combat?.outcomeCode==='blocked') return 'block'
  if (event.type === 'leave' && event.playerDeparture?.code?.toLowerCase() === 'defeat') return 'destroy'
  if ((event.type === 'damage' || event.type === 'defense') && (combat?.masterDamage ?? 0) > 0) return 'master'
  if (event.type === 'combat' || (event.playerTroopsModifier?.troopsDelta ?? 0) < 0) return 'hit'
  if (event.type === 'attack' || combat?.eventKind === 'attack') return 'attack'
  if (event.type === 'draw') return 'draw'
  if (event.type === 'play' || event.type === 'enter') return 'play'
}
function baseline(g:GameState) {
  return {
    id:g.matchId, revision:g.revision, cursor:Math.max(0,...(g.recentEvents ?? []).map(e => e.sequence)),
    turn:g.turnSerial ?? g.activePlayer, draft:g.disasterPreparationStep ?? 0,
    storm:g.activeDisaster?.hidden ? undefined : g.activeDisaster?.cardId,
    hp:g.players.map(p => p.master.hp), runes:g.players.map(p => p.specialZones?.runes ?? 0),
  }
}

/** Inputs must be the delayed, redacted program (or the replay), never the websocket feed. */
export function useDirectorAudio(scene:()=>DirectorAudioScene, display:()=>GameState|null, replay:()=>boolean) {
  const sound = createDirectorSound()
  const pending = new Map<number, { cue:Cue; fire:()=>void; reserved:boolean }>()
  let epoch = 0
  let previous:ReturnType<typeof baseline>|undefined
  let priorScene:DirectorAudioScene|undefined
  let priorReplay = false
  provide(claimKey, (sequence, priority) => {
    const job = pending.get(sequence)
    if (!job) return
    // Zone movement, state change and combat have independent reservations.
    const expected = job.cue === 'play' || job.cue === 'draw' ? 20 : job.cue === 'attack' ? 30 : 40
    if (priority !== expected) return
    job.reserved = true
    return job.fire
  })

  function events(game:GameState, current:ReturnType<typeof baseline>, before:ReturnType<typeof baseline>) {
    const token = epoch
    const fresh = (game.recentEvents ?? []).filter(e => e.sequence > before.cursor)
    current.cursor = Math.max(current.cursor, before.cursor)
    if (current.turn !== before.turn) sound.cue('turn')
    if (current.storm && current.storm !== before.storm) sound.cue('storm')
    if (current.runes.some((n,i) => n > before.runes[i])) sound.cue('rune')
    if (current.hp.some((n,i) => n < before.hp[i]) && !fresh.some(e => eventCue(e)==='master')) sound.cue('master')
    for (const event of fresh) {
      const cue = eventCue(event)
      if (!cue) continue
      let fired = false
      const job = {
        cue, reserved:false,
        fire:() => {
          if (token !== epoch || fired || (scene() !== 'play' && scene() !== 'replay')) return
          fired = true
          sound.cue(cue)
        },
      }
      pending.set(event.sequence, job)
      // No animation (reduced motion, missing anchor, or a pure log event).
      void nextTick(() => {
        if (token !== epoch) return
        pending.delete(event.sequence)
        if (!job.reserved) job.fire()
      })
    }
  }
  function update() {
    const output = scene()
    const frame = display()
    const current = frame ? baseline(frame) : undefined
    const reset = output !== priorScene || replay() !== priorReplay || current?.id !== previous?.id ||
      (current && previous && current.revision < previous.revision)
    if (reset) {
      ++epoch
      pending.clear()
      sound.clear()
      sound.music(output==='off' || output==='video' ? 'silent' :
        ['play','draft','replay','intro'].includes(output) ? 'battle' : 'site')
      if (output === 'intro') sound.cue('intro', true)
      else if (output === 'result') sound.cue(frame?.recentEvents?.some(e => e.type==='special-victory') ? 'victory' : 'result', true)
      else if (priorScene && priorScene !== output && output !== 'off' && output !== 'video') sound.cue('wipe', true)
    } else if (frame && current && previous) {
      if (output==='draft' && current.draft > previous.draft) sound.cue(current.draft<=3 ? 'ban' : 'pick')
      if (output==='play' || output==='replay') events(frame, current, previous)
    }
    priorScene = output
    priorReplay = replay()
    previous = current
  }
  watch(directorMix, sound.levels)
  let unwatch: (()=>void) | undefined
  onMounted(() => {
    sound.unlock()
    retrySound.value = sound.unlock
    window.addEventListener('pointerdown', sound.unlock, true)
    window.addEventListener('keydown', sound.unlock, true)
    unwatch = watch([scene, replay, () => display()?.matchId, () => display()?.revision,
      () => display()?.recentEvents?.at(-1)?.sequence, () => display()?.disasterPreparationStep],
      update, { immediate:true })
  })
  onBeforeUnmount(() => {
    ++epoch
    pending.clear()
    unwatch?.()
    window.removeEventListener('pointerdown', sound.unlock, true)
    window.removeEventListener('keydown', sound.unlock, true)
    if (retrySound.value === sound.unlock) retrySound.value = null
    sound.destroy()
  })
}
