import type { TutorialLessonId, TrialLessonId } from '../types'

export function isTutorialTrial(lesson: TutorialLessonId | undefined): lesson is TrialLessonId {
  return lesson === 'breach' || lesson === 'ambush' || lesson === 'last-stand'
}

export const tutorialChapters = [
  { title: '只差两击', first: 'breach', card: 'ST01-05', hook: '让对方主宰的血量降到 0 就能获胜。迦具土只剩 2 点血，两张食铁兽能做到吗？' },
  { title: '赶到前排', first: 'deploy', card: 'ST01-05', hook: '刚才的食铁兽已在前排。这次先用士气让它登场，再换一处战场练习移动。' },
  { title: '宫门夜袭', first: 'ambush', card: 'ST01-08', hook: '后排已覆盖「暗度陈仓」。用手牌中的聂隐娘抵挡，还是承受伤害，等进攻结束后再反击？' },
  { title: '伏兵从哪来', first: 'response', card: 'S01-0117', hook: '上次反击战术已准备好。这次用山河社稷图找到聂隐娘，再把「暗度陈仓」覆盖到后排。' },
  { title: '这次由你指挥', first: 'command', card: 'ST01-M1', hook: '从决定先后手、选择天灾和调度手牌开始。观察对手的首回合，再决定怎样派兵。' },
] as const

export interface TutorialHandoffBinding {
  accountId: string; token: string; sessionId: string; connectionGeneration: number
  roomCode: string; matchId: string
}
export interface TutorialHandoffSnapshot {
  accountId: string; token: string; connectedAccountId: string; sessionId: string
  connectionGeneration: number; online: boolean; available: boolean
  roomCode: string | null; matchId: string | null; leaving: boolean; pending: boolean
}

// The next practice may start only after the real roomLeft acknowledgement.
// A route change or an account/connection replacement is not such an acknowledgement.
export function tutorialHandoffDecision(expected: TutorialHandoffBinding, now: TutorialHandoffSnapshot) {
  if (!now.online || !now.available || now.accountId !== expected.accountId
    || now.connectedAccountId !== expected.accountId || now.token !== expected.token
    || now.sessionId !== expected.sessionId || now.connectionGeneration !== expected.connectionGeneration)
    return 'cancelled' as const
  if ((now.roomCode && now.roomCode !== expected.roomCode) || (now.matchId && now.matchId !== expected.matchId))
    return 'cancelled' as const
  return !now.roomCode && !now.matchId && !now.leaving && !now.pending ? 'ready' as const : 'waiting' as const
}
