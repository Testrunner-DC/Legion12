// 只发送固定数字桶。采样不持有请求、卡牌或身份，不改变输入锁。
export const CLIENT_PERF_ENDPOINT = '/api/perf/client'
export const CLIENT_PERF_SAMPLE_DENOMINATOR = 10
export const CLIENT_PERF_SESSION_CAP = 200
export const CLIENT_PERF_MAX_BODY_BYTES = 512
export const CLIENT_PERF_FLUSH_MS = 30_000
export const CLIENT_PERF_LONG_FRAME_MS = 50

type Aggregates = {
  messages: number
  parseTotalMs: number
  parseMaxMs: number
  handlerTotalMs: number
  handlerMaxMs: number
  bytesMax: number
  longFrames: number
  frameMaxMs: number
  pendingCount: number
  pendingTotalMs: number
  pendingMaxMs: number
  readyMs: number
}

const emptyAggregates = (): Aggregates => ({
  messages: 0, parseTotalMs: 0, parseMaxMs: 0, handlerTotalMs: 0, handlerMaxMs: 0, bytesMax: 0,
  longFrames: 0, frameMaxMs: 0, pendingCount: 0, pendingTotalMs: 0, pendingMaxMs: 0, readyMs: 0,
})

let aggregates = emptyAggregates()
let sentBatches = 0
let enabled = false
let started = false
// 顺序与 L12ExperienceMetrics 一致。最后一个桶包含所有超过 5 秒的值。
const limits = [16, 50, 100, 250, 350, 500, 1000, 1500, 3000, 5000]
const blank = () => Array.from({ length: 7 }, () => Array<number>(limits.length + 1).fill(0))
let stages = blank()
const results = ['accepted', 'rejected', 'cancelled', 'timeout', 'reconnect'] as const
type Result = typeof results[number]
let outcomes = results.map(() => 0)
let hidden = 0
let resumed = 0
let lost = 0
let resumeFrame = false
let input: Event | undefined
let action: { sent: number, input?: number, feedback?: number, received?: number, handled?: number, visible?: number } | undefined
let boardBusy: (() => boolean) | undefined

// 只在自己的可交互棋盘上观察自由操作门，回放和观战不提供该信号。
export const observeBoardBusy = (read: () => boolean) => {
  boardBusy = read
  return () => { if (boardBusy === read) boardBusy = undefined }
}

const record = (stage: number, ms: number) => {
  const index = limits.findIndex(limit => ms <= limit)
  stages[stage][index < 0 ? limits.length : index]++
}
let lastFrameAt = 0
let lastFlushAt = 0
let frameHandle: number | undefined
let sessionStart = 0

const now = () => (typeof performance !== 'undefined' ? performance.now() : Date.now())

const readFlag = (storage: 'localStorage' | 'sessionStorage', key: string): string | null => {
  try {
    return typeof globalThis[storage] === 'undefined' ? null : globalThis[storage].getItem(key)
  } catch {
    return null
  }
}

const writeFlag = (storage: 'localStorage' | 'sessionStorage', key: string, value: string) => {
  try {
    if (typeof globalThis[storage] !== 'undefined') globalThis[storage].setItem(key, value)
  } catch {
    // 开关写不进去就当作未抽中，静默放弃。
  }
}

export const clientPerfDisabled = () =>
  readFlag('localStorage', 'l12-perf-off') === '1' || String(import.meta.env?.VITE_L12_PERF ?? '') === 'off'

const shouldSampleSession = () => {
  const existing = readFlag('sessionStorage', 'l12-perf-sample')
  if (existing === '1') return true
  if (existing === '0') return false
  const sampled = Math.random() < 1 / CLIENT_PERF_SAMPLE_DENOMINATOR
  writeFlag('sessionStorage', 'l12-perf-sample', sampled ? '1' : '0')
  return sampled
}

