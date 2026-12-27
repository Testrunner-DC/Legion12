<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { l12AnimationDuration, l12BattleMotionDisabled } from '../audioPreferences'
import { landscapeTeleportElement, settleElementGeometry, viewportLayoutRect } from '../mobileViewport'
import type { ActionEvent, PlayerView } from '../types'
import { acquireAuthoritativeCardVisibility } from './authoritativeCardVisibility'
import { snapshotDecodedAuthoritativeCardVisual } from './authoritativeCardVisualSnapshot'
import { battleMotionStrength, claimCardStateTransitions, collectVisualFieldState, createCardStateClaimState, resetCardStateClaimState, returnedMasterLegion } from './visualTransitionProjection'
import type { PreparedVisualOwner, PresentationReservation, PresentationSequenceCoordinator } from './presentationSequenceCoordinator'

type Transition = {
  key: string
  instanceId: string
  // 被弹窗打断后重建时要用同一个排序序号，否则重播会插到别的动画后面。
  orderingSequence: number
  fromTapped: boolean
  toTapped: boolean
  sourceRect: { left: number; top: number; width: number; height: number }
  sourceGhost: HTMLElement
  attackSequence?: number
  attackTroops?: number
  attackTargetInstanceId?: string
  attackTargetPlayerIndex?: number
  presentationFactSequence?: number
  snapshotOnly?: boolean
  presentationReservation: PresentationReservation
  presentationRelease?: (presented?: boolean) => void
  settled?: boolean
  holderWrapper: HTMLElement
  visualOwner: PreparedVisualOwner
  coveredTarget?: HTMLElement
  releaseTargetVisibility?: () => void
  presentationStarted?: boolean
  visualPreparation: AbortController
  visualReady: Promise<boolean>
}

const props = withDefaults(defineProps<{
  players: PlayerView[]
  events: ActionEvent[]
  matchId: string
  revision: number
  synchronizing?: boolean
  paused?: boolean
  playbackSpeed?: number | null
  sequenceCoordinator: PresentationSequenceCoordinator
}>(), { synchronizing: false, paused: false, playbackSpeed: null })

const active = ref<Transition | null>(null)
const queue: Transition[] = []
// Keep the interrupted turn's original sequence until the pause watcher can rebuild it.
let pausedReplay: Transition | null = null
const stateClaims = createCardStateClaimState()
let awaitingMatchBaseline = true

function revealTransitionTarget(transition: Transition) {
  transition.releaseTargetVisibility?.()
  transition.releaseTargetVisibility = undefined
  transition.coveredTarget = undefined
}

function coverTransitionTarget(transition: Transition, target: HTMLElement) {
  if (transition.coveredTarget === target && transition.releaseTargetVisibility) return
  const releaseNext = acquireAuthoritativeCardVisibility(target)
  const releasePrevious = transition.releaseTargetVisibility
  transition.coveredTarget = target
  transition.releaseTargetVisibility = releaseNext
  releasePrevious?.()
}
let wrapper: HTMLElement | null = null
let animation: Animation | null = null
let finalizing = false
let activeGeneration = 0
let starting: Transition | null = null
let activePreparation: AbortController | null = null

function cardElement(instanceId: string) {
  return document.querySelector(`[data-l12-game-stage] [data-card-instance-id="${CSS.escape(instanceId)}"]`)
}

// Keep the seat id for DOM geometry. A queued turn of a returning master
// must wait for the physical card's flight instead of using a separate lane.
function transitionOwner(instanceId: string) {
  const seat = props.players.find(player => instanceId === `master-${player.playerIndex}`)
  const returned = seat && returnedMasterLegion(seat, props.events)
  return returned ? { visualKey: returned.instanceId } : { visualKey: instanceId }
}

function attackTargetElement(transition: Transition) {
  if (transition.attackTargetInstanceId) return cardElement(transition.attackTargetInstanceId)
  if (transition.attackTargetPlayerIndex === undefined) return null
  return document.querySelector(`[data-l12-game-stage] [data-player-index="${transition.attackTargetPlayerIndex}"] [data-l12-zone="master"]`)
}

