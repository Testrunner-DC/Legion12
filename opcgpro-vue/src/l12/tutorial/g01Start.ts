import { createTutorial, l12State } from '../net'
import { hasPermission, platformState } from '../platform'
import { bindRun } from './g01Session'

export function canRun() {
  return import.meta.env.MODE === 'testrun' && hasPermission('admin.operations.write')
}

export function startRun(target: string) {
  const accountId = platformState.account?.id
  if (!canRun() || !accountId || l12State.accountId !== accountId) return false
  const generation = l12State.connectionGeneration
  return !!createTutorial('response', t => bindRun(t, { accountId, generation, target }))
}
