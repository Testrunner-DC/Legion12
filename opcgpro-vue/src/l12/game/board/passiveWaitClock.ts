import { inject, provide, shallowRef, type InjectionKey, type ShallowRef } from 'vue'
import type PlayerTurnClock from '../PlayerTurnClock.vue'

type Clock = InstanceType<typeof PlayerTurnClock>
const key: InjectionKey<ShallowRef<Clock | null>> = Symbol('passive wait clock')

export function providePassiveWaitClock() {
  const clock = shallowRef<Clock | null>(null)
  provide(key, clock)
  return clock
}

export function usePassiveWaitClock() { return inject(key, null) }
