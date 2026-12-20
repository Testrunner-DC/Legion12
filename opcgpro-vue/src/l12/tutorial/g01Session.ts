import type { ActiveTutorialState } from '../types'
import { optionalSessionStorage } from '../browserStorage'

export type Run = { accountId: string; generation: number; target: string }
let bound: (Run & { matchId: string }) | null = null
const key = 'l12:testrun:g01:match'

// A recovered match stays outside the course, without resuming automation.
export function bindRun(t: ActiveTutorialState, run: Run) {
  if (t.lessonId !== 'response' || t.recipeId !== 'public-response-v1'
    || t.stepId !== 'response-artifact' || run.accountId !== t.accountId
    || run.generation !== t.connectionGeneration) return
  bound = { ...run, matchId: t.matchId }
  optionalSessionStorage.setItem(key, t.matchId)
}

export function runTarget(t: ActiveTutorialState | null) {
  if (!t || t.lessonId !== 'response' || t.recipeId !== 'public-response-v1') return null
  if (bound?.matchId === t.matchId && bound.accountId === t.accountId)
    return bound.generation === t.connectionGeneration ? bound.target : 'manual'
  return optionalSessionStorage.getItem(key) === t.matchId ? 'manual' : null
}

export function pauseRun() {
  if (bound) bound.target = 'manual'
}