function duration() {
  if (l12BattleMotionDisabled()) return 80
  const standard = props.playbackSpeed ? Math.round(380 / props.playbackSpeed) : 380
  return l12AnimationDuration(standard, props.playbackSpeed ? 80 : 140)
}

function stateFaceIsDecoded(root: ParentNode) {
  const images = [...root.querySelectorAll('img')]
  if (images.length) return images.every(image => image.complete && image.naturalWidth > 0)
  return Boolean(root.querySelector('canvas[data-l12-pixel-snapshot="true"]'))
    && !root.querySelector('.l12-card-image__resolving')
}

function waitForDecodedStateImage(image: HTMLImageElement, signal: AbortSignal, timeoutMs = 1800) {
  return new Promise<boolean>(resolve => {
    let settled = false
    const finish = (ready: boolean) => {
      if (settled) return
      settled = true
      clearTimeout(timeout)
      signal.removeEventListener('abort', aborted)
      image.removeEventListener('load', inspect)
      image.removeEventListener('error', failed)
      resolve(ready)
    }
    const aborted = () => finish(false)
    const failed = () => finish(false)
    const inspect = () => {
      if (!image.complete) return
      if (image.naturalWidth <= 0) { finish(false); return }
      if (typeof image.decode !== 'function') { finish(true); return }
      void image.decode().then(() => finish(image.complete && image.naturalWidth > 0), failed)
    }
    const timeout = setTimeout(failed, timeoutMs)
    signal.addEventListener('abort', aborted, { once:true })
    image.addEventListener('load', inspect, { once:true })
    image.addEventListener('error', failed, { once:true })
    if (signal.aborted) aborted()
    else inspect()
  })
}

async function waitForDecodedStateFace(root: ParentNode, signal: AbortSignal) {
  const images = [...root.querySelectorAll('img')]
  return images.length > 0
    && (await Promise.all(images.map(image => waitForDecodedStateImage(image, signal)))).every(Boolean)
}

function waitUntilUnpaused(signal: AbortSignal) {
  if (!props.paused) return Promise.resolve(true)
  return new Promise<boolean>(resolve => {
    let settled = false
    const finish = (ready: boolean) => {
      if (settled) return
      settled = true
      stop()
      signal.removeEventListener('abort', aborted)
      resolve(ready)
    }
    const aborted = () => finish(false)
    const stop = watch(() => props.paused, paused => { if (!paused) finish(true) })
    signal.addEventListener('abort', aborted, { once:true })
    if (signal.aborted) aborted()
  })
}

function finalizeActive(generation: number, advance: boolean) {
  if (generation !== activeGeneration || finalizing) return
  finalizing = true
  // Invalidate every promise/event callback owned by this animation before
  // cancelling it. A late completion can therefore never finalize or advance
  // a newer queued transition.
  activeGeneration += 1
  const preparation = activePreparation
  activePreparation = null
  preparation?.abort()
  const currentAnimation = animation
  animation = null
  if (currentAnimation) {
    currentAnimation.onfinish = null
    currentAnimation.oncancel = null
    try { currentAnimation.commitStyles() } catch { /* A cancelled animation has no frame to retain. */ }
    currentAnimation.cancel()
  }
  const transition = active.value
  transition?.visualPreparation.abort()
  const target = transition ? cardElement(transition.instanceId) : null
  if (target instanceof HTMLElement) {
    // Finish the authority CSS state while its holder still owns the pixels.
    // Releasing the lease afterwards cannot trigger a second visible turn.
    settleElementGeometry(target)
  }
  // Hand the final frame to the authoritative DOM before removing the ghost.
  // Both operations are synchronous, but this ordering prevents a blank frame
  // at the compositor boundary on slower/mobile renderers.
  wrapper = null
  if (transition) {
    transition.settled = true
    transition?.presentationRelease?.(Boolean(transition.presentationStarted))
    // Free the coordinator when no grant ever arrived: a leaked lease keeps the board busy, which
    // freezes the player until they reload. Tying this to the transition's own end is precise,
    // unlike a start-time timeout that could cancel a lease the animation is still waiting on.
    if (!transition.presentationRelease) transition.presentationReservation.cancel()
  }
  active.value = null
  finalizing = false
  if (advance) showNext()
}

