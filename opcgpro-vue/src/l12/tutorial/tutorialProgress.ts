import type { ActiveTutorialState, TutorialLessonId } from '../types'

export const TUTORIAL_PROGRESS_VERSION = 1 as const
export const tutorialLessonIds = ['deploy', 'move', 'combat', 'response', 'preparation', 'finale'] as const satisfies readonly TutorialLessonId[]

type StoredCompletion = { matchId: string; completedAt: string }
type StoredTutorialProgress = {
  version: typeof TUTORIAL_PROGRESS_VERSION
  completed: Partial<Record<TutorialLessonId, StoredCompletion>>
}
type TutorialProgressStorage = Pick<Storage, 'getItem' | 'setItem'>

export interface TutorialCompletionBinding {
  accountId: string
  sessionId: string
  connectionGeneration: number
  matchId: string
}

function isLessonId(value: unknown): value is TutorialLessonId {
  return tutorialLessonIds.some(id => id === value)
}

export function tutorialProgressStorageKey(accountId: string) {
  return `l12-tutorial-progress:v1:account:${encodeURIComponent(accountId)}`
}

function emptyProgress(): StoredTutorialProgress {
  return { version: TUTORIAL_PROGRESS_VERSION, completed: {} }
}

function browserStorage(): Storage | null {
  try { return window.localStorage }
  catch { return null }
}

function readProgress(accountId: string, storage: TutorialProgressStorage): StoredTutorialProgress | null {
  if (!accountId) return emptyProgress()
  try {
    const parsed = JSON.parse(storage.getItem(tutorialProgressStorageKey(accountId)) || 'null') as Partial<StoredTutorialProgress> | null
    if (!parsed || parsed.version !== TUTORIAL_PROGRESS_VERSION || !parsed.completed
      || typeof parsed.completed !== 'object' || Array.isArray(parsed.completed)) return emptyProgress()
    const completed: StoredTutorialProgress['completed'] = {}
    for (const [lessonId, value] of Object.entries(parsed.completed)) {
      if (!isLessonId(lessonId) || !value || typeof value !== 'object' || Array.isArray(value)) continue
      const record = value as Partial<StoredCompletion>
      if (typeof record.matchId !== 'string' || !record.matchId
        || typeof record.completedAt !== 'string' || !record.completedAt) continue
      completed[lessonId] = { matchId: record.matchId, completedAt: record.completedAt }
    }
    return { version: TUTORIAL_PROGRESS_VERSION, completed }
  } catch { return null }
}

export function loadTutorialProgress(accountId: string, storage?: TutorialProgressStorage) {
  try {
    const selected = storage ?? browserStorage()
    const progress = selected ? readProgress(accountId, selected) : null
    return progress ? Object.keys(progress.completed).filter(isLessonId) : []
  }
  catch { return [] as TutorialLessonId[] }
}

export function recordTutorialCompletion(projection: ActiveTutorialState,
  binding: TutorialCompletionBinding, storage?: TutorialProgressStorage,
  completedAt = new Date().toISOString()) {
  if (!binding.accountId || projection.version !== TUTORIAL_PROGRESS_VERSION
    || projection.status !== 'completed' || !isLessonId(projection.lessonId)
    || projection.accountId !== binding.accountId || projection.sessionId !== binding.sessionId
    || projection.connectionGeneration !== binding.connectionGeneration
    || !binding.matchId || projection.matchId !== binding.matchId) return false
  try {
    const selected = storage ?? browserStorage()
    if (!selected) return false
    const progress = readProgress(binding.accountId, selected)
    if (!progress) return false
    const current = progress.completed[projection.lessonId]
    if (current?.matchId === projection.matchId) return true
    progress.completed[projection.lessonId] = { matchId: projection.matchId, completedAt }
    selected.setItem(tutorialProgressStorageKey(binding.accountId), JSON.stringify(progress))
    return true
  } catch { return false }
}

// Reminder choices never advance a lesson or get overwritten by progress retries.
type ReminderStorage = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>
const reminderFallback = new Map<string, boolean>()
const reminderKey = (accountId: string) => 'l12-tutorial-dismissed:v1:account:' + encodeURIComponent(accountId)

