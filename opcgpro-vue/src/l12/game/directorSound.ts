import { directorMix as mix, musicFailed, soundBlocked } from './directorMix'

// Keep one playhead per track. Returning from the desk, a video, or a slate
// continues where that track was faded out instead of repeating its first bars.
type Track = 'site' | 'battle-1' | 'battle-2'
type Voice = { player: HTMLAudioElement; gain: number; from: number }
export type Cue = 'block'|'draw'|'play'|'attack'|'hit'|'destroy'|'master'|'turn'|'rune'|'storm'|'ban'|'pick'|
  'intro'|'result'|'victory'|'wipe'

export function createDirectorSound() {
  const pool = new Map<Track, Voice>()
  let selected: Track | undefined
  let battle: Track = 'battle-1'
  let ramp = 0, duck = 0, attempt = 0
  let speaking = false
  let blocked = false
  let context: AudioContext | undefined
  let effects: GainNode | undefined
  let stings: GainNode | undefined
  const notes = new Set<OscillatorNode>()
  const recent = new Map<Cue, number>()

  function status() { soundBlocked.value = blocked || context?.state === 'suspended' }
  function levels() {
    const master = mix.master / 100
    if (effects) effects.gain.value = mix.battleEnabled ? master * mix.battle / 100 : 0
    if (stings) stings.gain.value = mix.transitionEnabled ? master * mix.transition / 100 : 0
    const music = master * mix.music / 100 * (speaking ? .30 : duck && mix.duck ? .46 : 1)
    for (const {player, gain} of pool.values()) player.volume = Math.max(0, Math.min(1, gain * music))
  }
  function start(player: HTMLAudioElement) {
    const id = ++attempt
    void player.play().then(() => {
      if (id !== attempt) return
      blocked = musicFailed.value = false
      status()
    }).catch(error => {
      if (id !== attempt) return
      blocked = error?.name === 'NotAllowedError'
      musicFailed.value = !blocked
      status()
    })
  }
  function select(track?: Track) {
    if (selected === track) return
    selected = track
    window.clearTimeout(ramp)
    ++attempt
    blocked = musicFailed.value = false
    status()
    if (!track) {
      for (const voice of pool.values()) {
        voice.player.pause()
        voice.gain = 0
      }
      return
    }
    if (!pool.has(track)) {
      const player = new Audio('/audio/legion12-' + track + '.mp3')
      player.volume = 0
      player.loop = track === 'site'
      const advance = () => {
        if (track !== selected || track === 'site') return
        battle = track === 'battle-1' ? 'battle-2' : 'battle-1'
        select(battle)
      }
      player.onended = advance
      player.ontimeupdate = () => {
        if (player.duration - player.currentTime <= 1.6) advance()
      }
      pool.set(track, { player, gain: 0, from: 0 })
    }
    const next = pool.get(track)!.player
    if (next.ended || next.duration - next.currentTime <= 1.6) next.currentTime = 0
    start(next)
    const at = performance.now()
    for (const voice of pool.values()) voice.from = voice.gain
    const fade = () => {
      const t = Math.min(1, (performance.now() - at) / 1600)
      for (const v of pool.values()) {
        v.gain = v.from + ((v.player === next ? 1 : 0) - v.from) * t
        if (t === 1 && v.player !== next) v.player.pause()
      }
      levels()
      if (t < 1) ramp = window.setTimeout(fade, 40)
    }
    fade()
  }
  function unlock() {
    if (!context && window.AudioContext) {
      try {
        context = new AudioContext()
        context.onstatechange = status
        effects = context.createGain()
        stings = context.createGain()
        effects.connect(context.destination)
        stings.connect(context.destination)
        levels()
      } catch { /* Music remains available without Web Audio. */ }
    }
    if (context?.state === 'suspended') void context.resume().catch(status)
    if (selected && (blocked || musicFailed.value)) {
      const active = pool.get(selected)!.player
      if (active.error) active.load()
      start(active)
    }
    status()
  }
  function clear() {
    for (const note of notes) { note.disconnect(); note.stop() }
    notes.clear()
    recent.clear()
    window.clearTimeout(duck)
    duck = 0
    levels()
  }
  function cue(key: Cue, transition = false) {
    const ctx = context
    const output = transition ? stings : effects
    if (!ctx || ctx.state !== 'running' || !output?.gain.value) return
    const now = performance.now()
    if (now - (recent.get(key) ?? -Infinity) < 140) return
    recent.set(key, now)
    if (mix.duck && ['master','hit','destroy','victory','result'].includes(key)) {
      window.clearTimeout(duck)
      duck = window.setTimeout(() => { duck = 0; levels() }, transition ? 1200 : 460)
      levels()
    }
    // The same short motifs as the player cues, on dedicated gain buses.
    function note(hz:number, end:number, duration:number, volume:number, delay=0, type:OscillatorType='sine') {
      const osc = ctx!.createOscillator()
      const env = ctx!.createGain()
      const at = ctx!.currentTime + delay
      osc.type = type
      osc.frequency.setValueAtTime(hz, at)
      osc.frequency.exponentialRampToValueAtTime(end, at + duration)
      env.gain.setValueAtTime(.0001, at)
      env.gain.exponentialRampToValueAtTime(volume, at + .012)
      env.gain.exponentialRampToValueAtTime(.0001, at + duration)
      osc.connect(env).connect(output!)
      notes.add(osc)
      osc.onended = () => { notes.delete(osc); osc.disconnect(); env.disconnect() }
      osc.start(at)
      osc.stop(at + duration + .01)
    }
    switch (key) {
      case 'block': note(250,128,.16,.075,0,'triangle'); note(1540,1280,.24,.055); note(2340,2110,.19,.032,.014); break
      case 'draw': note(660,880,.10,.045); break
      case 'play': note(330,392,.13,.065,0,'triangle'); break
      case 'attack': note(105,420,.24,.07,0,'triangle'); break
      case 'hit': note(185,73,.16,.12,0,'triangle'); note(830,160,.07,.045); break
      case 'master': note(146,44,.45,.17); note(288,78,.18,.11,0,'triangle'); break
      case 'destroy': note(140,60,.27,.12,0,'triangle'); note(463,95,.15,.04,.05); break
      case 'turn': note(392,392,.20,.07); note(587,587,.31,.085,.10); break
      case 'rune': note(880,880,.31,.065); note(1320,1320,.36,.05,.08); break
      case 'storm': note(84,42,1,.15); note(134,65,.79,.06,.22,'triangle'); break
      case 'ban': note(392,196,.25,.09,0,'triangle'); break
      case 'pick': note(330,330,.2,.085); note(494,494,.32,.08,.12); break
      case 'wipe': note(196,392,.32,.05); break
      case 'intro': note(147,147,.72,.11); note(220,220,.72,.08,.17); note(294,294,.66,.08,.34); break
      case 'result':
      case 'victory':
        (key==='victory' ? [196,220,247,294,330,392,523] : [196,294,392,494])
          .forEach((hz, i) => note(hz,hz,.85,.095,i*.15,'triangle'))
        break
    }
  }
  function destroy() {
    clear()
    select()
    for (const {player} of pool.values()) {
      player.onended = player.ontimeupdate = null
      player.removeAttribute('src')
      player.load()
    }
    pool.clear()
    if (context) {
      context.onstatechange = null
      void context.close().catch(() => {})
    }
    soundBlocked.value = musicFailed.value = false
  }
  return { unlock, cue, clear, levels, destroy, context:()=>context,
    speaking:(yes:boolean)=>{ if(speaking!==yes) { speaking=yes;levels() } }, music:(mode:'site'|'battle'|'silent') =>
    select(mode==='site' ? 'site' : mode==='battle' ? battle : undefined) }
}