function cancelActive() {
  if (!active.value && !animation && !wrapper) return
  finalizeActive(activeGeneration, false)
}

function createPreparedTransition(transition: Omit<Transition,
  'holderWrapper' | 'visualOwner' | 'visualPreparation' | 'visualReady'>,
  sourceGhost: HTMLElement, sourcePixelsReady: boolean): Transition | null {
  const host = landscapeTeleportElement()
  if (!host) return null
  sourceGhost.removeAttribute('id')
  sourceGhost.removeAttribute('data-card-instance-id')
  sourceGhost.querySelectorAll('[id]').forEach(node => node.removeAttribute('id'))
  sourceGhost.querySelectorAll('[data-card-instance-id]').forEach(node => node.removeAttribute('data-card-instance-id'))
  sourceGhost.classList.remove('tapped', 'selected')
  sourceGhost.dataset.l12CardStateAnimationFace = 'true'
  // A preceding move may be covering the persistent inner surface when
  // we take the snapshot. Only the clone should lose that inherited lease.
  const face = sourceGhost.querySelector<HTMLElement>('[data-l12-authoritative-card-visibility-surface]')
  if (face) face.style.visibility = 'visible'
  Object.assign(sourceGhost.style, {
    width: '100%', height: '100%', margin: '0', transform: 'none', transition: 'none',
    visibility: 'visible', pointerEvents: 'none',
    border: '0', outline: 'none', background: 'transparent', boxShadow: 'none', appearance: 'none',
  })
  const shortArt = sourceGhost.dataset.l12ShortSnapshot
  if (shortArt) sourceGhost.dataset.l12ShortTapped = String(transition.fromTapped)
  const holderWrapper = document.createElement('div')
  holderWrapper.className = 'l12-card-state-transition-ghost'
  holderWrapper.dataset.visualTransitionKey = transition.key
  holderWrapper.dataset.stateFrom = transition.fromTapped ? 'rested' : 'active'
  holderWrapper.dataset.stateTo = transition.toTapped ? 'rested' : 'active'
  holderWrapper.dataset.motionKind = transition.attackSequence === undefined ? 'state' : 'attack-rest'
  if (transition.attackSequence !== undefined) holderWrapper.dataset.attackSequence = String(transition.attackSequence)
  Object.assign(holderWrapper.style, {
    position: 'fixed', left: `${transition.sourceRect.left}px`, top: `${transition.sourceRect.top}px`,
    width: `${transition.sourceRect.width}px`, height: `${transition.sourceRect.height}px`,
    zIndex: '902', pointerEvents: 'none', transformOrigin: 'center', willChange: 'transform',
    border: '0', outline: 'none', background: 'transparent', boxShadow: 'none',
    // visibility alone is inheritable: a decoded clone can explicitly restore
    // visible below this wrapper. The zero-area clip gates every descendant's
    // pixels until the coordinator grants this physical owner.
    filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))', visibility: 'hidden', clipPath: 'inset(50%)',
    transform: `rotate(${!shortArt && transition.fromTapped ? 90 : 0}deg)`,
  })
  holderWrapper.appendChild(sourceGhost)
  host.appendChild(holderWrapper)
  const prepared = transition as Transition
  prepared.holderWrapper = holderWrapper
  const visualOwner: PreparedVisualOwner = {
    show: () => {
      const target = cardElement(prepared.instanceId)
      if (target instanceof HTMLElement) coverTransitionTarget(prepared, target)
      holderWrapper.style.clipPath = 'none'
      holderWrapper.style.visibility = 'visible'
    },
    hide: () => {
      holderWrapper.style.visibility = 'hidden'
      holderWrapper.style.clipPath = 'inset(50%)'
      revealTransitionTarget(prepared)
    },
    dispose: () => {
      // Reveal the already-settled authority before removing its previous-state
      // holder. Both mutations occur before the browser can paint a gap.
      revealTransitionTarget(prepared)
      holderWrapper.remove()
    },
  }
  prepared.visualOwner = visualOwner
  const visualPreparation = new AbortController()
  prepared.visualPreparation = visualPreparation
  if (sourcePixelsReady) {
    prepared.presentationReservation.prepareVisualOwner(visualOwner)
    prepared.visualReady = Promise.resolve(true)
    return prepared
  }
  let paintBoundaryPassed = false
  requestAnimationFrame(() => { paintBoundaryPassed = true })
  // A detached clone reports its already-decoded source image as incomplete.
  // Attach it hidden, then wait for the clone itself to decode. A predecessor
  // owner (for example hand→field) remains visible while this happens. With no
  // predecessor, never replay after a painted final authority state: expose the
  // settled authority conservatively instead of turning it back to old pixels.
  prepared.visualReady = waitForDecodedStateFace(holderWrapper, visualPreparation.signal).then(decoded => {
    if (!decoded || visualPreparation.signal.aborted) {
      holderWrapper.remove()
      return false
    }
    const target = cardElement(prepared.instanceId)
    const targetVisible = target instanceof HTMLElement
      && getComputedStyle(target).display !== 'none'
      && getComputedStyle(target).visibility !== 'hidden'
      && target.getBoundingClientRect().width > 0 && target.getBoundingClientRect().height > 0
    const targetAlreadyFinal = target instanceof HTMLElement
      && target.classList.contains('tapped') === prepared.toTapped
    // A paused prompt is not permission to replace an already-painted final
    // authority with late-decoded old pixels. Prepared pre-paint owners still
    // retain their original state while waiting for their normal grant.
    if (paintBoundaryPassed && targetVisible && targetAlreadyFinal) {
      holderWrapper.remove()
      return false
    }
    prepared.presentationReservation.prepareVisualOwner(visualOwner)
    return true
  }).catch(() => {
    holderWrapper.remove()
    return false
  })
  return prepared
}

