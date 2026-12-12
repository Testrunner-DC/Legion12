import type { TournamentFinish } from '@/l12/platform'

const stages: Record<number, string> = { 2: '决赛', 4: '四强', 8: '八强', 16: '十六强', 32: '三十二强' }

export function swissPlace(finish: TournamentFinish) {
  if (!finish.swissRank) return ''
  return finish.swissRound
    ? `瑞士第 ${finish.swissRound} 轮暂列第 ${finish.swissRank} 名`
    : `瑞士第 ${finish.swissRank} 名`
}

export function finishPlace(finish: TournamentFinish) {
  const { stage, round, fieldSize, finalRank, exit } = finish
  const reached = fieldSize ? stages[fieldSize] || `${fieldSize} 强` : round ? `第 ${round} 轮` : ''
  if (stage === 'final' && finalRank === 1) return '冠军'
  if (stage === 'final' && finalRank === 2) return '亚军'
  if (stage === 'eliminated') return `止步${reached}`
  if (stage === 'not-qualified') return '未晋级淘汰赛'
  if (stage === 'unknown') return '赛果资料不足'
  if (stage === 'swiss' && finalRank) return '最终排名'
  if (stage === 'pending') {
    if (exit) return reached ? `进入${reached}` : ''
    return reached ? `${reached} · 名次待定` : '名次待定'
  }
  return ''
}

export function finishExit(finish: TournamentFinish) {
  return finish.exit === 'removed' ? '已移除' : finish.exit === 'dropped' ? '已退赛' : ''
}

export function careerFinish(finish: TournamentFinish) {
  const result = finish.stage === 'swiss' && finish.finalRank
    ? `瑞士最终第 ${finish.finalRank} 名`
    : [swissPlace(finish), finishPlace(finish)].filter(Boolean).join(' · ')
  return [result, finishExit(finish)].filter(Boolean).join(' · ')
}
