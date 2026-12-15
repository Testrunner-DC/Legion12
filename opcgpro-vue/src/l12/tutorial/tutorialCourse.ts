import type { TutorialLessonId, TrialLessonId } from '../types'

export function isTutorialTrial(lesson: TutorialLessonId | undefined): lesson is TrialLessonId {
  return lesson === 'breach' || lesson === 'ambush' || lesson === 'last-stand'
}

export const tutorialChapters = [
  { title: '只差两击', first: 'breach', card: 'ST01-05', hook: '迦具土只剩 2 点血。两张食铁兽，能在这回合结束战斗吗？' },
  { title: '赶到前排', first: 'deploy', card: 'ST01-05', hook: '先让食铁兽登场。下一次练习换了战场，你还得让它赶到前排。' },
  { title: '宫门夜袭', first: 'ambush', card: 'ST01-08', hook: '野猪王直奔宫门。要派聂隐娘抵挡，还是等它冲过来再反击？' },
  { title: '伏兵从哪来', first: 'response', card: 'S01-0117', hook: '聂隐娘还在牌库里。借山河社稷图找到她，再埋下伏兵。' },
  { title: '这次由你指挥', first: 'command', card: 'ST01-M1', hook: '从决定先后手开始。看完对手的行动，再决定怎么派兵。' },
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