function beginTransition(transition: Transition) {
  const generation = ++activeGeneration
  active.value = transition
  stateDbg('begin key=' + transition.key)
  const preparation = new AbortController()
  activePreparation?.abort()
  activePreparation = preparation
  void nextTick(async () => {
    if (generation !== activeGeneration || active.value?.key !== transition.key) return
    const finalize = (advance: boolean) => finalizeActive(generation, advance)
    try {
      if (!await transition.visualReady) {
        stateDbg('skip key=' + transition.key + ' reason=not-visual-ready')
        if (generation === activeGeneration && active.value?.key === transition.key) finalize(true)
        return
      }
      // visualReady is the single decode gate. Re-running image.decode() after
      // the holder has taken ownership can stall a fully decoded clone for
      // seconds, leaving a static old state before the motion begins.
      if (!stateFaceIsDecoded(transition.sourceGhost)) {
        if (generation === activeGeneration && active.value?.key === transition.key) finalize(true)
        return
      }
      if (!await waitUntilUnpaused(preparation.signal)
          || generation !== activeGeneration || active.value?.key !== transition.key) return
      if (activePreparation === preparation) activePreparation = null
      const target = cardElement(transition.instanceId)
      if (!(target instanceof HTMLElement)) { finalize(true); return }
      const sourceRect = transition.sourceRect
      // The ghost owns the visible state turn. Finish the covered authority
      // node's transition and settle animation without waiting on CSS timers.
      settleElementGeometry(target)
      const targetRect = viewportLayoutRect(target)
      const width = targetRect.width || Math.min(sourceRect.width, sourceRect.height * 5 / 7)
      const height = targetRect.height || Math.max(sourceRect.height, sourceRect.width * 7 / 5)
      const startX = sourceRect.left + sourceRect.width / 2 - width / 2
      const startY = sourceRect.top + sourceRect.height / 2 - height / 2
      const endX = targetRect.left + targetRect.width / 2 - width / 2
      const endY = targetRect.top + targetRect.height / 2 - height / 2
      wrapper = transition.holderWrapper
      Object.assign(wrapper.style, {
        position: 'fixed', left: `${startX}px`, top: `${startY}px`, width: `${width}px`, height: `${height}px`,
        zIndex: '902', pointerEvents: 'none', transformOrigin: 'center', willChange: 'transform',
        filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))',
      })
      const shortArt = transition.sourceGhost.dataset.l12ShortSnapshot
        ? transition.sourceGhost.querySelector<HTMLCanvasElement>('.short-art') : null
      const fromAngle = !shortArt && transition.fromTapped ? 90 : 0
      const toAngle = !shortArt && transition.toTapped ? 90 : 0
      const dx = endX - startX
      const dy = endY - startY
      const motionDuration = duration()
      const attackTarget = attackTargetElement(transition)
      const attackRect = attackTarget instanceof HTMLElement ? viewportLayoutRect(attackTarget) : null
      const attackDx = attackRect ? attackRect.left + attackRect.width / 2 - (sourceRect.left + sourceRect.width / 2) : 0
      const attackDy = attackRect ? attackRect.top + attackRect.height / 2 - (sourceRect.top + sourceRect.height / 2) : 0
      const attackDistance = Math.hypot(attackDx, attackDy)
      const attackStrength = battleMotionStrength(transition.attackTroops)
      // Keep the lunge readable even when opposing slots overlap closely in the
      // compact board projection. This is an impact gesture, so a short pass
      // through the target center is preferable to an imperceptible twitch.
      const attackStep = attackDistance > 0
        ? Math.min(32, Math.max(12, attackDistance * .1)) * (.65 + .55 * attackStrength)
        : 0
      const lungeX = attackDistance > 0 ? attackDx / attackDistance * attackStep : 0
      const lungeY = attackDistance > 0 ? attackDy / attackDistance * attackStep : 0
      const startPose = `translate3d(0,0,0) rotate(${fromAngle}deg) scale(1)`
      const endPose = `translate3d(${dx}px,${dy}px,0) rotate(${toAngle}deg) scale(1)`
      const pose = (x: number, y: number, elevation: number, pitch: number, angle: number, scale: number) =>
        `perspective(900px) translate3d(${x}px,${y}px,${elevation}px) rotateX(${pitch}deg) rotate(${angle}deg) scale(${scale})`
      const frames = l12BattleMotionDisabled() ? [
        { transform: startPose },
        { transform: endPose },
      ] : transition.attackSequence === undefined ? [
        { transform: `translate3d(0,0,0) rotate(${fromAngle}deg) scale(1)` },
        { transform: pose(dx * .12, dy * .12 - 8, 18, -8, fromAngle + (toAngle - fromAngle) * .18, 1),
          filter: 'drop-shadow(0 16px 13px rgba(0,0,0,.6))', offset: .24 },
        { transform: pose(dx * .72, dy * .72 - 5, 24, 6, fromAngle + (toAngle - fromAngle) * .72, 1),
          filter: 'drop-shadow(0 14px 12px rgba(0,0,0,.64))', offset: .65 },
        { transform: pose(dx, dy, 3, -2, toAngle, .985), offset: .86 },
        { transform: endPose, filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))' },
      ] : [
        { transform: startPose },
        { transform: pose(lungeX * .08, lungeY * .08 - 3 - 5 * attackStrength, 10 + 20 * attackStrength,
          -5 - 7 * attackStrength, fromAngle + (toAngle - fromAngle) * .12, 1), offset: .18 },
        { transform: pose(lungeX, lungeY, 16 + 38 * attackStrength, -6 - 10 * attackStrength,
          fromAngle + (toAngle - fromAngle) * .5, 1),
          filter: 'drop-shadow(0 18px 14px rgba(0,0,0,.62)) brightness(1.12)', offset: .42 },
        { transform: pose(lungeX, lungeY, 3 + 5 * attackStrength, 2 + 4 * attackStrength,
          fromAngle + (toAngle - fromAngle) * .62, .985),
          filter: 'drop-shadow(0 5px 6px rgba(0,0,0,.78)) brightness(.92)', offset: .56 },
        { transform: pose(dx, dy, 2, -2, toAngle, 1), offset: .82 },
        { transform: endPose, filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))' },
      ]
      // Attack keyframe offsets are transaction phases (lunge, contact, settle),
      // so keep the overall timeline linear and ease within those phases.
      animation = wrapper.animate(frames, {
        duration: motionDuration,
        easing: transition.attackSequence === undefined ? 'cubic-bezier(.22, 1, .36, 1)' : 'linear',
        fill: 'forwards',
      })
      // The short layout keeps its costs and troops upright. The wrapper
      // still owns the lift and attack, only the painted image turns.
      if (shortArt) {
        const pose = (tapped: boolean) => ({
          transform: tapped ? 'rotate(90deg) scale(.875)' : 'rotate(0deg) scale(1)',
          filter: tapped ? 'brightness(.78)' : 'brightness(1)',
        })
        shortArt.animate([pose(transition.fromTapped), pose(transition.toTapped)], {
          duration: motionDuration, easing: 'cubic-bezier(.22, 1, .36, 1)', fill: 'forwards',
        })
      }
      transition.presentationStarted = true
      const settled = animation.finished
      animation.onfinish = () => finalize(true)
      animation.oncancel = () => finalize(false)
      if (!wrapper.isConnected || !stateFaceIsDecoded(wrapper)) { finalize(true); return }
      if (transition.presentationFactSequence !== undefined)
        props.sequenceCoordinator.registerPresentationFact(transition.presentationFactSequence)
      void settled.then(() => finalize(true), () => finalize(false))
    } catch {
      finalize(true)
    }
  })
}

