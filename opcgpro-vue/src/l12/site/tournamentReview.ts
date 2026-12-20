import type { AwardList, PublicTournamentDetail, TournamentFinish } from '../platform'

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

export type Deal = { hand: string[]; library: string[]; relic?: string; exchanged: boolean }
function shuffle(cards: string[], random: () => number) {
  for (let i = cards.length - 1; i > 0; i--) {
    const j = Math.floor(random() * (i + 1))
    const swap = cards[i]!
    cards[i] = cards[j]!
    cards[j] = swap
  }
  return cards
}
export function draw(list: AwardList, ring: boolean, hammer: boolean, random = Math.random): Deal {
  const library = [...list.cardIds]
  const take = (id: string) => {
    const index = library.indexOf(id)
    return index < 0 ? undefined : library.splice(index,1)[0]
  }
  const relic = ring ? take('S02-0305') : undefined
  const fixed = hammer && list.masterId === 'S02-03M1' ? take('S02-0301') : undefined
  const hand = fixed ? [fixed] : []
  const need = (relic ? 4 : 6) - hand.length
  if (library.length < need) throw Error('可抽取的卡牌数量不足')
  hand.push(...shuffle(library,random).splice(0,need))
  return { library, hand, relic, exchanged:false }
}
export function exchange(deal: Deal, indexes: number[], random = Math.random): Deal {
  const chosen = new Set(indexes)
  if (deal.exchanged || indexes.length !== chosen.size ||
    indexes.some(i => !Number.isInteger(i) || i < 0 || i >= deal.hand.length)) throw Error('调度选择无效')
  const library = [...deal.library, ...deal.hand.filter((_, i) => chosen.has(i))]
  const hand = [...deal.hand.filter((_, i) => !chosen.has(i)), ...library.splice(0,chosen.size)]
  return { ...deal, hand, library:shuffle(library,random), exchanged:true }
}
export function standardOpening(rules: string) {
  return ['现行规则','标准模式','标准规则','标准'].includes(rules.trim())
}
