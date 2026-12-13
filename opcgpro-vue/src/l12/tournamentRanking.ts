import { platformRequest, type PublicTournamentStanding, type TournamentStanding } from './platform'

type Values = { opponentRate: string; opponentsOpponentRate: string; lossSquares: number }
type Official = 'opponent-rate' | 'second-rate' | 'loss-squares' | 'draw-order' | 'wins' | 'opponent-sum' | 'second-sum' | 'direct' | 'seed' | 'fixed' | 'multi' | 'review'
type Trial = 'wins' | 'opponent-rate' | 'second-rate' | 'direct' | 'loss-squares' | 'draw-order'
  | 'unseated' | 'review' | 'pending' | 'legacy' | 'unresolved'
export type Standing = PublicTournamentStanding | TournamentStanding
export type Comparison = {
  roundNumber: number; finalSwiss: boolean; officialRates?: boolean
  first: PublicTournamentStanding; second: PublicTournamentStanding; officialBasis: Official
  trial: { basis: Trial; higherRank?: number | null; direct?: 'earlier' | 'multi' | 'decided' | 'none' | 'draw' | 'not-played'
    groupSize?: number; first?: Values | null; second?: Values | null }
}

export const displayName = (s: Standing) => 'username' in s ? s.username : s.name

function sameSnapshot(a: PublicTournamentStanding, b: Standing) {
  return a.rank === b.rank && a.roundNumber === b.roundNumber && a.name === displayName(b)
    && a.wins === b.wins && a.losses === b.losses && a.draws === b.draws && a.byes === b.byes
    && a.opponentScore === b.opponentScore && a.opponentsOpponentScore === b.opponentsOpponentScore
}

export async function compareRankings(code: string, anonymous: boolean, a: Standing, b: Standing, signal: AbortSignal) {
  const root = anonymous ? '/api/public/tournaments/code/' : '/api/tournaments/code/'
  const args = new URLSearchParams({ round: String(a.roundNumber), first: String(a.rank), second: String(b.rank) })
  const data = await platformRequest<Comparison>(root + encodeURIComponent(code) + '/rank-comparison?' + args,
    { signal, cache: 'no-store' })
  if (data.roundNumber !== a.roundNumber || !sameSnapshot(data.first, a) || !sameSnapshot(data.second, b))
    throw new Error('排名已变化')
  return data
}

export const officialBasis: Record<Official, string> = {
  'opponent-rate': '对手平均胜率较高', 'second-rate': '对手的对手平均胜率较高',
  'loss-squares': '负场轮次平方和较大', 'draw-order': '赛前固定的抽签顺序',
  wins: '胜场较多', 'opponent-sum': '对手胜场和较高', 'second-sum': '对手的对手胜场和较高',
  direct: '最近直接交锋获胜', seed: '赛事种子号较小', fixed: '系统固定的同分顺序',
  multi: '前三项相同的选手超过两人，单场交锋不足以解释整组顺序。保留已公布的名次。',
  review: '赛果尚待核实，暂不判断决定名次的指标。',
}

export const metrics = [
  ['wins', '胜场'], ['opponent-rate', '对手平均胜率'], ['second-rate', '对手的对手平均胜率'],
  ['direct', '直接交锋'], ['loss-squares', '负场轮次平方和'], ['draw-order', '赛前随机种子'],
] as const

export const unavailable = {
  review: '交手或赛果记录不足，暂不能试算。', unseated: '所选名次缺少实际参赛记录，暂不能试算。',
  pending: '瑞士轮尚未结束，暂不展示抽签顺序。', legacy: '本场没有保存赛前随机种子，无法继续区分。',
  unresolved: '无法核实抽签顺序，需要主办者复核。',
}

export function directReason(t: Comparison['trial']) {
  switch (t.direct) {
    case 'multi': return `前三项有 ${t.groupSize} 人同分，整组跳过直接交锋。`
    case 'none': return '两人未交手，跳过直接交锋。'
    case 'not-played': return '双方没有实际对局，跳过直接交锋。'
    case 'draw': return '双方战平，跳过直接交锋。'
    case 'decided': return '前三项仅这两人相同，直接交锋胜者在前。'
    default: return '前三项已分出高低，无需比较直接交锋。'
  }
}
