import { l12State, listSpectatableRooms, type WatchGame } from '../net'
import { isAdmin, platformState } from '../platform'

// Tickets rotate on every read and do not contain a room or match identifier.
// Compare both public seats on admission only. Players can rename during a match.
export function rankedSeats(players: { name:string; masterId?:string; master?:{masterId:string} }[]) {
  if (players?.length!==2 || players.some(p=>!p.name || !(p.masterId || p.master?.masterId))) return ''
  return JSON.stringify(players.map(p=>[p.name,p.masterId || p.master?.masterId]))
}

/** Each directory request replaces the previous tickets. Fetch once just before joining. */
export async function bestRankedDirectorRoom(signal: AbortSignal): Promise<WatchGame | undefined> {
  const viewer = platformState.account?.id
  const eligible = () => !signal.aborted && !!viewer && viewer === platformState.account?.id
    && isAdmin.value && !l12State.room
  if (!eligible()) return
  const result = await listSpectatableRooms('rankedDirector', 1, signal)
  if (!eligible()) return
  if (!result) throw new Error('暂时无法获取排位对局')
  return result.rows.find(game => game.mode === 'ranked' && game.ticket && rankedSeats(game.players))
}
