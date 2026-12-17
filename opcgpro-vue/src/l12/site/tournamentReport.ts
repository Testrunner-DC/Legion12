import type { AwardList, PublicTournamentDetail } from '../platform'
import type { SavedL12Deck } from '../decks'
import { tournamentResultText } from '../tournamentLabels'

export function awardCopy(list: AwardList, rank: number): SavedL12Deck {
  return { name: '赛事第' + rank + '名 · 练习副本', updatedAt: '', masterId: list.masterId,
    cardIds: [...list.cardIds], moraleIds: [...list.moraleIds], specialIds: [...list.specialIds] }
}
export function tournamentReport(data: PublicTournamentDetail) {
  if (data.status !== 'completed' || data.registrationVisibility !== 'public') return null
  const places = data.participants.flatMap(p => {
    const f = p.finish
    if (!f?.finalRank || !['final', 'swiss'].includes(f.stage) || f.exit || f.finalRank > 3 || f.finalRank < 1) return []
    const label = f.stage === 'swiss' ? '瑞士第 ' + f.finalRank + ' 名' : f.finalRank === 1 ? '冠军' : '亚军'
    return [{ rank: f.finalRank, label, name: p.name,
      list: ['after','always'].includes(data.rules.deckVisibility) ? p.awardList : undefined }]
  }).sort((a,b) => a.rank - b.rank)
  const bracket = data.rounds.filter(r => r.stage === 'elimination' && r.status === 'completed')
    .map(r => ({ number: r.number, matches: r.matches.filter(m => m.status === 'completed' && m.result)
      .map(m => {
        const winner = m.result === 'player-a' ? m.playerAName : m.result === 'player-b' ? m.playerBName : undefined
        const pairing = (m.playerAName || '待定') + (m.playerBName ? ' 对 ' + m.playerBName : '')
        return pairing + ' · ' + (winner ? winner + ' 获胜' : tournamentResultText(m.result))
      }) }))
  const text = ['《' + data.name + '》赛事战报', ...places.map(p => p.label + '　' + p.name),
    ...bracket.flatMap(r => ['淘汰赛 · 第 ' + r.number + ' 轮', ...r.matches]),
    '公开获奖牌库 ' + places.filter(p => p.list).length + ' 副'].join('\n')
  const usage = data.masterUsage ?? []
  const total = usage.reduce((sum, row) => sum + row.players, 0)
  const masters = usage.map(row => ({ ...row, rate: total ? (row.players * 100 / total).toFixed(1) + '%' : '—' }))
  return { places, bracket, text, masters, total }
}
