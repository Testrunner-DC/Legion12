import { optionalLocalStorage, optionalSessionStorage } from '../browserStorage'
import { soloObjective } from './soloChallenges'
import type { ActiveTutorialState, TutorialLessonId } from '../types'

// The public rule projection controls visibility. Only existing scenes have entry points.
const exercises = {
  breach: { title: '进攻主宰', chapter: 0 },
  deploy: { title: '支付士气与登场', chapter: 1 },
  move: { title: '移动军团', chapter: 1 },
  ambush: { title: '选择抵挡时机', chapter: 2 },
  response: { title: '进攻结束后发动反击', chapter: 3 },
  command: { title: '准备与回合流程', chapter: 4 },
} as const satisfies Partial<Record<TutorialLessonId, unknown>>
const concepts = new Map<string, keyof typeof exercises>([
  ['quick-overview', 'breach'], ['quick-prepare', 'command'], ['quick-turn', 'command'],
  ['quick-battle', 'ambush'], ['quick-stack', 'response'],
  ['term-master', 'breach'], ['term-legion', 'move'], ['term-ready-rested', 'breach'],
  ['term-enter', 'deploy'], ['term-stack', 'response'], ['term-support', 'ambush'],
  ['term-resource', 'deploy'],
])

export function ruleExercise(entry: string) {
  const lesson = concepts.get(entry)
  return lesson && exercises[lesson].title
}

export function practiceFrom(query: Record<string, unknown>) {
  const entry = query.entry
  if (typeof entry !== 'string') return null
  const search = typeof query.q === 'string' ? query.q : undefined
  if (query.from === 'solo') {
    const objective = soloObjective(entry)
    if (!objective) return null
    return {
      origin: 'solo' as const, ...(query.mode === 'challenge' && { soloId: objective.id + '.v1' }), lesson: objective.lesson, chapter: exercises[objective.lesson].chapter,
      source: '单人挑战', title: objective.title, label: '返回单人挑战',
      destination: { path: '/battle/challenges', query: { entry, q: search } },
    }
  }
  if (query.from !== 'rules') return null
  const lesson = concepts.get(entry)
  if (!lesson) return null
  const quick = entry.startsWith('quick-')
  const source = quick ? '快速入门' : '术语'
  return {
    origin: 'rules' as const, lesson, ...exercises[lesson], label: '返回' + source, source,
    destination: { path: '/rules', query: { tab: quick ? 'quick-start' : 'terms', entry, q: search } },
  }
}

export type Practice = NonNullable<ReturnType<typeof practiceFrom>>

export function challengeId(practice: Practice | null) {
  return practice?.origin === 'solo' ? practice.soloId : undefined
}

// An acknowledged start is independent of both the calendar and course completion.
// Keep just the first match until the first different match, then only a boolean.
type Repetition = true | string
const recent = new Map<string, Repetition>()
const repetitionKey = (owner: string, lesson: TutorialLessonId) =>
  'l12-tutorial-repeat:v1:' + encodeURIComponent(owner) + ':' + lesson

function readRepetition(key: string): Repetition | null {
  const current = recent.get(key)
  if (current === true) return true
  const saved = optionalLocalStorage.getItem(key)
  if (saved === 'yes') return true
  const first = saved?.startsWith('first:') ? saved.slice(6) : ''
  return current ?? (first || null)
}

export function tutorialRepeated(owner: string, lesson: TutorialLessonId): boolean | null {
  if (!owner) return null
  const entry = readRepetition(repetitionKey(owner, lesson))
  return entry === null ? null : entry === true
}

function noteStart(owner: string, current: ActiveTutorialState) {
  if (!owner || current.accountId !== owner || !current.matchId || !current.roomCode || !current.sessionId
    || current.status !== 'active') return
  const key = repetitionKey(owner, current.lessonId)
  const first = readRepetition(key)
  if (first === true || first === current.matchId) return
  const next = first ? true : current.matchId
  recent.set(key, next)
  optionalLocalStorage.setItem(key, next === true ? 'yes' : 'first:' + next)
}

// Associate a launch only with the server's create acknowledgement. A reconnect can
// rotate the session, but another room, account or replay must not inherit this return.
const practiceKey = 'l12-tutorial-practice:v1'
type PracticeBinding = { practice: Practice; owner: string; room: string; match: string }
let active: PracticeBinding | undefined

// A tab reload loses the component but may resume the same authoritative game.
// Rebuild a known rule entry, never a persisted URL or a completion receipt.
function restorePractice(): PracticeBinding | undefined {
  try {
    const saved = JSON.parse(optionalSessionStorage.getItem(practiceKey) || 'null')
    if (!saved || !saved.owner || !saved.room || !saved.match) return
    const practice = practiceFrom({ from: saved.origin ?? 'rules', entry: saved.entry, q: saved.q })
    if (practice) return { practice, owner: saved.owner, room: saved.room, match: saved.match }
  } catch { /* A damaged hint cannot select a destination. */ }
}
export function practiceCreated(practice: Practice | null, owner: string, expected: TutorialLessonId) {
  return (current: ActiveTutorialState) => {
    if (current.lessonId === expected && (!practice || practice.lesson === expected)) noteStart(owner, current)
    active = current.lessonId === expected && practice && owner && current.accountId === owner && current.lessonId === practice.lesson
      ? { practice, owner, room: current.roomCode, match: current.matchId } : undefined
    if (active) {
      const { entry, q } = active.practice.destination.query
      optionalSessionStorage.setItem(practiceKey, JSON.stringify({ origin: active.practice.origin, owner, room: active.room, match: active.match, entry, q }))
    } else optionalSessionStorage.removeItem(practiceKey)
  }
}
export function currentPractice(current: ActiveTutorialState | null) {
  if (!current) return null
  active ??= restorePractice()
  const source = active && current.accountId === active.owner && current.matchId === active.match
    && current.roomCode === active.room && current.lessonId === active.practice.lesson ? active.practice : null
  // Only the room projection can restore a scored run. A URL or a stored hint cannot upgrade practice.
  if (current.solo) return practiceFrom({ from: 'solo', mode: 'challenge', entry: current.solo.goal,
    q: source?.origin === 'solo' && source.destination.query.entry === current.solo.goal ? source.destination.query.q : undefined })
  return source?.origin === 'solo' && source.soloId
    ? practiceFrom({ from: 'solo', ...source.destination.query }) : source
}
