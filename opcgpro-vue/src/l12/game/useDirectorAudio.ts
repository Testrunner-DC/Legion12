import { inject, nextTick, onBeforeUnmount, onMounted, provide, watch, type InjectionKey } from 'vue'
import type { ActionEvent, GameState } from '../types'
import { createDirectorSound, type Cue } from './directorSound'
import { action, formation, health, position, rankingCall, sceneCall, type Call } from './directorCommentary'
import { createNarrator } from './directorNarrator'
import { commentary, createVoiceChannel } from './directorVoice'
import type { RankingPage } from './useDirectorRankingsFeed'
import { directorMix, retrySound } from './directorMix'
import { createPresentationSequenceCoordinator, type PresentationSequenceCoordinator } from './presentationSequenceCoordinator'

export type DirectorAudioScene = 'standby'|'rankings'|'video'|'intro'|'draft'|'play'|'result'|'replay'|'off'
export const rankingVoice:InjectionKey<(page?:RankingPage)=>void> = Symbol('director-ranking-voice')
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
    formation:formation(g), hp:g.players.map(p => p.master.hp), runes:g.players.map(p => p.specialZones?.runes ?? 0),
  }
}

/** Inputs must be the delayed, redacted program (or the replay), never the websocket feed. */
export function useDirectorAudio(scene:()=>DirectorAudioScene, display:()=>GameState|null, replay:()=>boolean, signal:()=>number=()=>0) {
  const narrator = createNarrator()
  const sound = createDirectorSound()
  const voice = createVoiceChannel(sound.context,sound.speaking)
  let voiceEpoch=0, analysisTimer=0, lastAnalysis=-Infinity, lastBreak=-Infinity
  const rankTimes=new Map<string,number>()
  function silence(){
    ++voiceEpoch
    window.clearTimeout(analysisTimer)
    voice.clear()
  }
  function analyze(){
    window.clearTimeout(analysisTimer)
    if(scene()!=='play' || commentary.mode==='off') return
    analysisTimer=window.setTimeout(()=>{
      const frame=display()
      if(!frame || scene()!=='play' || performance.now()-lastAnalysis<17000) return
      const line=position(frame,narrator)
      if(line && line.options.length){
        lastAnalysis=performance.now()
        voice.offer(line)
      }
    },4200)
  }
  provide(rankingVoice,page=>{
    if(scene()!=='rankings' || commentary.mode==='off') return
    voice.clear()
    if(!page || performance.now()-(rankTimes.get(page.kind)??-Infinity)<60000) return
    rankTimes.set(page.kind,performance.now())
    voice.offer(rankingCall(page))
  })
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
    const token = epoch, voiceToken=voiceEpoch
    const fresh = (game.recentEvents ?? []).filter(e => e.sequence > before.cursor)
    current.cursor = Math.max(current.cursor, before.cursor)
    if (current.turn !== before.turn) sound.cue('turn')
    if (current.storm && current.storm !== before.storm) sound.cue('storm')
    if (current.runes.some((n,i) => n > before.runes[i])) sound.cue('rune')
    if (current.hp.some((n,i) => n < before.hp[i]) && !fresh.some(e => eventCue(e)==='master')) sound.cue('master')
    // Choose a single headline per update. Keep the animation grant for
    // actions, but do not wait for one to describe a visible HP threshold.
    const speaking=scene()==='play' && commentary.mode!=='off' && game.phase!=='GameOver'
    const storm=speaking && current.storm && current.storm!==before.storm && game.activeDisaster?.name
    let headline:{sequence:number; line:Call}|undefined
    if (speaking) {
      const played=new Set<string>()
      for(const e of fresh) {
        const id=e.cards?.[0]?.instanceId
        const deployment=id && (e.type==='play' || e.type==='enter')
        if (deployment && played.has(id)) continue
        const line=action(e,game,narrator,before.formation)
        if (!line?.options.length) continue
        if (deployment) played.add(id)
        if (!headline || line.priority>headline.line.priority) headline={sequence:e.sequence,line}
      }
      const damage=health(game,before.hp,narrator,!!headline || !!storm,fresh)
      if (damage) {
        headline=undefined
        voice.offer(damage)
      } else if (!headline && storm) voice.offer(narrator.event('storm',0,storm))
    }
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
          if(voiceToken===voiceEpoch && headline?.sequence===event.sequence)
            voice.offer(headline.line)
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
  let lastSignal=signal()
  function introduction(output:DirectorAudioScene,frame:GameState|null) {
    if(commentary.mode==='off') return
    if(output==='standby'){
      if(performance.now()-lastBreak<45000) return
      lastBreak=performance.now()
    }
    voice.offer(sceneCall(output,frame,narrator))
  }
  function update() {
    const output = scene()
    const frame = display()
    const current = frame ? baseline(frame) : undefined
    const reset = lastSignal!==signal() || output !== priorScene || replay() !== priorReplay || current?.id !== previous?.id ||
      (current && previous && current.revision < previous.revision)
    if (reset) {
      ++epoch
      silence()
      narrator.reset()
      lastAnalysis=-Infinity
      introduction(output,frame)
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
    analyze()
    lastSignal=signal()
    priorScene = output
    priorReplay = replay()
    previous = current
  }
  watch([scene,signal,()=>commentary.mode,()=>display()?.matchId], silence, {flush:'sync'})
  watch(()=>commentary.mode,()=>{
    narrator.reset()
    lastAnalysis=lastBreak=-Infinity
    introduction(scene(),display())
    analyze()
  })
  watch(directorMix, sound.levels)
  let unwatch: (()=>void) | undefined
  onMounted(() => {
    sound.unlock()
    retrySound.value = sound.unlock
    window.addEventListener('pointerdown', sound.unlock, true)
    window.addEventListener('keydown', sound.unlock, true)
    unwatch = watch([scene, replay, signal, () => display()?.matchId, () => display()?.revision,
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
    silence()
    voice.destroy()
    sound.destroy()
  })
}
