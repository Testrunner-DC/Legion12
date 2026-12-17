import type { Card, GameState, Phase } from '../types'
import type { RecordedCommand } from '../replayModel'

const phases: Record<Phase, string> = {
  Initiative: '先后手', DisasterPreparation: '天灾准备', Mulligan: '调度', Disaster: '触发天灾',
  Reset: '重置阶段', Draw: '抽牌阶段', Morale: '士气阶段', Main: '主要阶段',
  End: '结束阶段', Defense: '进攻结算', GameOver: '对局结束',
}
export function feedbackScene(game: GameState, step?: number,
  rounds: ReadonlyArray<{ round: number; step: number; activePlayer: number }> = []) {
  const events = (game.recentEvents ?? []).filter(e => Number.isSafeInteger(e.sequence) && e.sequence > 0).slice(-80)
  const cards = new Map<string, { key: string; label: string; effect: string }>()
  function add(c: Card | null | undefined) {
    if (!c || c.hidden || !c.cardId || c.cardId === 'hidden-card') return
    const key = c.instanceId || c.cardId
    if (!cards.has(key)) cards.set(key, { key, label: c.name + ' · ' + c.cardId, effect: c.effectText?.slice(0, 600) ?? '' })
  }
  for (const e of events) for (const c of e.cards ?? []) add(c)
  for (const p of game.players) {
    for (const c of p.field.flat()) add(c)
    if (p.master?.masterId) {
      const key = 'master-' + p.playerIndex
      cards.set(key, { key, label: p.master.masterName + ' · ' + p.master.masterId, effect: p.master.effectText?.slice(0, 600) ?? '' })
    }
    if (p.factionEffect?.cardId) {
      const key = 'faction-' + p.playerIndex
      cards.set(key, { key, label: p.factionEffect.name + ' · ' + p.factionEffect.cardId, effect: p.factionEffect.effectText?.slice(0, 600) ?? '' })
    }
  }
  for (const c of game.revealedDisasters ?? []) add(c)
  return { matchId: game.matchId, roomCode: game.roomCode, revision: game.revision, step,
    when: (game.round ? '第 ' + game.round + ' 回合 · ' : '') + phases[game.phase],
    starts: rounds.filter(r => step != null && r.step <= step).map(r => ({
      step: r.step + 1, label: '第 ' + r.round + ' 回合 · ' + (r.activePlayer === game.you ? '我方' : '对方') + '回合开始',
    })),
    events: events.map(e => ({ seq: e.sequence, label: (e.text || e.type).slice(0, 120) })).reverse(),
    cards: [...cards.values()] }
}
export type FeedbackScene = ReturnType<typeof feedbackScene>
export function sceneNote(scene: FeedbackScene | null, seq: number, keys: string[], roundStart = 0) {
  if (!scene) return ''
  const start = scene.starts.find(r => r.step === roundStart)
  if (start) return '【定位 · 步骤 ' + start.step + '】' + start.label
  const event = scene.events.find(e => e.seq === seq)
  const target = event ? '事件 ' + event.seq : scene.step != null ? '步骤 ' + (scene.step + 1) : '修订 ' + scene.revision
  return ['【定位 · ' + target + '】' + scene.when + (event ? '（反馈时）' : ''),
    event?.label, ...scene.cards.filter(c => keys.includes(c.key)).map(c => c.label + (c.effect ? '　' + c.effect : ''))]
    .filter(Boolean).join('\n')
}
export function locationQuery(description: string) {
  const hit = /^【定位 · (步骤|事件|修订) ([1-9]\d{0,9})】/.exec(description)
  return hit ? { locate: hit[1] === '事件' ? 'event' : hit[1] === '步骤' ? 'step' : 'revision', at: hit[2]! } : null
}
export function locateFrame(command: RecordedCommand, mode: string, at: number) {
  if (mode === 'revision') return command.revision === at && command.accepted
  const events = command.state?.Events ?? command.state?.events
  return mode === 'event' && Array.isArray(events) && events.some(e => (e?.Sequence ?? e?.sequence) === at)
}
