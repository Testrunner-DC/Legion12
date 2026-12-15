import type { RankedClockView, RoomState } from '../types'

// Clock and room snapshots arrive separately. Match the timed board while reconnecting.
export function battlePlayerConnection(
  state: { rankedClock: RankedClockView | null; room: RoomState | null },
  playerIndex: number,
): boolean | null {
  return state.rankedClock?.players.find(player => player.playerIndex === playerIndex)?.connected
    ?? state.room?.players.find(player => player.playerIndex === playerIndex)?.connected
    ?? null
}
