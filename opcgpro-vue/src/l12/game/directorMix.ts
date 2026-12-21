import { computed, reactive, ref, watch } from 'vue'

// Device-local broadcast mix. Do not read or save the player's account audio preferences.
const defaults = {
  master: 100, music: 25, battle: 70, transition: 50, video: 80, voice: 85,
  duck: true, battleEnabled: true, transitionEnabled: true,
}
const storageKey = 'l12.director.mix.v1'
export const directorMix = reactive({ ...defaults })
export const directorVideoVolume = computed(() => directorMix.master * directorMix.video / 10000)
export const soundBlocked = ref(false)
export const musicFailed = ref(false)
export const mixSaved = ref(true)
export const retrySound = ref<(() => void) | null>(null)
export function resetMix() { Object.assign(directorMix, defaults) }

try {
  const saved = JSON.parse(localStorage.getItem(storageKey) || '{}')
  for (const key of Object.keys(defaults) as (keyof typeof defaults)[]) {
    const value = saved?.[key]
    if (typeof value === 'boolean' && typeof defaults[key] === 'boolean')
      Object.assign(directorMix, { [key]: value })
    if (Number.isFinite(value) && typeof defaults[key] === 'number')
      Object.assign(directorMix, { [key]: Math.max(0, Math.min(100, Math.round(value))) })
  }
} catch { /* Storage may be disabled. The mixer still works for this session. */ }
watch(directorMix, mix => {
  try {
    localStorage.setItem(storageKey, JSON.stringify(mix))
    mixSaved.value = true
  } catch { mixSaved.value = false }
})