const serialize = (): string | null => {
  if (!aggregates.messages && !aggregates.longFrames && !aggregates.readyMs && !hidden && !resumed
    && !outcomes.some(Boolean) && !stages.some(row => row.some(Boolean)) && !lost) return null
  const round = (value: number) => Math.round(value * 10) / 10
  const payload = {
    v: 2, stages, outcomes, visibility: [hidden, resumed], lost,
    msg: aggregates.messages,
    parse: [round(aggregates.parseTotalMs), round(aggregates.parseMaxMs)],
    handler: [round(aggregates.handlerTotalMs), round(aggregates.handlerMaxMs)],
    bytes: aggregates.bytesMax,
    long: aggregates.longFrames,
    frameMax: round(aggregates.frameMaxMs),
    pending: [aggregates.pendingCount, round(aggregates.pendingTotalMs), round(aggregates.pendingMaxMs)],
    ready: round(aggregates.readyMs),
    elapsed: Math.round(now() - sessionStart),
  }
  const body = JSON.stringify(payload)
  if (new TextEncoder().encode(body).length <= CLIENT_PERF_MAX_BODY_BYTES) return body
  // 异常密集的批次不截断为成功样本，显式标记丢批，允许下一批恢复。
  return JSON.stringify({ v: 2, lost: Math.min(1_000_000, lost + 1) })
}

const stopClientPerf = () => {
  enabled = false
  action = undefined
  input = undefined
  for (const type of events) window.removeEventListener(type, capture, true)
  window.removeEventListener('pagehide', hide)
  document.removeEventListener('visibilitychange', visibility)
  if (frameHandle !== undefined && typeof cancelAnimationFrame === 'function') cancelAnimationFrame(frameHandle)
  frameHandle = undefined
}

export const flushClientPerf = () => {
  if (!enabled || sentBatches >= CLIENT_PERF_SESSION_CAP) return
  try {
    const body = serialize()
    if (!body) return
    if (typeof navigator !== 'undefined' && typeof navigator.sendBeacon === 'function') {
      if (!navigator.sendBeacon(CLIENT_PERF_ENDPOINT, new Blob([body], { type: 'application/json' }))) return
    } else {
      return
    }
    sentBatches += 1
    writeFlag('sessionStorage', 'l12-perf-batches', String(sentBatches))
  } catch {
    return
  }
  aggregates = emptyAggregates()
  outcomes = results.map(() => 0)
  stages = blank()
  hidden = resumed = lost = 0
  lastFlushAt = now()
  if (sentBatches >= CLIENT_PERF_SESSION_CAP) stopClientPerf()
}

const maybeFlushClientPerf = () => {
  if (!enabled || sentBatches >= CLIENT_PERF_SESSION_CAP) return
  if (now() - lastFlushAt >= CLIENT_PERF_FLUSH_MS) flushClientPerf()
}

export const noteClientMessageParsed = (parseMs: number) => {
  if (!enabled) return
  aggregates.parseTotalMs += parseMs
  aggregates.parseMaxMs = Math.max(aggregates.parseMaxMs, parseMs)
}

export const noteClientMessageHandled = (startedAt: number, bytes: number) => {
  if (!enabled) return
  const end = now()
  const total = end - startedAt
  if (action?.received === startedAt && action.handled === undefined) {
    action.handled = end
    record(3, total)
  }
  aggregates.messages += 1
  aggregates.handlerTotalMs += total
  aggregates.handlerMaxMs = Math.max(aggregates.handlerMaxMs, total)
  aggregates.bytesMax = Math.max(aggregates.bytesMax, bytes)
  maybeFlushClientPerf()
}

const events = ['click', 'pointerup', 'keydown', 'touchend', 'drop']
const capture = (event: Event) => { input = event }

