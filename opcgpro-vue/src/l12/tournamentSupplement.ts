import type { tournamentApi, Tournament, TournamentOperationMode, TournamentSupplement, PublicTournamentDetail } from './platform'

type Entry = Tournament | PublicTournamentDetail

export const defaultSupplementMinutes = (mode?: TournamentOperationMode) => mode === 'automated' ? 3 : 0
export const validSupplementMinutes = (minutes: number | undefined, mode?: TournamentOperationMode) =>
  typeof minutes === 'number' && Number.isInteger(minutes) && minutes >= (mode === 'automated' ? 1 : 0) && minutes <= 60

export function supplementDelay(window?: TournamentSupplement) {
  if (window?.state !== 'open' || !window.closesAt) return undefined
  const end = Date.parse(window.closesAt)
  const serverTime = Date.parse(window.serverTime ?? '')
  return end - (Number.isFinite(serverTime) ? serverTime : Date.now())
}

// Keep registration and supplement mutually exclusive, even with a stale registrationOpen flag.
// canJoin is supplied per viewer. Never infer eligibility from the public participant list.
export function tournamentEntry(item: Entry) {
  const { supplement, status } = item
  const registering = status === 'registration'
  const ready = registering && (!supplement || supplement.state === 'ready')
  const open = registering && supplement?.state === 'open'
  const available = open && supplement.vacancies > 0 && (supplementDelay(supplement) ?? Infinity) > 0
  const full = item.counts?.registered >= item.maxPlayers
  const canRegister = ready && item.registrationOpen && !full
  const canJoin = available && supplement.canJoin === true
  const title = available ? '补录中' : !ready ? '补录已结束' : full ? '报名已满' : canRegister ? '报名开放中' : '报名已关闭'
  const deadline = supplement?.closesAt ? `${new Date(supplement.closesAt).toLocaleString('zh-CN')} 截止` : '由主办者手动结束'
  const message = available ? `剩余 ${supplement.vacancies} 个名额，${deadline}。满额即止。`
    : !ready ? '赛前签到与补录均已结束。'
    : full ? '普通报名已满。签到结束后如有空位，可在补录开放时选择本人牌库申请。'
    : canRegister ? '报名时无需提交牌库，赛前签到时选择并锁定本人牌库。' : '普通报名已关闭。'
  return { ready, open, available, canRegister, canJoin, title, message }
}

export interface SupplementChange { id: string; version: number; reason: string; minutes?: number }

export function applySupplementChange(api: Pick<typeof tournamentApi, 'openSupplement' | 'closeSupplement'>,
  item: Tournament, input: SupplementChange) {
  const { id, version, minutes } = input
  const reason = input.reason.trim()
  if (!reason || item.id !== id || item.version !== version || item.operationMode !== 'managed'
    || item.status !== 'registration' || item.phase !== 'pre-check-in' || !item.supplement)
    throw new Error('请检查操作理由和当前赛事阶段')
  if (minutes === undefined && tournamentEntry(item).available) return api.closeSupplement(id, version, reason)
  if (minutes !== undefined && item.supplement.state === 'ready' && item.supplement.vacancies > 0
    && validSupplementMinutes(minutes)) return api.openSupplement(id, version, minutes, reason)
  throw new Error('请检查补录时长和剩余名额')
}