export function tutorialDismissed(accountId: string, storage: ReminderStorage | null = browserStorage()) {
  if (!accountId) return false
  const fallback = reminderFallback.get(accountId)
  if (fallback != null) return fallback
  try { return storage?.getItem(reminderKey(accountId)) === '1' }
  catch { return false }
}

export function setTutorialDismissed(accountId: string, dismissed: boolean, storage: ReminderStorage | null = browserStorage()) {
  if (!accountId) return
  const key = reminderKey(accountId)
  if (storage) {
    try {
      if (dismissed) storage.setItem(key, '1')
      else storage.removeItem(key)
      reminderFallback.delete(accountId)
      return
    } catch { /* Keep this session usable even when the browser denies writes. */ }
  }
  reminderFallback.set(accountId, dismissed)
  if (reminderFallback.size > 16) reminderFallback.delete(reminderFallback.keys().next().value!)
}

// A single frontier also records the two mid-chapter checkpoints. Keep the same
// per-account key so an upgrade never leaves a second course summary behind.
export const tutorialSceneSequence: readonly TutorialLessonId[] =
  ['breach', 'deploy', 'move', 'ambush', 'last-stand', 'response', 'command']
export function nextTutorialScene(scene: TutorialLessonId): TutorialLessonId | null {
  const index = tutorialSceneSequence.indexOf(scene)
  return index < 0 ? null : tutorialSceneSequence[index + 1] ?? null
}
export interface GuidedTutorialProgress { version: 3; done: number }
export function guidedTutorialStorageKey(accountId: string) {
  return `l12-tutorial-course:v2:account:${encodeURIComponent(accountId)}`
}
const emptyGuidedProgress = (): GuidedTutorialProgress => ({ version: 3, done: 0 })
const guidedMemory = new Map<string, { progress: GuidedTutorialProgress; unsaved: boolean; pendingReset: boolean }>()
const copyGuidedProgress = (progress: GuidedTutorialProgress) => ({ ...progress })
function rememberGuidedProgress(accountId: string, progress: GuidedTutorialProgress, unsaved: boolean, pendingReset = false) {
  guidedMemory.delete(accountId)
  guidedMemory.set(accountId, { progress: copyGuidedProgress(progress), unsaved, pendingReset })
  if (guidedMemory.size > 16) guidedMemory.delete(guidedMemory.keys().next().value!)
}
function mergeGuidedProgress(left: GuidedTutorialProgress, right: GuidedTutorialProgress): GuidedTutorialProgress {
  return { version: 3, done: Math.max(left.done, right.done) }
}
function readGuidedProgress(accountId: string, storage: TutorialProgressStorage): GuidedTutorialProgress | null {
  let raw: string | null
  try { raw = storage.getItem(guidedTutorialStorageKey(accountId)) } catch { return null }
  try {
    const saved = JSON.parse(raw || 'null')
    if (saved?.version === 3 && Number.isInteger(saved.done) && saved.done >= 0 && saved.done <= tutorialSceneSequence.length)
      return { version: 3, done: saved.done }
  } catch { /* Malformed local text cannot certify a completed lesson. */ }
  return emptyGuidedProgress()
}
export function loadGuidedTutorialProgress(accountId: string, storage?: TutorialProgressStorage): GuidedTutorialProgress {
  if (!accountId) return emptyGuidedProgress()
  const memory = guidedMemory.get(accountId)
  try {
    const selected = storage ?? browserStorage()
    const progress = selected && readGuidedProgress(accountId, selected)
    if (memory?.pendingReset) return copyGuidedProgress(memory.progress)
    if (progress) {
      const merged = memory?.unsaved ? mergeGuidedProgress(progress, memory.progress) : progress
      const unsaved = Boolean(memory?.unsaved && progress.done < memory.progress.done)
      rememberGuidedProgress(accountId, merged, unsaved)
      return copyGuidedProgress(merged)
    }
    return copyGuidedProgress(memory?.progress || emptyGuidedProgress())
  } catch { return copyGuidedProgress(memory?.progress || emptyGuidedProgress()) }
}
export function guidedTutorialPersistenceState(accountId: string, storage?: TutorialProgressStorage) {
  if (!accountId) return { unsaved: false }
  loadGuidedTutorialProgress(accountId, storage)
  return { unsaved: guidedMemory.get(accountId)?.unsaved === true }
}
export function retryGuidedTutorialProgress(accountId: string, storage?: TutorialProgressStorage) {
  if (!accountId) return false
  const memory = guidedMemory.get(accountId)
  if (!memory?.unsaved) return true
  try {
    const selected = storage ?? browserStorage()
    const readable = selected ? readGuidedProgress(accountId, selected) : null
    if (!selected || !readable) return false
    const progress = memory.pendingReset ? copyGuidedProgress(memory.progress)
      : mergeGuidedProgress(readable, memory.progress)
    selected.setItem(guidedTutorialStorageKey(accountId), JSON.stringify(progress))
    rememberGuidedProgress(accountId, progress, false)
    return true
  } catch { return false }
}
function writeGuidedProgress(accountId: string, change: (progress: GuidedTutorialProgress) => boolean,
  storage?: TutorialProgressStorage) {
  try {
    const selected = storage ?? browserStorage()
    if (!accountId) return false
    const readable = selected ? readGuidedProgress(accountId, selected) : null
    const memory = guidedMemory.get(accountId)
    const pendingReset = memory?.pendingReset === true
    const progress = pendingReset && memory
      ? copyGuidedProgress(memory.progress)
      : readable ? mergeGuidedProgress(readable, memory?.progress || emptyGuidedProgress())
        : copyGuidedProgress(memory?.progress || emptyGuidedProgress())
    if (!change(progress)) return false
    rememberGuidedProgress(accountId, progress, true, pendingReset)
    // An inaccessible existing key is not overwritten. The current course may
    // continue in bounded account-local memory, with false reporting unsaved state.
    if (!selected || !readable) return false
    selected.setItem(guidedTutorialStorageKey(accountId), JSON.stringify(progress))
    rememberGuidedProgress(accountId, progress, false)
    return true
  } catch { return false }
}
export function restartGuidedTutorial(accountId: string, storage?: TutorialProgressStorage) {
  if (!accountId) return false
  const reset = emptyGuidedProgress()
  // Remember the explicit reset before touching storage. If storage is denied,
  // a later read in this session must not resurrect its older course value.
  rememberGuidedProgress(accountId, reset, true, true)
  try {
    const selected = storage ?? browserStorage()
    const readable = selected ? readGuidedProgress(accountId, selected) : null
    if (!selected || !readable) return false
    selected.setItem(guidedTutorialStorageKey(accountId), JSON.stringify(reset))
    rememberGuidedProgress(accountId, reset, false)
    return true
  } catch { return false }
}
export function recordGuidedSceneReview(projection: ActiveTutorialState,
  binding: TutorialCompletionBinding, storage?: TutorialProgressStorage) {
  const index = tutorialSceneSequence.indexOf(projection.lessonId)
  const supported = projection.lessonId === 'response'
    ? projection.version === 2 && projection.recipeId === 'public-response-v1'
    : projection.version === 1
  if (index < 0 || !binding.accountId || !binding.sessionId || !binding.matchId || !projection.roomCode
    || !supported || projection.status !== 'completed' || projection.stepId !== 'completed'
    || projection.accountId !== binding.accountId || projection.sessionId !== binding.sessionId
    || projection.connectionGeneration !== binding.connectionGeneration || projection.matchId !== binding.matchId) return false
  const existing = loadGuidedTutorialProgress(binding.accountId, storage)
  if (existing.done > index) return !guidedMemory.get(binding.accountId)?.unsaved
  if (existing.done !== index) return false
  return writeGuidedProgress(binding.accountId, progress => {
    if (progress.done !== index) return false
    progress.done++
    return true
  }, storage)
}