export const notePendingLockStart = () => {
  if (!enabled || document.hidden) return
  if (action) {
    if (action.received === undefined) notePendingLockEnd('cancelled')
    else lost++ // 前一个操作未观察到恢复帧
  }
  const sent = now()
  const stamp = input && input.eventPhase !== 0 ? input.timeStamp : undefined
  action = { sent, input: stamp !== undefined && stamp >= 0 && stamp <= sent ? stamp : undefined }
  input = undefined
}

export const notePendingLockEnd = (result: Result, received = now()) => {
  const row = action
  if (!enabled || !row || row.received !== undefined) return
  outcomes[results.indexOf(result)]++
  if (result !== 'accepted') {
    action = undefined
    return
  }
  row.received = received
  const held = Math.max(0, received - row.sent)
  aggregates.pendingCount++
  aggregates.pendingTotalMs += held
  aggregates.pendingMaxMs = Math.max(aggregates.pendingMaxMs, held)
  if (row.input !== undefined) {
    record(0, row.sent - row.input)
    if (row.feedback !== undefined) record(1, row.feedback - row.input)
  }
  record(2, held)
}

// rAF 是下一次绘制机会的代理，不声称已在物理屏幕显示。
const advance = () => {
  const row = action
  input = undefined
  if (!row) return
  const at = now()
  if (row.feedback === undefined) {
    row.feedback = at
    if (row.received !== undefined && row.input !== undefined) record(1, at - row.input)
  }
  if (row.received === undefined) {
    // 采样观察窗到期不解锁、不重发。4 秒的慢提示仍保持原有行为。
    if (at - row.sent >= 30_000) notePendingLockEnd('timeout')
    return
  }
  if (row.handled === undefined) return
  if (row.visible === undefined) {
    row.visible = at
    record(4, at - row.handled)
  }
  if (boardBusy && !boardBusy()) {
    record(5, at - row.visible)
    if (row.input !== undefined) record(6, at - row.input)
    action = undefined
  } else if (!boardBusy || at - row.received >= 30_000) {
    lost++
    action = undefined
  }
}

export const markClientReady = () => {
  if (!enabled || aggregates.readyMs !== 0) return
  aggregates.readyMs = now() - sessionStart
}

const trackFrames = () => {
  if (!enabled || typeof requestAnimationFrame !== 'function') return
  const step = (timestamp: number) => {
    if (!enabled) return
    frameHandle = requestAnimationFrame(step)
    if (document.hidden) { lastFrameAt = 0; return }
    if (resumeFrame) { resumed++; resumeFrame = false }
    if (lastFrameAt > 0) {
      const gap = timestamp - lastFrameAt
      if (gap > CLIENT_PERF_LONG_FRAME_MS) aggregates.longFrames += 1
      aggregates.frameMaxMs = Math.max(aggregates.frameMaxMs, gap)
    }
    lastFrameAt = timestamp
    try { advance() } catch { action = undefined; lost++ }
  }
  frameHandle = requestAnimationFrame(step)
}

export const initClientPerf = () => {
  if (started || typeof window === 'undefined') return
  started = true
  if (clientPerfDisabled() || !shouldSampleSession()) return
  sentBatches = Number(readFlag('sessionStorage', 'l12-perf-batches')) || 0
  if (sentBatches >= CLIENT_PERF_SESSION_CAP) return
  enabled = true
  sessionStart = now()
  lastFlushAt = sessionStart
  trackFrames()
  for (const type of events) window.addEventListener(type, capture, true)
  window.addEventListener('pagehide', hide)
  document.addEventListener('visibilitychange', visibility)
}

function hide() {
  if (!enabled || resumeFrame) return
  lastFrameAt = 0
  resumeFrame = true
  hidden++
  input = undefined
  if (action?.received !== undefined) lost++
  notePendingLockEnd('cancelled')
  action = undefined
  flushClientPerf()
}

function visibility() {
  if (document.hidden) hide()
  else lastFrameAt = 0
}

export const clientPerfState = () => ({ enabled, sentBatches, aggregates: { ...aggregates } })