function stateDbg(label: string) {
  if (typeof localStorage === 'undefined' || localStorage.getItem('l12-move-debug') !== '1') return
  const store = ((window as unknown as { __l12dbg?: string[] }).__l12dbg ??= [])
  store.push('[l12-state] ' + label)
  if (store.length > 400) store.splice(0, store.length - 400)
}

function showNext() {
  // A revision and modal close can arrive in one render. The revision watcher
  // already sees paused=false before the pause watcher restores the earlier turn.
  // Starting a later turn here would leave both reservations waiting for each other.
  if (active.value || starting || props.paused || pausedReplay || !queue.length) {
    if (queue.length)
      stateDbg('blocked reason=' + (active.value ? 'active' : starting ? 'starting' : 'paused')
        + ' q=' + queue.length)
    return
  }
  const transition = queue.shift()
  if (!transition) return
  stateDbg('show key=' + transition.key + ' ' + (transition.fromTapped ? 'rested' : 'active')
    + '>' + (transition.toTapped ? 'rested' : 'active'))
  starting = transition
  transition.presentationReservation.setPaused(props.paused)
  // Only the local queue head can request a grant from the shared coordinator.
  void transition.presentationReservation.waitUntilGranted().then(release => {
    if (transition.settled) { release(false); return }
    transition.presentationRelease = release
    if (starting !== transition) { release(false); return }
    starting = null
    beginTransition(transition)
  })
}

