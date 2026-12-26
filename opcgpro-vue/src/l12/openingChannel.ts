import type { InjectionKey } from 'vue'
import type { GameState } from './types'

type Player = GameState['players'][number]
export type OpeningPlayer = Pick<Player, 'playerIndex' | 'name' | 'faction'> & {
  master: Pick<Player['master'], 'masterId' | 'masterImageUrl' | 'masterName' | 'deployedAsLegion'>
}
export type OpeningPair = { you: number; players: readonly OpeningPlayer[] }

// One app instance, one live entrance. Never persisted or sent over the wire.
export interface OpeningRun {
  sandbox: OpeningPair | null
  matchId: string | undefined
  startedAt: number | null
  skipped: boolean
  stage: HTMLElement | null
  settled: boolean
  offset: number
}

export interface OpeningChannel {
  sandbox: OpeningPair | null
  run: OpeningRun | null
}
export const openingKey: InjectionKey<OpeningChannel> = Symbol('opening')
export const openingIntroDurationMs = 6230

// Hold the reveal at 1.8 seconds while routing. Slow routes can hold
// that frame indefinitely, but only the board owns dice and decisions.
export function openingProgress(run: OpeningRun | null, duration: number) {
  if (run?.startedAt == null) return 0
  return Math.min(Math.max(0, performance.now() - run.startedAt), Math.round(duration * 1800 / openingIntroDurationMs))
}
