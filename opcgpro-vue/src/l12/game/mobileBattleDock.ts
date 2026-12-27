import { inject, provide, shallowReactive, type InjectionKey } from 'vue'

export type BattleDockLane = 'route' | 'tools' | 'context' | 'primary' | 'utility'
type BattleDock = Partial<Record<BattleDockLane | 'inspections', HTMLElement | null>>
const key: InjectionKey<BattleDock> = Symbol('mobile-battle-dock')

/** Targets belong to one battle instance. Only the inspection returns are shared with desktop. */
export function provideMobileBattleDock() {
  const dock = inject(key, null) ?? shallowReactive<BattleDock>({})
  provide(key, dock)
  return dock
}
export function useMobileBattleDock() { return inject(key, null) }
