import type { PublicTournamentDetail, TournamentFinish } from '../platform'

export const localTime = (at?: string | null) => at && Number.isFinite(Date.parse(at))
  ? new Date(at).toLocaleString('zh-CN', { month:'numeric', day:'numeric', year:'numeric', hour:'2-digit', minute:'2-digit', hour12:false, timeZoneName:'shortOffset' })
  : '时间待定'

export function rankText(f?: TournamentFinish) {
  if (f?.exit) return f.exit === 'removed' ? '已退出' : '退赛'
  if (f?.finalRank && ['final', 'swiss'].includes(f.stage)) return '第 ' + f.finalRank + ' 名'
  if (f?.stage === 'eliminated') return f.round ? '第 ' + f.round + ' 轮止步' : '已淘汰'
  if (f?.stage === 'not-qualified') return '未晋级'
  return '名次未定'
}
export function share(part: number, total: number) {
  return total > 0 ? part + '/' + total + ' · ' + +(100 * part / total).toFixed(1) + '%' : '无数据'
}

export type Participant = PublicTournamentDetail['participants'][number]
export function awardFor(data: PublicTournamentDetail, p: Participant) {
  const f = p.finish
  if (data.status !== 'completed' || data.registrationVisibility !== 'public'
    || !['after', 'always'].includes(data.rules.deckVisibility)
    || !data.participants.includes(p) || !f || f.exit || !['final','swiss'].includes(f.stage)
    || ![1,2,3].includes(f.finalRank ?? 0) || !p.awardList?.cardIds.length) return
  return p.awardList
}

// Disjoint pools. Count a card once per published list even if the list contains several copies.
export function coverage(total: number, top: number, rows: { advanced: boolean; cards?: string[] }[], id: string) {
  const known = rows.filter(x => x.cards)
  const advanced = known.filter(x => x.advanced)
  const copies = known.filter(x => x.cards!.includes(id))
  const hits = copies.filter(x => x.advanced).length
  return {
    overall: share(known.length, total), cut: share(advanced.length, top),
    other: share(copies.length - hits, known.length - advanced.length),
    conversion: share(hits, copies.length), presence: share(hits, advanced.length),
    range: top > 0 && top >= advanced.length ? [hits, hits + top - advanced.length, top] : null,
  }
}
export function summary(data: PublicTournamentDetail) {
  const people = data.participants.filter(p => p.status !== 'waitlisted' && p.status !== 'removed')
  const played = data.rounds.flatMap(r => r.matches).filter(m => m.status === 'completed'
    && ['player-a','player-b','draw'].includes(m.result ?? '')).length
  const published = people.filter(p => awardFor(data,p)).length
  const usage = data.masterUsage ?? []
  const cut = usage.reduce((n, x) => n + x.advanced, 0)
  return { players: people.length, played, published, cut }
}

// Pick a decorative scene by public event code only. Participant decks never seed it.
export function eventScene(code: string) {
  let scene = 0
  for (const char of code || '') scene = (scene * 31 + char.charCodeAt(0)) % 6
  return scene
}