function cancelQueuedTransitions() {
  // Match changes, recovery, backward seeks and unmount discard the old visual baseline.
  pausedReplay = null
  if (starting) {
    starting.visualPreparation.abort()
    starting.holderWrapper.remove()
    starting.presentationReservation.cancel()
  }
  starting = null
  for (const transition of queue) {
    transition.visualPreparation.abort()
    transition.holderWrapper.remove()
    transition.presentationReservation.cancel()
  }
  queue.length = 0
}

watch(() => props.matchId, () => {
  cancelActive(); cancelQueuedTransitions()
  // sync prop watchers can see the new match id before the new revision.
  // Cancel immediately; baseline only after the complete prop tuple arrives.
  awaitingMatchBaseline = true
}, { flush: 'sync', immediate: true })

watch(() => [props.revision, props.synchronizing, collectVisualFieldState(props.players), props.events.map(event => event.sequence).join(','), props.matchId] as const, ([revision, synchronizing, next]) => {
  if (awaitingMatchBaseline) {
    awaitingMatchBaseline = false
    resetCardStateClaimState(stateClaims, revision, next,
      Math.max(0, ...props.events.map(event => event.sequence)))
    return
  }
  // Recovery snapshots and backward replay seeks establish a new visual
  // baseline. Historical state must never be backfilled as live motion.
  if (synchronizing || (props.playbackSpeed && revision < stateClaims.revision)) {
    cancelActive(); cancelQueuedTransitions()
    resetCardStateClaimState(stateClaims, revision, next,
      Math.max(0, ...props.events.map(event => event.sequence)))
    return
  }
  const priorEvent = stateClaims.lastEventSequence
  const claimedChanges = claimCardStateTransitions(stateClaims, revision, next, props.events)
  const snapshotOnly = props.playbackSpeed == null && priorEvent === stateClaims.lastEventSequence
  // 诊断（?movedebug=1）：记录成功/失败样本，用来说明"为什么这次没有过渡"。
  // 仅观测，不改变任何领取或播放行为。
  if (typeof localStorage !== 'undefined' && localStorage.getItem('l12-move-debug') === '1') {
    const facts = props.events
      .filter(event => event.playerCardStateTransition)
      .map(event => ({ seq: event.sequence, type: event.type,
        id: event.playerCardStateTransition?.instanceId,
        from: event.playerCardStateTransition?.fromTapped,
        to: event.playerCardStateTransition?.toTapped }))
      .slice(-6)
    const diffs: string[] = []
    for (const [id, state] of next) {
      const prior = stateClaims.states.get(id)
      if (prior && prior.tapped !== state.tapped) diffs.push(id + ':' + prior.tapped + '>' + state.tapped)
    }
    const store = ((window as unknown as { __l12dbg?: string[] }).__l12dbg ??= [])
    store.push('[l12-state] claim ' + JSON.stringify({ revision, baseline: stateClaims.revision,
      events: props.events.length, facts, claimed: claimedChanges.length,
      snapshotDiffs: diffs.slice(0, 6), paused: Boolean(props.paused) }))
    if (store.length > 400) store.splice(0, store.length - 400)
    console.debug('[l12-state] claim', { revision, baseline: stateClaims.revision,
      events: props.events.length, facts, claimed: claimedChanges.length,
      snapshotDiffs: diffs.slice(0, 6), paused: Boolean(props.paused),
      synchronizing: Boolean(props.synchronizing) })
  }
  for (const change of claimedChanges) {
    const instanceId = change.instanceId
    const transitionKey = `${props.matchId}:${change.transactionKey}`
    if (active.value?.key === transitionKey || starting?.key === transitionKey || pausedReplay?.key === transitionKey
      || queue.some(item => item.key === transitionKey)) continue
    // A live, eventless projection can reverse a still-queued interpolation
    // before it starts. Cancel only that exact pair at the same event cursor.
    // Never discard a grant, attack, authoritative fact, replay or resumed turn.
    const inferred = snapshotOnly && change.attackSequence === undefined && change.presentationFactSequence === undefined
    if (inferred) {
      let index = queue.length - 1
      while (index >= 0 && queue[index]?.instanceId !== instanceId) index--
      const prior = queue[index]
      if (prior?.snapshotOnly && prior.orderingSequence === change.orderingSequence
          && prior.fromTapped === change.toTapped && prior.toTapped === change.fromTapped) {
        queue.splice(index, 1)
        prior.visualPreparation.abort()
        prior.presentationReservation.cancel()
        prior.holderWrapper.remove()
        continue
      }
    }
    const source = cardElement(instanceId)
    if (typeof localStorage !== 'undefined' && localStorage.getItem('l12-move-debug') === '1')
      console.debug('[l12-state] change', { id: instanceId, from: change.fromTapped, to: change.toTapped,
        seq: change.orderingSequence, hasSource: source instanceof HTMLElement })
    if (!(source instanceof HTMLElement)) continue
    const sourceRect = viewportLayoutRect(source)
    if (sourceRect.width <= 0 || sourceRect.height <= 0) continue
    // flush:'pre' still sees the old authority state. Snapshot both pixels and
    // geometry now; waiting until nextTick can make source===target and clone
    // the target's temporary visibility:hidden into an invisible ghost.
    const sourceGhost = source.cloneNode(true) as HTMLElement
    sourceGhost.style.visibility = 'visible'
    const sourcePixelsReady = snapshotDecodedAuthoritativeCardVisual(source, sourceGhost)
    const presentationReservation = props.sequenceCoordinator.reserve(change.orderingSequence, 30,
      transitionOwner(instanceId))
    presentationReservation.setPaused(props.paused)
    const transition = createPreparedTransition({
      key: transitionKey,
      instanceId,
      orderingSequence: change.orderingSequence,
      fromTapped: change.fromTapped,
      toTapped: change.toTapped,
      sourceRect: { left: sourceRect.left, top: sourceRect.top, width: sourceRect.width, height: sourceRect.height },
      sourceGhost,
      attackSequence: change.attackSequence,
      attackTroops: change.attackTroops,
      attackTargetInstanceId: change.attackTargetInstanceId,
      attackTargetPlayerIndex: change.attackTargetPlayerIndex,
      presentationFactSequence: change.presentationFactSequence,
      snapshotOnly: inferred,
      presentationReservation,
    }, sourceGhost, sourcePixelsReady)
    if (transition) queue.push(transition)
    else presentationReservation.cancel()
  }
  showNext()
}, { flush: 'pre', immediate: true })

