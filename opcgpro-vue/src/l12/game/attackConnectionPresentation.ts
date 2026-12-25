import type { ActionEvent, GameState } from '../types'

export type AttackConnectionRect = {
  left: number
  top: number
  width: number
  height: number
}

export type AttackConnectionGeometry = {
  startX: number
  startY: number
  controlX: number
  controlY: number
  endX: number
  endY: number
  path: string
}

export type AttackConnectionClaimState = {
  initialized: boolean
  matchId: string
  revision: number
  lastEventSequence: number
}

export type AttackConnectionClaim = {
  kind: 'none' | 'baseline' | 'retain' | 'intro'
  sequence?: number
}

type PendingDefense = NonNullable<GameState['pendingDefense']>

const point = (value: number) => Number(value.toFixed(2))

function edgeMidpoints(rect: AttackConnectionRect) {
  const x = rect.left + rect.width / 2
  const y = rect.top + rect.height / 2
  return [
    { x, y: rect.top, nx: 0, ny: -1 },
    { x, y: rect.top + rect.height, nx: 0, ny: 1 },
    { x: rect.left, y, nx: -1, ny: 0 },
    { x: rect.left + rect.width, y, nx: 1, ny: 0 },
  ]
}

/** Build a restrained outward arc between the closest edges of two objects. */
export function attackConnectionGeometry(source: AttackConnectionRect, target: AttackConnectionRect,
  viewportWidth: number): AttackConnectionGeometry | null {
  const values = [source.left, source.top, source.width, source.height,
    target.left, target.top, target.width, target.height, viewportWidth]
  if (values.some(value => !Number.isFinite(value)) || source.width <= 0 || source.height <= 0
    || target.width <= 0 || target.height <= 0 || viewportWidth <= 0) return null
  // Only outward-facing pairs qualify. A closer back edge would cut through the card.
  const ends = edgeMidpoints(target)
  const candidates = edgeMidpoints(source).flatMap(start => ends.map(end => {
    const dx = end.x - start.x
    const dy = end.y - start.y
    const clearance = Math.min(dx * start.nx + dy * start.ny, -dx * end.nx - dy * end.ny)
    return { start, end, dx, dy, clearance, span: Math.hypot(dx, dy) }
  })).filter(pair => pair.clearance > 0 && pair.span >= 2)
  // Break ties identically in either direction.
  candidates.sort((a, b) => a.span - b.span || b.clearance - a.clearance
    || a.start.x + a.end.x - (b.start.x + b.end.x)
    || a.start.y + a.end.y - (b.start.y + b.end.y))
  if (!candidates.length) return null
  const { start, end, dx, dy, span, clearance } = candidates[0]
  const midpointX = (start.x + end.x) / 2
  const midpointY = (start.y + end.y) / 2
  // A quadratic arc deviates by at most half the control point offset (7px).
  const bend = Math.min(14, span * .035, clearance * .4)
  const outward = midpointX < viewportWidth / 2 ? -1 : 1
  const sign = dy ? -Math.sign(dy) * outward : -Math.sign(dx)
  const controlX = midpointX - sign * dy / span * bend
  const controlY = midpointY + sign * dx / span * bend
  const geometry = {
    startX: point(start.x),
    startY: point(start.y),
    controlX: point(controlX),
    controlY: point(controlY),
    endX: point(end.x),
    endY: point(end.y),
    path: '',
  }
  geometry.path = `M ${geometry.startX} ${geometry.startY} Q ${geometry.controlX} ${geometry.controlY} ${geometry.endX} ${geometry.endY}`
  return geometry
}

export function attackConnectionSourceColor(attackerPlayerIndex: number, viewerPlayerIndex: number) {
  return attackerPlayerIndex === viewerPlayerIndex ? '#65dce4' : '#f06f78'
}

export function createAttackConnectionClaimState(): AttackConnectionClaimState {
  return { initialized: false, matchId: '', revision: 0, lastEventSequence: 0 }
}

function isMatchingAttack(event: ActionEvent, pending: PendingDefense) {
  if (event.type !== 'attack') return false
  const attackerId = event.playerCombat?.attackerInstanceId ?? event.cards?.[0]?.instanceId
  if (attackerId !== pending.attackerInstanceId) return false
  if (pending.target.type === 'master') return !event.playerCombat?.targetInstanceId && !event.cards?.[1]?.instanceId
  const targetId = event.playerCombat?.targetInstanceId ?? event.cards?.[1]?.instanceId
  return targetId === pending.target.instanceId
}

/**
 * One authority event may introduce the arc once. Initial/recovery snapshots
 * retain spatial context without replaying historical draw-on motion.
 */
export function claimAttackConnection(state: AttackConnectionClaimState, input: {
  matchId: string
  revision: number
  synchronizing: boolean
  events: ActionEvent[]
  pending: GameState['pendingDefense']
}): AttackConnectionClaim {
  const highestSequence = Math.max(0, ...input.events.map(event => event.sequence))
  const boundary = !state.initialized || state.matchId !== input.matchId
    || input.synchronizing || input.revision < state.revision
  if (boundary) {
    state.initialized = true
    state.matchId = input.matchId
    state.revision = input.revision
    state.lastEventSequence = highestSequence
    return { kind: input.pending ? 'baseline' : 'none' }
  }

  const fresh = input.events.filter(event => event.sequence > state.lastEventSequence)
    .sort((left, right) => left.sequence - right.sequence)
  state.revision = Math.max(state.revision, input.revision)
  state.lastEventSequence = Math.max(state.lastEventSequence, highestSequence)
  if (!input.pending) return { kind: 'none' }
  const attack = fresh.reverse().find(event => isMatchingAttack(event, input.pending!))
  return attack ? { kind: 'intro', sequence: attack.sequence } : { kind: 'retain' }
}
