import { watch } from 'vue'
import type { ActionEvent } from '../types'
import { playL12EventCue, type L12EventCue } from './useL12ActionAudio'

function cueFor(event: ActionEvent): L12EventCue | null {
  if (event.playerDeparture?.code === 'defeat') return 'defeat'
  if ((event.playerTroopsModifier?.troopsDelta ?? 0) < 0) return 'hit'
  if (event.type === 'destroy' || event.type === 'death') return 'destroy'
  if (event.type === 'draw') return 'draw'
  if (event.type === 'play' || event.type === 'enter') return 'play'
  return null
}

/** 把对局事件流映射成四类音效；只处理本次新增的事件，避免重连快照重复发声。 */
export function useL12EventAudio(readEvents: () => ActionEvent[] | undefined) {
  let cursor = -1
  watch(
    () => (readEvents() ?? []).map(event => event.sequence).join(','),
    () => {
      const events = readEvents() ?? []
      if (cursor < 0) {
        cursor = events.length ? Math.max(...events.map(event => event.sequence)) : 0
        return
      }
      const fresh = events.filter(event => event.sequence > cursor).sort((a, b) => a.sequence - b.sequence)
      if (!fresh.length) return
      cursor = fresh[fresh.length - 1].sequence
      for (const event of fresh) {
        const cue = cueFor(event)
        if (cue) playL12EventCue(cue)
      }
    },
    { immediate: true },
  )
}