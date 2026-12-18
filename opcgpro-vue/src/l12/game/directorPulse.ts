// A single deadline queue per director window. A suspended tab skips missed
// beats, so returning to the tab never replays a backlog of network polls.
type Task = { run: () => void; period: number; due: number }
const tasks = new Set<Task>()
let alarm: number | undefined
let dispatching = false

function schedule() {
  if (dispatching) return
  window.clearTimeout(alarm)
  alarm = undefined
  if (!tasks.size) return
  let next = Infinity
  for (const task of tasks) next = Math.min(next, task.due)
  alarm = window.setTimeout(dispatch, Math.max(1, Math.ceil(next - performance.now())))
}

function dispatch() {
  dispatching = true
  try {
    const now = performance.now()
    for (const task of tasks) {
      if (task.due > now) continue
      task.due += (1 + Math.floor((now - task.due) / task.period)) * task.period
      try { task.run() } catch (error) { queueMicrotask(() => { throw error }) }
    }
  } finally {
    dispatching = false
    schedule()
  }
}

export function directorPulse(run: () => void, period: number) {
  const task = { run, period, due: performance.now() + period }
  tasks.add(task)
  schedule()
  return () => {
    if (tasks.delete(task)) schedule()
  }
}