function requeueInterruptedTransition() {
  const previous = pausedReplay
  pausedReplay = null
  if (!previous) return
  const source = cardElement(previous.instanceId)
  if (!(source instanceof HTMLElement)) return
  const sourceRect = viewportLayoutRect(source)
  if (sourceRect.width <= 0 || sourceRect.height <= 0) return
  const sourceGhost = source.cloneNode(true) as HTMLElement
  sourceGhost.style.visibility = 'visible'
  const sourcePixelsReady = snapshotDecodedAuthoritativeCardVisual(source, sourceGhost)
  const reservation = props.sequenceCoordinator.reserve(previous.orderingSequence, 30,
    transitionOwner(previous.instanceId))
  reservation.setPaused(false)
  const rebuilt = createPreparedTransition({
    key: previous.key,
    instanceId: previous.instanceId,
    orderingSequence: previous.orderingSequence,
    fromTapped: previous.fromTapped,
    toTapped: previous.toTapped,
    sourceRect: { left: sourceRect.left, top: sourceRect.top, width: sourceRect.width, height: sourceRect.height },
    sourceGhost,
    attackSequence: previous.attackSequence,
    attackTroops: previous.attackTroops,
    attackTargetInstanceId: previous.attackTargetInstanceId,
    attackTargetPlayerIndex: previous.attackTargetPlayerIndex,
    presentationFactSequence: previous.presentationFactSequence,
    presentationReservation: reservation,
  }, sourceGhost, sourcePixelsReady)
  if (rebuilt) queue.unshift(rebuilt)
  else reservation.cancel()
}

watch(() => props.paused, paused => {
  // Rebuild only the interrupted animation. Queued turns retain their existing reservations.
  if (paused && active.value && animation) pausedReplay = active.value
  if (paused && active.value && animation) cancelActive()
  starting?.presentationReservation?.setPaused(paused)
  for (const transition of queue) transition.presentationReservation?.setPaused(paused)
  if (!paused) { requeueInterruptedTransition(); showNext() }
})

onBeforeUnmount(() => { cancelActive(); cancelQueuedTransitions() })
</script>

<template><span class="card-state-transition-layer" data-ui-contract="authoritative-card-state-transition" aria-hidden="true" /></template>

<style scoped>
/* This component observes authoritative card state and draws its ghost in the
   shared logical-canvas host. Its local anchor must never become a grid item. */
.card-state-transition-layer{display:none!important}
:global([data-l12-card-state-animation-face="true"]::after){display:none!important}
</style>
