import { useAudioStore } from '@/store/audioStore'
import type { ActionPresentationKind } from './actionPresentation'

type AudioContextConstructor = typeof AudioContext

let context: AudioContext | null = null

function audioContextConstructor(): AudioContextConstructor | null {
  if (typeof window === 'undefined') return null
  return window.AudioContext ?? (window as typeof window & { webkitAudioContext?: AudioContextConstructor }).webkitAudioContext ?? null
}

function ensureContext() {
  if (context) return context
  const Constructor = audioContextConstructor()
  if (!Constructor) return null
  context = new Constructor()
  return context
}

// Device discovery can block the renderer for hundreds of milliseconds.
// Only prepare on a visible board after first paint. No resume or tone here:
// the first trusted input still unlocks suspended contexts where required.
export function scheduleL12ActionAudio() {
  if (context || typeof window === 'undefined' || !window.requestIdleCallback) return
  let idle: number | undefined
  const paint = window.requestAnimationFrame(() => {
    idle = window.requestIdleCallback(() => {
      const { isMuted, sfxVolume } = useAudioStore.getState()
      if (context || document.hidden || isMuted || sfxVolume <= 0) return
      try { ensureContext() } catch { /* Retry on a user gesture. */ }
    })
  })
  return () => {
    window.cancelAnimationFrame(paint)
    if (idle !== undefined) window.cancelIdleCallback(idle)
  }
}

export function primeL12ActionAudio() {
  const current = ensureContext()
  if (current?.state === 'suspended') void current.resume().catch(() => undefined)
}

function tone(frequency: number, duration: number, volume: number, type: OscillatorType, slideTo?: number, delay = 0) {
  const current = ensureContext()
  if (!current || current.state !== 'running') return
  const start = current.currentTime + delay
  const oscillator = current.createOscillator()
  const gain = current.createGain()
  oscillator.type = type
  oscillator.frequency.setValueAtTime(frequency, start)
  if (slideTo) oscillator.frequency.exponentialRampToValueAtTime(Math.max(25, slideTo), start + duration)
  gain.gain.setValueAtTime(0.0001, start)
  gain.gain.exponentialRampToValueAtTime(Math.max(0.0001, volume), start + 0.015)
  gain.gain.exponentialRampToValueAtTime(0.0001, start + duration)
  oscillator.connect(gain).connect(current.destination)
  oscillator.start(start)
  oscillator.stop(start + duration + 0.02)
}

/** Programmatic, project-owned short cues. No BGM or network audio asset. */
export function playL12ActionSound(kind: ActionPresentationKind) {
  const { isMuted, sfxVolume } = useAudioStore.getState()
  if (isMuted || sfxVolume <= 0) return
  const volume = Math.min(0.12, 0.12 * sfxVolume)
  switch (kind) {
    case 'turn-start':
    case 'main-phase':
    case 'turn-end':
      tone(392, 0.12, volume * 0.42, 'sine', 392)
      tone(587, 0.18, volume * 0.46, 'sine', 587, 0.1)
      break
  }
}

export type L12EventCue = 'draw' | 'play' | 'hit' | 'destroy' | 'defeat'

const lastCueAt = new Map<L12EventCue, number>()
const CUE_MERGE_MS = 120

/**
 * 对局事件音效：抽牌 / 打出 / 受击 / 阵亡。
 * 同一类事件在 120 ms 内只响一次，批量结算不会变成连珠炮；仍完全遵循音效开关与音量设置。
 */
export function playL12EventCue(cue: L12EventCue) {
  const { isMuted, sfxVolume } = useAudioStore.getState()
  if (isMuted || sfxVolume <= 0) return
  const now = typeof performance !== 'undefined' ? performance.now() : Date.now()
  const previous = lastCueAt.get(cue) ?? Number.NEGATIVE_INFINITY
  if (now - previous < CUE_MERGE_MS) return
  lastCueAt.set(cue, now)
  const volume = Math.min(0.09, 0.09 * sfxVolume)
  switch (cue) {
    case 'draw':
      tone(660, 0.1, volume * 0.5, 'sine', 880)
      break
    case 'play':
      tone(330, 0.12, volume * 0.55, 'triangle', 392)
      break
    case 'hit':
      tone(185, 0.1, volume * 0.7, 'square', 120)
      break
    case 'destroy':
      // A unit leaving the board: shorter and lower than a hit, distinct from defeat.
      tone(140, 0.16, volume * 0.65, 'triangle', 90)
      break
    case 'defeat':
      tone(150, 0.3, volume * 0.7, 'sawtooth', 70)
      break
  }
}

/** A short two-note notification respecting the player's sound settings. */
export function playL12FriendRequestSound() {
  const { isMuted, sfxVolume } = useAudioStore.getState()
  if (isMuted || sfxVolume <= 0) return
  const volume = Math.min(.08, .08 * sfxVolume)
  tone(523, .12, volume, 'sine')
  tone(784, .22, volume, 'sine', undefined, .13)
}

/** A restrained, locally generated cue matched to the seven-second Osiris sequence. */
export function playL12OsirisVictorySound() {
  const { isMuted, sfxVolume } = useAudioStore.getState()
  if (isMuted || sfxVolume <= 0) return
  primeL12ActionAudio()
  const volume = Math.min(.065, .065 * sfxVolume)
  ;[196, 220, 247, 294, 330].forEach((frequency, index) => {
    tone(frequency, .42, volume * .42, 'sine', frequency * 1.03, .65 + index * .7)
  })
  tone(98, 1.7, volume * .68, 'sine', 73, 4.62)
  tone(392, .75, volume * .48, 'triangle', 523, 5.55)
}
