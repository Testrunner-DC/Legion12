<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { audioPreferences, l12AnimationDuration, l12BattleMotionDisabled } from '../audioPreferences'
import { landscapeTeleportElement, landscapeTeleportTarget, settleElementGeometry, viewportLayoutRect, visibleViewport } from '../mobileViewport'
import { canShowCardFace } from './battlefieldTargetPresentation'
import { CARD_IMAGE_PLACEHOLDER, peekCardAsset, resolveCardAssetUrls } from '../cardAssets'
import type { ActionEvent, Card, PlayerView, Prompt } from '../types'
import { coverCardTarget, releaseCardTarget, resolveAuthoritativeCardVisibilitySurface, type CardVisibilityOwner } from './authoritativeCardVisibility'
import { snapshotDecodedAuthoritativeCardVisual } from './authoritativeCardVisualSnapshot'
import { battlefieldImpactStrengthFromTroops, startBattlefieldImpact, type BattlefieldImpactRun } from './battlefieldImpactPresentation'
import { beginMovementTransactionBatch, claimFreshMovementEvents, claimMovementTransaction, collectKnownCardZones, collectPromptSourceZoneHints, createMovementClaimState, entryMovementTransactionKey, finalizeMovementTransactionBatch, isAuthoritativePublicFaceMovement, isCombatDefeatLeaveEvent, isMovementCardConcealed, createLeaveMatcher, leaveMovementDestination, movementCardsForEvent, movementFactKey, movementTerminalTapped, persistentMasterMovementAnchorId, resetMovementClaimState, resolveMovementSourceZone, type MovementSourceEvidence, type VisualZone } from './visualTransitionProjection'
import type { PreparedVisualOwner, PresentationReservation, PresentationSequenceCoordinator } from './presentationSequenceCoordinator'

import { disasterMovementEvent } from './board/disasterEvents'
import { cutInFor } from './cutInArt'
import { cutInWidth, mountCutIn, prepareCutIn, type ReadyCutIn } from './cutIn'

type Zone = VisualZone
type AnchorRect = { x: number; y: number; width: number; height: number }
type LegionEntryImpactTier = 'light' | 'medium' | 'heavy'
type Movement = CardVisibilityOwner & {
  key: string
  sequence: number
  playerIndex: number
  label: string
  from: Zone
  to: Zone
  sourceEvidence: MovementSourceEvidence
  masterAnchorInstanceId?: string
  card?: Card
  publicPlacement?: ActionEvent['playerPublicPlacement']
  authoritativeFace: boolean
  concealed: boolean
  covered: boolean
  fromRect: AnchorRect
  toRect: AnchorRect
  fromRotation?: number
  toRotation?: number
  sourceGhost?: HTMLElement
  sourceWasGenericBack?: boolean
  preparedFaceGhost?: HTMLElement
  preparedImageUrl?: string
  cutIn?: ReadyCutIn
  stage?: HTMLElement
  disasterReveal?: boolean
  disasterSimplified?: boolean
  caption?: string
  attachment?: boolean
  entryTransactionKey?: string
  presentationRelease?: (presented?: boolean) => void
  presentationReservation?: PresentationReservation
  holderWrapper?: HTMLElement
  visualOwner?: PreparedVisualOwner
  presentationStarted?: boolean
  destinationObserver?: { root: HTMLElement; disconnect: () => void }
  playedCard: boolean
  legionEntry: boolean
  entrySimplified: boolean
  compactFlightMs?: number
  ordinaryPlayStartedAt?: number
  effectiveFlightMs?: number
  entryImpactTier?: LegionEntryImpactTier
  entryImpactStrength: number
  entryImpactNode?: HTMLElement
  entryImpactAnimation?: Animation
  entrySceneImpact?: BattlefieldImpactRun
}

const props = withDefaults(defineProps<{
  events: ActionEvent[]
  players: PlayerView[]
  prompts: Prompt[]
  matchId: string
  revision: number
  viewerPlayerIndex: number
  synchronizing?: boolean
  paused?: boolean
  director?: boolean
  allowCompactEntry?: boolean
  ordinaryEntryPlayer?: number
  readEntryWait?: () => number
  playbackSpeed?: number | null
  sequenceCoordinator: PresentationSequenceCoordinator
}>(), { synchronizing: false, paused: false, playbackSpeed: null })
const emit = defineEmits<{ busyChange: [busy: boolean] }>()

const active = ref<Movement | null>(null)
const presentationRoot = ref<HTMLElement | null>(null)
const reservationCount = ref(0)
// 可视调试面板：只认 URL 里的 ?movedebug=1（每标签页显式开启）。
// 不再接受 localStorage['l12-move-debug'] 单独触发——那个标记会一直留在玩家浏览器里，
// 导致正式服长期显示这块绿色调试窗（玩家可见，且像故障）。控制台/window.__l12dbg 记录不变。
const debugOn = ref(false)
const debugRows = ref<string[]>([])
function movementConsoleEnabled() {
  try { return typeof localStorage !== 'undefined' && localStorage.getItem('l12-move-debug') === '1' }
  catch { return false }
}
function dbgStep(label: string) {
  if (!debugOn.value) return
  debugRows.value = [...debugRows.value.slice(-40), label]
  // 面板只留 40 行会被后续噪声挤掉；同时在 window 上保留一份不被裁剪的环形记录，
  // 便于外部脚本一次性读取完整时序（尤其 ANIM/ANCTREE/FR 三帧）。
  if (typeof window !== 'undefined') {
    const store = ((window as unknown as { __l12dbg?: string[] }).__l12dbg ??= [])
    store.push(label)
    if (store.length > 400) store.splice(0, store.length - 400)
  }
}
if (typeof window !== 'undefined') {
  try {
    debugOn.value = new URLSearchParams(window.location.search).has('movedebug')
  } catch { debugOn.value = false }
}
const queue: Movement[] = []
const movementClaims = createMovementClaimState()
let timer: ReturnType<typeof setTimeout> | null = null
let preparationCount = 0
let viewportGeneration = 0
let awaitingMatchBaseline = true
let activePreparationToken = 0
type PreparationBatch = { generation: number; controller: AbortController }
const pendingPreparationBatches = new Set<PreparationBatch>()
const activeEventFaceReady = ref(false)
const preparedImageUrls = new Map<string, string>()
const sourceZoneHints = new Map<string, Zone>()
const pendingReservations = new Set<PresentationReservation>()
const pendingMovementHolders = new Set<Movement>()

watch(() => props.prompts, prompts => {
  // 私密区域身份只在选择期间可见。保留本次选择的区域锚点，供紧随其后的权威移动事件使用。
  for (const [instanceId, zone] of collectPromptSourceZoneHints(prompts)) sourceZoneHints.set(instanceId, zone)
}, { deep: true, immediate: true })
watch(() => collectKnownCardZones(props.players), (next, previous) => {
  // Capture the authoritative pre-update zone while its DOM still exists. This
  // also covers same-name copies because instance identity, not card name, is used.
  for (const [instanceId, zone] of previous ?? next) sourceZoneHints.set(instanceId, zone)
}, { flush: 'pre', immediate: true })

function notifyBusy() {
  // The parent also coordinates live card reveals with modal prompts.  Report
  // the real presentation state in every mode; replay is only one consumer.
  emit('busyChange', Boolean(active.value || queue.length || preparationCount))
}

function beginPreparationBatch(generation: number) {
  const batch: PreparationBatch = { generation, controller: new AbortController() }
  pendingPreparationBatches.add(batch)
  preparationCount = pendingPreparationBatches.size
  notifyBusy()
  return batch
}

function finishPreparationBatch(batch: PreparationBatch | null) {
  if (!batch || !pendingPreparationBatches.delete(batch)) return
  batch.controller.abort()
  preparationCount = pendingPreparationBatches.size
  notifyBusy()
}

function cancelPreparationBatches() {
  for (const batch of pendingPreparationBatches) batch.controller.abort()
  pendingPreparationBatches.clear()
  preparationCount = 0
}

function replayDuration(standardMs: number, liveMinimumMs: number, replayMinimumMs = liveMinimumMs) {
  if (!props.playbackSpeed) return l12AnimationDuration(standardMs, liveMinimumMs)
  return Math.max(replayMinimumMs, Math.round(l12AnimationDuration(standardMs, replayMinimumMs) / props.playbackSpeed))
}

function waitForBoundedResult<T>(promise: Promise<T>, signal: AbortSignal, timeoutMs: number) {
  return new Promise<T | undefined>(resolve => {
    let settled = false
    const finish = (value: T | undefined) => {
      if (settled) return
      settled = true
      clearTimeout(timeout)
      signal.removeEventListener('abort', aborted)
      resolve(value)
    }
    const aborted = () => finish(undefined)
    const timeout = setTimeout(aborted, timeoutMs)
    signal.addEventListener('abort', aborted, { once:true })
    if (signal.aborted) aborted()
    else void promise.then(value => finish(value), () => finish(undefined))
  })
}

function waitForImage(url: string, signal: AbortSignal, face?: HTMLImageElement, timeoutMs = 1800) {
  return new Promise<boolean>(resolve => {
    let settled = false
    const image = face ?? new Image()
    image.decoding = 'async'
    const finish = (ready: boolean) => {
      if (settled) return
      settled = true
      clearTimeout(timeout)
      signal.removeEventListener('abort', aborted)
      image.onload = null
      image.onerror = null
      if (!ready) image.src = ''
      resolve(ready)
    }
    const aborted = () => finish(false)
    const timeout = setTimeout(aborted, timeoutMs)
    signal.addEventListener('abort', aborted, { once:true })
    const decodeNow = face && typeof image.decode === 'function'
    if (!decodeNow) image.onload = () => finish(image.complete && image.naturalWidth > 0)
    image.onerror = () => finish(false)
    if (signal.aborted) {
      aborted()
      return
    }
    image.src = url
    // Ask for pixels as soon as the request starts, rather than waiting
    // for load, another task and a second decode before presentation.
    if (decodeNow) void image.decode().then(
      () => finish(image.complete && image.naturalWidth > 0), () => finish(false))
  })
}

async function prepareMovementImage(card: Card, parentSignal: AbortSignal, face?: HTMLImageElement) {
  if (!canShowCardFace(card)) return CARD_IMAGE_PLACEHOLDER
  const key = `${card.cardId}\n${card.imageUrl ?? ''}`
  const cached = preparedImageUrls.get(key)
  if (cached && !face) return cached
  if (parentSignal.aborted) return CARD_IMAGE_PLACEHOLDER
  const controller = new AbortController()
  const cancel = () => controller.abort()
  parentSignal.addEventListener('abort', cancel, { once:true })
  const overallTimeout = setTimeout(cancel, 4200)
  try {
    // Manifest fetches are shared and cannot be aborted here. Bound the await,
    // then fall back to the authority-provided URL while the late promise is
    // ignored. The generation signal prevents late work from caching a face.
    // A known public entry can start the real image request during the DOM
    // patch. Use exactly the same asset order as the asynchronous resolver.
    const ready = face && peekCardAsset(card.cardId, card.imageUrl, 'board')
    const resolved = ready
      ? ready.sources.flatMap(source => [source.avif, source.webp, source.lowWebp])
        .filter((url): url is string => !!url)
      : await waitForBoundedResult(
        resolveCardAssetUrls(card.cardId, card.imageUrl, 'board'), controller.signal, 1800)
    if (controller.signal.aborted) return CARD_IMAGE_PLACEHOLDER
    const direct = card.imageUrl && card.imageUrl !== CARD_IMAGE_PLACEHOLDER ? [card.imageUrl] : []
    const candidates = [...new Set([...(cached ? [cached] : []), ...(resolved ?? []), ...direct])]
      .filter(url => url !== CARD_IMAGE_PLACEHOLDER)
    for (const url of candidates) {
      if (!await waitForImage(url, controller.signal, face)) continue
      if (controller.signal.aborted || parentSignal.aborted) return CARD_IMAGE_PLACEHOLDER
      preparedImageUrls.set(key, url)
      return url
    }
    // The placeholder is a confirmed last resort here, never an unresolved first frame.
    return CARD_IMAGE_PLACEHOLDER
  } finally {
    clearTimeout(overallTimeout)
    parentSignal.removeEventListener('abort', cancel)
    controller.abort()
  }
}

// The coordinator owns the only visible flight. A timer must never expose a
// second holder over a paused turn or a preceding move of the same instance.
function waitForReservationGrant(reservation: PresentationReservation, signal: AbortSignal) {
  return new Promise<((presented?: boolean) => void) | null>(resolve => {
    let settled = false
    const finish = (release: ((presented?: boolean) => void) | null) => {
      if (settled) {
        release?.(false)
        return
      }
      settled = true
      signal.removeEventListener('abort', aborted)
      resolve(release)
    }
    const aborted = () => finish(null)
    signal.addEventListener('abort', aborted, { once:true })
    if (signal.aborted) aborted()
    else void reservation.waitUntilGranted().then(release => {
      if (signal.aborted) {
        release(false)
        finish(null)
      } else finish(release)
    })
  })
}

function cancelPendingBatchReservations(reservations: PresentationReservation[]) {
  for (const reservation of reservations) {
    if (!pendingReservations.has(reservation)) continue
    reservation.cancel()
    pendingReservations.delete(reservation)
  }
}

function waitForDecodedImage(image: HTMLImageElement, timeoutMs = 1800) {
  return new Promise<boolean>(resolve => {
    let settled = false
    const finish = (ready: boolean) => {
      if (settled) return
      settled = true
      clearTimeout(timeout)
      image.removeEventListener('load', decode)
      image.removeEventListener('error', failed)
      resolve(ready)
    }
    const failed = () => finish(false)
    const decode = () => {
      if (!image.complete || image.naturalWidth <= 0) {
        if (image.complete) finish(false)
        return
      }
      if (typeof image.decode !== 'function') {
        finish(true)
        return
      }
      void image.decode().then(() => finish(image.complete && image.naturalWidth > 0), failed)
    }
    const timeout = setTimeout(failed, timeoutMs)
    image.addEventListener('load', decode, { once:true })
    image.addEventListener('error', failed, { once:true })
    decode()
  })
}

async function waitForDecodedMovementFace(root: ParentNode) {
  const images = [...root.querySelectorAll('img')]
  return images.length === 0 || (await Promise.all(images.map(image => waitForDecodedImage(image)))).every(Boolean)
}

function movementFaceIsDecoded(root: ParentNode) {
  const images = [...root.querySelectorAll('img')]
  return images.length === 0 || images.every(image => image.complete && image.naturalWidth > 0)
}

function textSource(text: string): Zone {
  if (/从墓地|墓地中|墓地的/.test(text)) return 'graveyard'
  if (/从牌库|牌库中|牌库顶|牌库底/.test(text)) return 'library'
  if (/从手牌|手牌中|弃置.*手牌/.test(text)) return 'hand'
  if (/从圣物区|圣物区的/.test(text)) return 'relic'
  if (/从主宰区|主宰区的/.test(text)) return 'master'
  return 'field'
}

function publicHandAddCaption(event: ActionEvent, card: Card) {
  const otherPublicCard = (event.cards ?? []).find(candidate => candidate !== card && !candidate.hidden && candidate.name)
  const namedSources = [...`${event.text} ${event.effectText ?? ''}`.matchAll(/〈([^〉]+)〉/g)]
    .map(match => match[1])
    .filter(name => name !== card.name)
  const plainSource = event.text.match(/^([^〈〉：]{1,24}?)(?:展示|确认|将)/)?.[1]?.trim()
  const source = otherPublicCard?.name ?? namedSources[0] ?? plainSource
  return source ? `〈${card.name}〉因〈${source}〉加入手牌` : `〈${card.name}〉加入手牌`
}

function simplifiedEntryMotion() {
  return l12BattleMotionDisabled()
}

function legionEntryImpact(card: Card | undefined): { tier?: LegionEntryImpactTier; strength: number } {
  const rawTroops = card?.troops
  const troops = rawTroops == null ? card?.baseTroops : rawTroops
  // Impact is presentation-only and may use public authority data. Never infer
  // a missing value from private zones, card text, cost, or card identity.
  const strength = battlefieldImpactStrengthFromTroops(troops)
  if (!strength) return { strength:0 }
  return { tier:strength < .5 ? 'light' : strength < .85 ? 'medium' : 'heavy', strength }
}

function isLegionEntryMovement(event: ActionEvent, card: Card | undefined, from: Zone, to: Zone,
  concealed: boolean) {
  return !concealed && card?.cardType === 'legion' && to === 'field' && from !== 'field'
    && (event.type === 'play' || event.type === 'put' || event.type === 'enter')
}

function authoritativeSourceZone(event: ActionEvent, card: Card | undefined, fallback: Zone,
  batchCursor?: Map<string, VisualZone>) {
  const instanceId = card?.instanceId
  return resolveMovementSourceZone(event.originZone, instanceId, fallback,
    instanceId ? batchCursor?.get(instanceId) ?? movementClaims.zones.get(instanceId) : undefined,
    instanceId ? sourceZoneHints.get(instanceId) : undefined)
}

function movementFromEvent(event: ActionEvent, cardIndex: number, fromRect: AnchorRect, toRect: AnchorRect,
  selectedCard?: Card, batchCursor?: Map<string, VisualZone>): Movement | null {
  // Combat deaths already keep the exact battlefield visual until it reaches the
  // owner's graveyard. Do not create a second card when delayed death triggers finish.
  if (event.type === 'grave' && event.text.includes('阵亡触发已完成')) return null
  let from: Zone
  let to: Zone
  let label: string
  let sourceEvidence: MovementSourceEvidence = 'fallback'
  const sourceZone = (fallback: Zone) => {
    const resolved = authoritativeSourceZone(event, selectedCard, fallback, batchCursor)
    sourceEvidence = resolved.evidence
    return resolved.zone
  }
  if (event.type === 'disaster-reveal') {
    // Both explicit and trigger-backed reveals use the same public movement.
    // Keep it in the card-movement queue so it receives the same presentation
    // ordering as every other authoritative card action.
    from = 'disaster'; to = 'disaster'; label = '天灾翻开'
  } else if (event.type === 'reveal' && /加入手牌/.test(event.text)) {
    const revealed = (event.cards ?? []).find(card => !isMovementCardConcealed(event, card))
    if (!revealed) return null
    // Public search-hit scenes reveal a card selected from the library. Their
    // localized captions can omit the source and must not imply the battlefield.
    from = event.effectSceneId?.endsWith(':presentation:search-hit') ? 'library' : textSource(event.text)
    to = 'hand'; label = '加入手牌'
  } else if (event.type === 'library') {
    // 牌被放回牌库底部/顶部（如〈李牧〉）此前也是瞬间消失。
    from = sourceZone('field'); to = 'library'; label = '返回牌库'
  } else if (event.type === 'replacement') {
    // 规则替代离场（"以任何形式离场，改为置入所有者墓地"）此前也是瞬间消失。
    from = sourceZone('field'); to = 'graveyard'; label = '规则替代'
  } else if (event.type === 'counter-displaced' || event.type === 'counter-replaced') {
    // 被顶替/置换的反击战术此前直接从盘面消失，没有任何位移（台账 EFF-04）。
    // 服务端把离场的那张卡放在事件里，方向固定 field → graveyard。
    from = 'field'; to = 'graveyard'; label = event.type === 'counter-replaced' ? '反击置换' : '反击离场'
  } else if (event.type === 'counter-set') {
    from = 'hand'; to = 'field'; label = '盖伏'
  } else if (event.type === 'play') {
    from = sourceZone('hand'); to = event.cards?.[0]?.cardType === 'artifact' ? 'relic'
      : event.cards?.[0]?.cardType === 'legion' ? 'field' : 'center'; label = '打出'
  } else if (event.type === 'put' || event.type === 'enter') {
    const describedSource = textSource(event.text)
    from = sourceZone(describedSource === 'field' ? 'resolving' : describedSource); to = 'field'; label = '登场'
  } else if (event.type === 'move') {
    from = 'field'; to = 'field'; label = '位移'
  } else if (event.type === 'attach') {
    from = sourceZone('resolving'); to = 'attached'; label = '叠放'
  } else if (event.type === 'grave' || event.type === 'discard') {
    from = sourceZone(textSource(event.text)); to = 'graveyard'; label = event.type === 'discard' ? '弃置' : '入墓'
  } else if (event.type === 'mill') {
    from = 'library'; to = 'graveyard'; label = '弃置'
  } else if (event.type === 'return') {
    from = sourceZone(event.text.includes('从墓地') ? 'graveyard' : event.text.includes('从圣物区') ? 'relic' : 'field')
    to = event.text.includes('主宰区') ? 'master' : event.text.includes('手牌') ? 'hand' : event.text.includes('圣物区') ? 'relic' : 'library'
    label = '返回'
  } else if (event.type === 'leave') {
    // Ordinary authoritative field departures used to disappear between two
    // snapshots. Combat defeat owns its own motion layer; non-defeat costs,
    // discards, removals and replacements use this shared zone lane.
    from = sourceZone('field')
    to = leaveMovementDestination(event)
    label = /费用/.test(event.text) ? '支付费用' : '离场'
  } else return null

  const cards = event.cards ?? []
  const card = selectedCard ?? (event.type === 'move' ? cards.at(-1)
    : event.type === 'reveal' ? cards.find(candidate => !isMovementCardConcealed(event, candidate))
    : cards[0])
  const concealed = !canShowCardFace(card) || isMovementCardConcealed(event, card, from, to)
  const authoritativeFace = !concealed && isAuthoritativePublicFaceMovement(event, from, to)
  const legionEntry = isLegionEntryMovement(event, card, from, to, concealed)
  const entryImpact: { tier?:LegionEntryImpactTier; strength:number } = legionEntry
    ? legionEntryImpact(card)
    : { strength:0 }
  return {
    key: movementFactKey(event, cardIndex, card, from, to),
    sequence: event.sequence,
    playerIndex: event.playerIndex ?? props.viewerPlayerIndex,
    label,
    from,
    to,
    sourceEvidence,
    masterAnchorInstanceId: persistentMasterMovementAnchorId(event, card, from, to, props.players) ?? undefined,
    card,
    publicPlacement: event.playerPublicPlacement,
    authoritativeFace,
    concealed,
    covered: card?.hidden === true,
    fromRect,
    toRect,
    disasterReveal: event.type === 'disaster-reveal',
    disasterSimplified:event.type === 'disaster-reveal' && simplifiedEntryMotion(),
    caption: event.type === 'reveal' && card ? publicHandAddCaption(event, card) : undefined,
    attachment: event.type === 'attach',
    playedCard: event.type === 'play' && !concealed && Boolean(card?.instanceId),
    legionEntry,
    entrySimplified:legionEntry && simplifiedEntryMotion(),
    entryImpactTier:entryImpact.tier,
    entryImpactStrength:entryImpact.strength,
  }
}

function elementRect(element: Element | null): AnchorRect | null {
  // Persistent master metadata stays upright; its contained art can be smaller
  // and rotated. Land on that art's layout box rather than rotating the frame.
  if (element?.matches('[data-l12-persistent-card-zone]'))
    element = element.querySelector('.master-art') ?? element
  if (!(element instanceof HTMLElement)) return null
  const rect = viewportLayoutRect(element)
  if (rect.width <= 0 || rect.height <= 0) return null
  return {
    x: rect.left + rect.width / 2,
    y: rect.top + rect.height / 2,
    width: rect.width,
    height: rect.height,
  }
}
function cardElementInZone(instanceId: string | undefined, zone: Zone, masterAnchorInstanceId?: string) {
  if (!instanceId) return null
  const root = document.querySelector('[data-l12-game-stage]')
  const anchorId = zone === 'master' && masterAnchorInstanceId ? masterAnchorInstanceId : instanceId
  const boardMatches = [...(root?.querySelectorAll(`[data-card-instance-id="${CSS.escape(anchorId)}"]`) ?? [])]
  // Graveyard readers are independent of the pile on the physical board.
  return boardMatches.find(element => element.closest('[data-l12-zone]')?.getAttribute('data-l12-zone') === zone) ?? null
}
function attachmentElement(instanceId?: string) {
  if (!instanceId) return null
  const root = document.querySelector('[data-l12-game-stage]')
  return [...(root?.querySelectorAll<HTMLElement>('[data-attached-card-instance-ids]') ?? [])]
    .find(element => (element.dataset.attachedCardInstanceIds ?? '').split(/\s+/).includes(instanceId)) ?? null
}
function disasterDestinationElement() {
  const root = document.querySelector('[data-l12-battle-layout]')
  const targets = root?.querySelectorAll<HTMLElement>('button.current-disaster-card[data-l12-zone="disaster"]')
  return targets?.length === 1 ? targets[0] ?? null : null
}
function destinationElement(movement: Movement) {
  return movement.disasterReveal ? disasterDestinationElement()
    : movement.attachment ? attachmentElement(movement.card?.instanceId)
    : cardElementInZone(movement.card?.instanceId, movement.to, movement.masterAnchorInstanceId)
}
function authorityVisibilityElement(movement: Movement) {
  // The latest snapshot can already contain a later migration of this same
  // entity. Own its current physical pixels while flying through an interim
  // zone; destination geometry still follows this event's original endpoint.
  const instanceId = movement.card?.instanceId
  const current = instanceId ? document.querySelector<HTMLElement>(
    `[data-l12-game-stage] [data-card-instance-id="${CSS.escape(instanceId)}"]`) : null
  return current ?? destinationElement(movement)
}
function elementRotation(element: Element | null) {
  return element?.classList.contains('tapped') ? 90 : 0
}
function zoneElement(zone: Zone, playerIndex: number) {
  if (zone === 'center' || zone === 'attached') return null
  const root = document.querySelector('[data-l12-game-stage]')
  if (zone === 'disaster') return root?.querySelector('[data-l12-zone="disaster"]') ?? null
  return root?.querySelector(`[data-player-index="${playerIndex}"][data-l12-zone="${zone}"]`)
    ?? root?.querySelector(`[data-player-index="${playerIndex}"] [data-l12-zone="${zone}"]`)
    ?? null
}

function publicSourceHolder(zone: Zone, playerIndex: number) {
  const sourceZone = zoneElement(zone, playerIndex)
  if (!(sourceZone instanceof HTMLElement)) return null
  // Spectator hands expose count-only card backs. Clone only that already
  // public pixel source; never synthesize the newly public event face while it
  // is still standing in for an unknown private hand instance.
  if (zone === 'hand') return [...sourceZone.querySelectorAll<HTMLElement>(':scope > .card-back')].at(-1) ?? null
  // The visible graveyard pile is a public face, not a generic back. It stays
  // in the board through the pre-update capture even when a teleported public
  // GraveyardOverlay child has already reconciled its card list.
  if (zone === 'graveyard') return sourceZone.querySelector<HTMLElement>('.pile-card')
  return sourceZone.querySelector<HTMLElement>('.card-back')
}
function genericPublicSourceGhost(zone: Zone) {
  const ghost = document.createElement('div')
  ghost.className = zone === 'graveyard' ? 'pile-card card-back' : 'card-back'
  ghost.setAttribute('aria-hidden', 'true')
  return ghost
}
function disasterPublicSourceGhost() {
  const ghost = document.createElement('span')
  ghost.className = 'disaster-reveal-card'
  const back = document.createElement('img')
  back.className = 'disaster-reveal-back'
  back.src = '/assets/l12/card-back-disaster-v3.webp'
  back.alt = ''
  ghost.appendChild(back)
  return ghost
}
function fallbackRect(zone: Zone, playerIndex: number): AnchorRect {
  const { width: innerWidth, height: innerHeight } = visibleViewport()
  if (zone === 'center') return { x: innerWidth / 2, y: innerHeight / 2, width: 72, height: 101 }
  const mine = playerIndex === props.viewerPlayerIndex
  const x = zone === 'library' || zone === 'graveyard' ? innerWidth * .9 : zone === 'relic' ? innerWidth * .12 : innerWidth * .5
  const y = zone === 'hand' ? innerHeight * (mine ? .92 : .08) : innerHeight * (mine ? .68 : .32)
  return { x, y, width: 72, height: 101 }
}
function resolveRect(zone: Zone, playerIndex: number, instanceId?: string) {
  return elementRect(zone === 'attached' ? attachmentElement(instanceId) : cardElementInZone(instanceId, zone))
    ?? elementRect(zoneElement(zone, playerIndex)) ?? fallbackRect(zone, playerIndex)
}

// Director zones are virtual piles on a 16:9 stage, not the short text counters.
// Always use the stage belonging to this instance, including during a desk switch.
const directorClip = ref<HTMLElement | null>(null)
function directorAnchor(zone: Zone, owner: number): AnchorRect | null {
  if (!props.director || (zone !== 'hand' && zone !== 'library' && zone !== 'graveyard')) return null
  const rect = presentationRoot.value?.closest('[data-l12-game-stage]')
    ?.querySelector(`[data-director-anchor="${zone}"][data-director-owner="${owner}"]`)?.getBoundingClientRect()
  if (!rect?.width || !rect.height) return null
  return { x:rect.x + rect.width / 2, y:rect.y + rect.height / 2, width:rect.width, height:rect.height }
}

// The initial owner is visible before its flight starts. Size it once, in
// portrait coordinates, even when the anchor is a whole hand or a pile.
// A tapped card rotates around this same box, never around its bounding box.
function flightCardRect(rect: AnchorRect, director = false): AnchorRect {
  const fit = Math.min(rect.width, rect.height * 5 / 7)
  const width = director ? Math.max(48, fit) : fit > 0 ? Math.min(110, fit) : 48
  return { ...rect, width, height:width * 7 / 5 }
}

function fitScale(box: AnchorRect, card: Pick<AnchorRect, 'width' | 'height'>, min: number, max: number) {
  const scale = Math.min(box.width / card.width, box.height / card.height)
  return Math.max(min, Math.min(max, scale))
}

// Keep the public timing, easing and shadows, but project every pose into 2D.
// Different x/y scales or a perspective transform distort a rotating card.
function directorFlight(m: Movement, poses: Keyframe[]) {
  const start = m.fromRect, end = m.toRect
  const angle = m.toRotation ?? 0, from = m.fromRotation ?? 0
  const dx = end.x - start.x, dy = end.y - start.y
  const size = flightCardRect(end, true).width / start.width
  const pose = (x:number, y:number, scale:number, rotation:number) => entryTransform(x, y, scale, rotation)
  const landing = (factor = 1, lift = 0) => pose(dx, dy - lift, size * factor, angle)
  const focus = legionEntryFocusRect()
  const zoom = Math.max(focus.width / start.width, size * 1.12)
  for (const [index, frame] of poses.entries()) {
    const at = frame.offset ?? (index ? 1 : 0)
    if (!index) frame.transform = pose(0, 0, 1, from)
    else if (at === .5) frame.transform = pose(dx / 2, dy / 2 - Math.min(40, Math.hypot(dx,dy) * .08),
      (1 + size) / 2, (from + angle) / 2 + Math.max(-3, Math.min(3, dx * .01)))
    else if (at < .6) frame.transform = pose(focus.x - start.x, focus.y - start.y, zoom * (at === .3 ? .96 : 1), 0)
    else if (at === .65) frame.transform = landing(1.08, (72 + m.entryImpactStrength * 48) * end.width / 108)
    else if (at === .82) frame.transform = landing(1 - m.entryImpactStrength * .035)
    else frame.transform = landing(at === .88 ? .985 : 1)
  }
}

function legionEntryFocusRect(): AnchorRect {
  // Every anchor used by this layer is expressed in the logical landscape
  // canvas. On a rotated portrait device the Teleport host performs the one
  // physical rotation; applying another x/y swap here would create drift.
  const viewport = visibleViewport()
  const width = Math.max(96, Math.min(132, viewport.width * .12, viewport.height * .28))
  return { x:viewport.width / 2, y:viewport.height / 2, width, height:width * 7 / 5 }
}

function disasterRevealFocusRect(): AnchorRect {
  // Anchors stay in the logical landscape canvas. Keep the horizontal 8:5
  // reveal fully inside low-height phones as well as wide desktop boards.
  const viewport = visibleViewport()
  const width = Math.max(180, Math.min(360, viewport.width * .42, viewport.height * .72))
  return { x:viewport.width / 2, y:viewport.height / 2, width, height:width * 5 / 8 }
}

// Keep the transform list identical between keyframes. A perspective matrix
// also projects the translation, which shears the face on long diagonal moves.
function entryTransform(dx: number, dy: number, scale: number, rotation: number) {
  return `translate3d(${dx}px,${dy}px,0) scale(${scale}) rotate(${rotation}deg)`
}

function legionEntryFrames(movement: Movement): Keyframe[] {
  const source = movement.fromRect
  const target = movement.toRect
  const focus = legionEntryFocusRect()
  if (movement.stage) {
    const span = cutInWidth(visibleViewport())
    focus.x += span * .267
    focus.width = span * .209
    focus.height = focus.width * 1.4
  }
  const centerDx = focus.x - source.x
  const centerDy = focus.y - source.y
  const targetDx = target.x - source.x
  const targetDy = target.y - source.y
  const focusScale = fitScale(focus, source, .45, movement.stage ? 6 : 2.4)
  const targetScale = fitScale(target, source, .45, 1.8)
  const impact = movement.entryImpactStrength
  const impactScale = 1 - impact * .035
  const lift = 72 + impact * 48
  const raisedScale = targetScale * (1 + impact * .08)
  return [
    { transform:entryTransform(0, 0, 1, movement.fromRotation ?? 0), opacity:1, offset:0 },
    { transform:entryTransform(centerDx, centerDy, focusScale * .96, 0), opacity:1,
      easing:'cubic-bezier(.22, 1, .36, 1)', offset:.30 },
    { transform:entryTransform(centerDx, centerDy, focusScale, 0), opacity:1, offset:.40 },
    { transform:entryTransform(centerDx, centerDy, focusScale, 0), opacity:1,
      easing:'cubic-bezier(.2,.8,.3,1)', offset:.55 },
    { transform:entryTransform(targetDx, targetDy - lift, raisedScale, movement.toRotation ?? 0), opacity:1,
      filter:'drop-shadow(0 34px 22px rgba(0,0,0,.42))',
      easing:'cubic-bezier(.55,0,.9,.45)', offset:.65 },
    { transform:entryTransform(targetDx, targetDy, targetScale * impactScale, movement.toRotation ?? 0), opacity:1,
      filter:'drop-shadow(0 2px 3px rgba(0,0,0,.78))', offset:.82 },
    { transform:entryTransform(targetDx, targetDy, targetScale, movement.toRotation ?? 0),
      filter:'drop-shadow(0 8px 10px rgba(0,0,0,.72))', opacity:1, offset:.92 },
    { transform:entryTransform(targetDx, targetDy, targetScale, movement.toRotation ?? 0),
      filter:'drop-shadow(0 8px 10px rgba(0,0,0,.72))', opacity:1, offset:1 },
  ]
}

function playedCardFrames(movement: Movement): Keyframe[] {
  const source = movement.fromRect
  const target = movement.toRect
  const focus = legionEntryFocusRect()
  const centerDx = focus.x - source.x
  const centerDy = focus.y - source.y
  const targetDx = target.x - source.x
  const targetDy = target.y - source.y
  const focusScale = fitScale(focus, source, .45, 2.4)
  const targetScale = fitScale(target, source, .45, 1.8)
  return [
    { transform:entryTransform(0, 0, 1, movement.fromRotation ?? 0), opacity:1, offset:0 },
    { transform:entryTransform(centerDx, centerDy, focusScale, 0), opacity:1,
      filter:'drop-shadow(0 18px 14px rgba(0,0,0,.54))', easing:'cubic-bezier(.2,.72,.2,1)', offset:.36 },
    { transform:entryTransform(centerDx, centerDy, focusScale, 0), opacity:1,
      filter:'drop-shadow(0 18px 14px rgba(0,0,0,.54))', offset:.58 },
    { transform:entryTransform(targetDx, targetDy, targetScale * .985, movement.toRotation ?? 0), opacity:1, filter:'drop-shadow(0 2px 3px rgba(0,0,0,.78))', offset:.88 },
    { transform:entryTransform(targetDx, targetDy, targetScale, movement.toRotation ?? 0),
      opacity:1, filter:'drop-shadow(0 8px 10px rgba(0,0,0,.72))', offset:1 },
  ]
}

function disasterRevealFrames(movement: Movement): Keyframe[] {
  const source = movement.fromRect
  const target = movement.toRect
  const focus = disasterRevealFocusRect()
  const centerDx = focus.x - source.x
  const centerDy = focus.y - source.y
  const targetDx = target.x - source.x
  const targetDy = target.y - source.y
  const sourceScale = fitScale(source, focus, .12, 1.2)
  const targetScale = fitScale(target, focus, .12, 1.2)
  if (movement.disasterSimplified) return [
    { transform:entryTransform(0, 0, sourceScale, 0), opacity:1 },
    { transform:entryTransform(targetDx, targetDy, targetScale, 0), opacity:1 },
  ]
  if (movement.stage) return [
    { transform:entryTransform(centerDx, centerDy, 1, 0), opacity:0, offset:0 },
    { transform:entryTransform(centerDx, centerDy, 1, 0), opacity:0, offset:.55 },
    { transform:entryTransform(centerDx, centerDy, 1, 0), opacity:1, offset:.645 },
    { transform:entryTransform(centerDx, centerDy, 1, 0), opacity:1, offset:.79,
      easing:'cubic-bezier(.54,0,.22,1)' },
    { transform:entryTransform(targetDx, targetDy, targetScale, 0), opacity:1, offset:1 },
  ]
  return [
    { transform:entryTransform(0, 0, sourceScale, 0), opacity:1, offset:0 },
    { transform:entryTransform(centerDx, centerDy, .96, 0), opacity:1,
      easing:'cubic-bezier(.22, 1, .36, 1)', offset:.26 },
    { transform:entryTransform(centerDx, centerDy, 1, 0), opacity:1, offset:.38 },
    { transform:entryTransform(centerDx, centerDy, 1, 0), opacity:1,
      easing:'cubic-bezier(.4,0,1,1)', offset:.72 },
    { transform:entryTransform(targetDx, targetDy, targetScale * 1.04, 0),
      opacity:1, offset:.90 },
    { transform:entryTransform(targetDx, targetDy, targetScale, 0), opacity:1, offset:1 },
  ]
}

// Reservations enter the active queue one at a time. Size a hand-to-field
// flight from the delivered facts, before awaiting the first reservation.
// Never compress an opponent's reveal, a mixed batch or a guessed origin.
function compactEntryFlight(drafts: { event: ActionEvent; draft: Movement }[], fresh: ActionEvent[],
  viewer: number, speed: typeof audioPreferences.animation) {
  if (speed === 'standard' || !drafts.length || drafts.length !== fresh.length) return
  if (!drafts.every(({ event, draft }, index) => fresh[index] === event && event.playerIndex === viewer
    && !event.effectSceneId && draft.legionEntry && !draft.concealed && !draft.covered
    && draft.from === 'hand' && draft.sourceEvidence !== 'fallback' && draft.card?.instanceId)) return
  const count = drafts.length
  if (speed === 'off') return count === 1 ? 140 : count === 2 ? 100 : 80
  return count === 1 ? 330 : count === 2 ? 155 : 100
}

// Both seats receive the same public hand-to-field play. A hidden hand
// origin on the other seat is safe only after entryMovementTransactionKey
// has verified the public play contract. Never shorten a separate reveal.
function ordinaryPlayFlight(drafts: { event: ActionEvent; draft: Movement }[], fresh: ActionEvent[],
  activePlayer: number | undefined, speed: typeof audioPreferences.animation) {
  if (activePlayer === undefined || (speed !== 'fast' && speed !== 'off')
    || drafts.length !== 1 || fresh.length !== 1) return
  const { event, draft } = drafts[0]!
  if (event !== fresh[0] || event.type !== 'play' || event.playerIndex !== activePlayer
    || event.playerLogTiming !== 'enter' || event.effectSceneId || !draft.entryTransactionKey
    || !draft.legionEntry || draft.concealed || draft.covered || !draft.card?.instanceId
    || draft.from !== 'hand' || draft.to !== 'field' || event.cards?.length !== 1
    || event.cards[0]?.instanceId !== draft.card.instanceId) return
  return speed === 'fast' ? 190 : 80
}

// A batch can contain several log facts but only one public play. Keep its
// full flight and all reading time. Only ask for an earlier queue check;
// the coordinator still requires a sole prepared owner and no active slot.
function mixedEntryWake(drafts: { event: ActionEvent; draft: Movement }[], fresh: ActionEvent[],
  activePlayer: number | undefined, speed: typeof audioPreferences.animation) {
  if (speed !== 'fast' || activePlayer === undefined || drafts.length !== 1 || fresh.length < 2) return false
  const { event, draft } = drafts[0]!
  return fresh.includes(event) && event.type === 'play' && event.playerIndex === activePlayer
    && event.playerLogTiming === 'enter' && !!draft.entryTransactionKey && !!draft.legionEntry
    && !draft.concealed && !draft.covered && draft.from === 'hand' && draft.to === 'field'
    && !!draft.card?.instanceId && event.cards?.length === 1 && event.cards[0]?.instanceId === draft.card.instanceId
}

// Count DOM preparation and image wait against the live entry budget.
// Never catch up by skipping the visible handoff. Standard, replay, mixed
// batches and responses have no ordinaryPlayStartedAt and keep their timing.
function remainingEntryFlight(nominal: number, elapsed: number, preparedPublicFace = false, socketWaitMs = 0) {
  if (!Number.isFinite(elapsed) || elapsed <= 0) return nominal
  // Reserve time for the authority round trip and the first and last
  // frames. Off mode keeps the shorter direct transfer, without impact.
  const minimum = nominal === 80 ? 50 : 80
  // Only a revealed generic hand back paid for preparing a new public face.
  // Keep the original flight cap and minimum. Other entry paths preserve their budget.
  const offBudget = preparedPublicFace ? 100 : 150
  // Reserve the usual 40 ms for a local round trip. Only the fast live
  // entry may absorb additional observed wait, down to its visible minimum.
  const credit = nominal === 190 && Number.isFinite(socketWaitMs)
    ? Math.max(0, Math.floor(socketWaitMs) - 40) : 0
  const budget = nominal === 80 ? offBudget : nominal - credit
  return Math.max(minimum, Math.min(nominal, budget - Math.floor(elapsed)))
}

function allowCutIn() {
  return !props.director && !props.synchronizing && !props.paused && !props.prompts.length
    && audioPreferences.animation === 'standard' && (props.playbackSpeed ?? 1) <= 1
    && !document.hidden && !(navigator as Navigator & { connection?: { saveData?: boolean } }).connection?.saveData
}

function movementDuration(movement: Movement) {
  if (movement.disasterReveal)
    return movement.disasterSimplified ? replayDuration(130, 80, 60) : replayDuration(1040, 520, 260)
  if (movement.legionEntry) {
    // 有登场弹窗的军团原先只有 130ms，玩家看起来等于"没有动画"；提到肉眼可辨的时长。
    if (movement.effectiveFlightMs !== undefined) return movement.effectiveFlightMs
    if (movement.compactFlightMs !== undefined) return movement.compactFlightMs
    if (movement.entrySimplified) return replayDuration(320, 200, 140)
    return replayDuration(820, 320, 160)
  }
  if (movement.playedCard) return replayDuration(520, 260, 140)
  // 积压时进一步压缩单段时长：位移层仍是单 active 槽（EFF-11 未做），
  // 连抽/连弃多张时靠这个把串行总时长压住，而不是让玩家等 N×500 ms。
  const queueScale = queue.length >= 3 ? .62 : queue.length >= 2 ? .8 : 1
  if (!movement.sourceGhost) return Math.round(replayDuration(440, 180, 100) * queueScale)
  const distance = Math.hypot(movement.toRect.x - movement.fromRect.x, movement.toRect.y - movement.fromRect.y)
  return Math.round(replayDuration(Math.round(Math.min(500, Math.max(340, 320 + distance * .16))), 180, 100) * queueScale)
}

const motionStyle = computed(() => {
  if (!active.value) return {}
  const start = active.value.fromRect
  const finish = active.value.toRect
  const templateCard = { width:72, height:100.8 }
  const toScale = fitScale(finish, templateCard, .55, 1.45)
  const style: Record<string, string> = {
    '--move-from-x': `${start.x}px`,
    '--move-from-y': `${start.y}px`,
    '--move-to-x': `${finish.x}px`,
    '--move-to-y': `${finish.y}px`,
    '--move-from-scale': `${fitScale(start, templateCard, .55, 1.45)}`,
    '--move-to-scale': `${toScale}`,
    '--move-contact-scale': `${toScale * .97}`,
    '--move-flight-contact-scale': `${toScale * .98}`,
    '--move-duration': `${movementDuration(active.value)}ms`,
    '--move-from-rotation': `${active.value.fromRotation ?? 0}deg`,
    '--move-to-rotation': `${active.value.toRotation ?? 0}deg`,
  }
  if (active.value.legionEntry) {
    const focus = legionEntryFocusRect()
    const impact = active.value.entryImpactStrength
    style['--move-center-x'] = `${focus.x}px`
    style['--move-center-y'] = `${focus.y}px`
    style['--move-center-scale'] = `${Math.max(.55, Math.min(1.85, focus.width / 72))}`
    style['--move-impact-scale'] = `${toScale * (1 - impact * .035)}`
    style['--move-drop-lift'] = `${72 + impact * 48}px`
    style['--move-raised-scale'] = `${toScale * (1 + impact * .08)}`
    style['--entry-impact-strength'] = `${impact}`
    style['--entry-impact-opacity'] = `${.28 + impact * .42}`
    style['--entry-impact-mid-scale'] = `${.68 + impact * .12}`
    style['--entry-impact-end-scale'] = `${1.08 + impact * .42}`
  }
  if (active.value.playedCard) {
    const focus = legionEntryFocusRect()
    style['--move-center-x'] = `${focus.x}px`
    style['--move-center-y'] = `${focus.y}px`
    style['--move-center-scale'] = `${Math.max(.55, Math.min(1.85, focus.width / 72))}`
  }
  return style
})

let activeGhostWrapper: HTMLElement | null = null
let activeGhostAnimation: Animation | null = null

function formatMovementAnimationClockValue(value: unknown): string {
  if (value === null) return 'null'
  if (value === undefined) return 'undefined'
  return typeof value === 'number' && Number.isFinite(value)
    ? String(Math.round(value * 10) / 10)
    : String(value)
}

// A single live fast play has no reading or response interval. Give a
// pending flight a start on the first visible frame. If the timeline was
// unavailable, retain the normal second-frame recovery and the safety timer.
function scheduleMovementStartRecovery(movement: Movement, animation: Animation,
  speed: typeof audioPreferences.animation, recover: () => void, frame = requestAnimationFrame) {
  frame(() => {
    if (speed === 'fast' && movement.ordinaryPlayStartedAt !== undefined
      && movement.compactFlightMs === 190 && animation.startTime === null) {
      recover()
      if (animation.startTime !== null) return
    }
    frame(recover)
  })
}

function restorePendingMovementAnimationStart(animation: Animation, timelineTime: number | null): boolean {
  if (animation.startTime !== null || timelineTime === null || !Number.isFinite(timelineTime)) return false
  try {
    // Web Animations normally leaves startTime unresolved until its ready task.
    // If that task is still pending after visible frames, anchor it to the active document timeline.
    animation.startTime = timelineTime
    return animation.startTime !== null
  } catch {
    return false
  }
}
function revealTarget(movement: Movement | null = active.value) {
  movement?.destinationObserver?.disconnect()
  if (!movement) return
  movement.destinationObserver = undefined
  releaseCardTarget(movement)
}
// The holder's show() already covered the current node synchronously.
// Share only observation, never the individual card visibility leases.
const destinationObservers = new WeakMap<HTMLElement, {
  observer: MutationObserver
  movements: Set<Movement>
}>()
function observeDestination(movement: Movement) {
  const root = document.querySelector('[data-l12-game-stage]')
  if (movement.destinationObserver?.root === root) return
  movement.destinationObserver?.disconnect()
  movement.destinationObserver = undefined
  if (!(root instanceof HTMLElement) || typeof MutationObserver === 'undefined') return
  const lease = destinationObservers.get(root) ?? createDestinationObserver(root)
  lease.movements.add(movement)
  movement.destinationObserver = {
    root,
    disconnect() {
      if (!lease.movements.delete(movement) || lease.movements.size) return
      lease.observer.disconnect()
      destinationObservers.delete(root)
    },
  }
}
function createDestinationObserver(root: HTMLElement) {
  const movements = new Set<Movement>()
  const coverCurrent = (records: MutationRecord[]) => {
    // A text-only child list cannot add/remove a holder, replace its face
    // or change its identity. Attribute-only slot reuse must still wake us.
    if (!records.some(record => record.type === 'attributes'
      || Array.from(record.addedNodes).some(node => node.nodeType === Node.ELEMENT_NODE)
      || Array.from(record.removedNodes).some(node => node.nodeType === Node.ELEMENT_NODE))) return
    // One delivery sees one DOM revision. Rebuild on every delivery and
    // retain the first physical match, just like document.querySelector.
    const byId = movements.size > 1 ? new Map<string, Element>() : null
    if (byId) {
      for (const element of document.querySelectorAll('[data-l12-game-stage] [data-card-instance-id]')) {
        const id = element.getAttribute('data-card-instance-id')
        if (id && !byId.has(id)) byId.set(id, element)
      }
    }
    for (const movement of movements) {
      if (byId) {
        const target = byId.get(movement.card?.instanceId ?? '') ?? destinationElement(movement)
        if (target instanceof HTMLElement) coverTarget(movement, target)
      } else {
        const destination = authorityVisibilityElement(movement)
        if (destination instanceof HTMLElement) coverTarget(movement, destination)
      }
    }
  }
  const observer = new MutationObserver(coverCurrent)
  observer.observe(root, { childList:true, subtree:true, attributes:true,
    attributeFilter:['data-card-instance-id'] })
  const group = { observer, movements }
  destinationObservers.set(root, group)
  return group
}
function coverTarget(movement: Movement, target: HTMLElement) {
  coverCardTarget(movement, target)
}

function cleanupEntryImpact(movement: Movement) {
  movement.entrySceneImpact?.cancel()
  movement.entrySceneImpact = undefined
  if (movement.entryImpactAnimation) {
    movement.entryImpactAnimation.onfinish = null
    movement.entryImpactAnimation.oncancel = null
    movement.entryImpactAnimation.cancel()
    movement.entryImpactAnimation = undefined
  }
  movement.entryImpactNode?.remove()
  movement.entryImpactNode = undefined
}

function readEntryBoard(board: HTMLElement) {
  const rect = viewportLayoutRect(board)
  const width = board.offsetWidth
  return { board, middle:rect.top + rect.height / 2, scale:width > 0 ? rect.width / width : 1 }
}

function prepareEntryBoard(movement: Movement) {
  if (!movement.legionEntry || movement.entrySimplified || !movement.entryImpactTier || movement.entrySceneImpact) return
  const board = presentationRoot.value?.closest<HTMLElement>('[data-l12-game-board]')
  if (board) return readEntryBoard(board)
}

function startEntryBoardImpact(movement: Movement, duration: number, measured?: ReturnType<typeof readEntryBoard>) {
  if (!movement.legionEntry || movement.entrySimplified || !movement.entryImpactTier) return
  const board = presentationRoot.value?.closest<HTMLElement>('[data-l12-game-board]')
  if (!board) return
  movement.entrySceneImpact?.cancel()
  const { middle, scale } = measured?.board === board && !movement.entrySceneImpact ? measured : readEntryBoard(board)
  const direction: -1 | 1 = movement.toRect.y < middle ? -1 : 1
  const anchor = movement.coveredTarget ?? cardElementInZone(movement.card?.instanceId, 'field')
  movement.entrySceneImpact = startBattlefieldImpact({
    root:board, anchor, playerIndex:movement.playerIndex, strength:movement.entryImpactStrength,
    direction, duration, contactOffset:.82, transactionKey:movement.key,
    followers:movement.holderWrapper ? [{ element:movement.holderWrapper, scale }] : undefined,
  })
}

function createEntryImpactNode(movement: Movement) {
  if (!movement.legionEntry || movement.entrySimplified || !movement.entryImpactTier) return null
  const node = document.createElement('span')
  node.dataset.entryImpact = movement.entryImpactTier
  node.setAttribute('aria-hidden', 'true')
  Object.assign(node.style, {
    position:'absolute', inset:'-18%', zIndex:'0', borderRadius:'50%', pointerEvents:'none', opacity:'0',
    border:'1px solid #f6d891', boxShadow:'0 0 10px #e5b55d88,inset 0 0 6px #f1cb7144',
    transform:'scale(.45)', transformOrigin:'center', willChange:'transform, opacity',
  })
  movement.entryImpactNode = node
  return node
}

function startEntryImpact(movement: Movement, duration: number, measured?: ReturnType<typeof readEntryBoard>) {
  startEntryBoardImpact(movement, duration, measured)
  const node = movement.entryImpactNode
  if (!node || movement.entrySimplified || movement.entryImpactStrength <= 0) return
  const strength = movement.entryImpactStrength
  movement.entryImpactAnimation = node.animate([
    { opacity:0, transform:'scale(.45)', offset:0 },
    { opacity:0, transform:'scale(.45)', offset:.66 },
    { opacity:.28 + strength * .42, transform:`scale(${.68 + strength * .12})`, offset:.78 },
    { opacity:0, transform:`scale(${1.08 + strength * .42})`, offset:1 },
  ], { duration, easing:'linear', fill:'forwards' })
}

function disposeMovementHolder(movement: Movement) {
  cleanupEntryImpact(movement)
  if (movement.presentationReservation) movement.presentationReservation.cancel()
  else movement.visualOwner?.dispose()
}

// 注意：准备阶段绝不能 await paused（弹窗）。事件领取是一次性的，挂起准备会与批次门叠加
// 导致位移永久丢失；paused 只应延迟播放（协调器 pump + showNext 已负责）。

function createMovementHolder(movement: Movement, sourceGhost: HTMLElement) {
  const host = directorClip.value ?? landscapeTeleportElement()
  if (!host) return false
  const needsBack = movement.sourceWasGenericBack || !movementFaceIsDecoded(sourceGhost)
  sourceGhost.classList.remove('tapped', 'selected')
  sourceGhost.dataset.l12ZoneAnimationFace = 'true'
  Object.assign(sourceGhost.style, {
    width: '100%', height: '100%', margin: '0', transform: 'none', transition: 'none',
    visibility: 'visible', pointerEvents: 'none',
    border: '0', outline: 'none', boxShadow: 'none',
    background: needsBack ? "center / cover url('/assets/l12/card-back-official-v3.webp')" : 'transparent',
  })
  sourceGhost.removeAttribute('id')
  sourceGhost.removeAttribute('data-card-instance-id')
  sourceGhost.querySelectorAll('[id]').forEach(node => node.removeAttribute('id'))
  sourceGhost.querySelectorAll('[data-card-instance-id]').forEach(node => node.removeAttribute('data-card-instance-id'))
  const source = movement.fromRect
  const disasterFocus = movement.disasterReveal ? disasterRevealFocusRect() : null
  const holderWidth = disasterFocus?.width ?? source.width
  const holderHeight = disasterFocus?.height ?? source.height
  dbgStep(`holder ${movement.from}>${movement.to} ${Math.round(holderWidth)}x${Math.round(holderHeight)}`)

  const wrapper = document.createElement('div')
  wrapper.className = movement.disasterReveal
    ? 'l12-zone-flight-ghost l12-disaster-reveal-holder'
    : 'l12-zone-flight-ghost'
  wrapper.dataset.movementKey = movement.key
  wrapper.dataset.movementInstanceId = movement.card?.instanceId ?? ''
  wrapper.dataset.movementFrom = movement.from
  wrapper.dataset.movementTo = movement.to
  wrapper.dataset.movementFromX = `${source.x}`
  wrapper.dataset.movementFromY = `${source.y}`
  if (movement.disasterReveal) {
    wrapper.dataset.disasterReveal = 'true'
    wrapper.dataset.disasterMotion = movement.disasterSimplified ? 'handoff' : 'center-hold'
    wrapper.dataset.uiContract = 'authoritative-zone-card-movement'
  }
  if (movement.legionEntry) {
    wrapper.dataset.entryPresentation = 'legion-center-land'
    if (movement.entryImpactTier) wrapper.dataset.entryImpactTier = movement.entryImpactTier
    wrapper.style.setProperty('--entry-impact-strength', `${movement.entryImpactStrength}`)
  }
  Object.assign(wrapper.style, {
    position: 'fixed', left: `${source.x - holderWidth / 2}px`, top: `${source.y - holderHeight / 2}px`,
    width: `${holderWidth}px`, height: `${holderHeight}px`, zIndex: '902', pointerEvents: 'none',
    // A descendant may override inherited visibility, and the flight animates
    // opacity itself. Clip all prepared pixels until this owner is shown.
    visibility: 'hidden', clipPath: 'inset(50%)', transformOrigin: 'center', willChange: 'transform, opacity',
    transform: disasterFocus
      ? `scale(${fitScale(source, disasterFocus, .12, 1.2)})`
      : `rotate(${movement.fromRotation ?? 0}deg)`,
    filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))',
  })
  if (movement.disasterReveal) wrapper.style.setProperty('--move-duration', `${movementDuration(movement)}ms`)
  const impactNode = createEntryImpactNode(movement)
  if (impactNode) wrapper.appendChild(impactNode)
  sourceGhost.style.position = 'relative'
  sourceGhost.style.zIndex = '1'
  wrapper.appendChild(sourceGhost)
  if (movement.caption) {
    const caption = document.createElement('span')
    caption.className = 'l12-zone-flight-caption'
    caption.textContent = movement.caption
    Object.assign(caption.style, {
      position: 'absolute', left: '50%', bottom: 'calc(100% + 7px)', transform: 'translateX(-50%)',
      width: 'max-content', maxWidth: '240px', padding: '3px 7px', border: '1px solid #8cc6d2',
      background: 'rgba(7,16,20,.94)', color: '#eef6f5', fontSize: '12px', lineHeight: '1.35',
      whiteSpace: 'normal', textAlign: 'center', overflowWrap: 'anywhere',
    })
    wrapper.appendChild(caption)
  }
  host.appendChild(wrapper)
  movement.holderWrapper = wrapper
  const owner: PreparedVisualOwner = {
    show: () => {
      const destination = authorityVisibilityElement(movement)
      if (destination instanceof HTMLElement) coverTarget(movement, destination)
      observeDestination(movement)
      wrapper.style.clipPath = 'none'
      wrapper.style.visibility = 'visible'
    },
    hide: () => {
      wrapper.style.clipPath = 'inset(50%)'
      wrapper.style.visibility = 'hidden'
      revealTarget(movement)
    },
    dispose: () => {
      movement.stage?.remove()
      cleanupEntryImpact(movement)
      revealTarget(movement)
      wrapper.remove()
      if (movement.holderWrapper === wrapper) movement.holderWrapper = undefined
      if (movement.visualOwner === owner) movement.visualOwner = undefined
      if (!movement.visualOwner) pendingMovementHolders.delete(movement)
    },
  }
  movement.visualOwner = owner
  pendingMovementHolders.add(movement)
  movement.presentationReservation?.prepareVisualOwner(owner)
  return true
}

function stampMovementLandingGeometry(movement: Movement) {
  const wrapper = movement.holderWrapper
  if (!wrapper) return
  wrapper.dataset.movementToX = `${movement.toRect.x}`
  wrapper.dataset.movementToY = `${movement.toRect.y}`
  wrapper.dataset.movementToWidth = `${movement.toRect.width}`
  wrapper.dataset.movementToHeight = `${movement.toRect.height}`
  wrapper.dataset.movementToRotation = `${movement.toRotation ?? 0}`
}

function showNext() {
  if (active.value || props.paused || queue.length === 0) {
    if (queue.length > 0 || active.value) dbgStep(`blocked a=${active.value ? 1 : 0} p=${props.paused ? 1 : 0} q=${queue.length}`)
    return
  }
  active.value = queue.shift() ?? null
  if (!active.value) return
  const movement = active.value
  if (movement.ordinaryPlayStartedAt !== undefined && movement.compactFlightMs !== undefined)
    movement.effectiveFlightMs ??= remainingEntryFlight(movement.compactFlightMs,
      performance.now() - movement.ordinaryPlayStartedAt,
      Boolean(movement.sourceWasGenericBack && movement.preparedFaceGhost),
      movement.compactFlightMs === 190 ? props.readEntryWait?.() : 0)
  dbgStep(`START ${movement.from}>${movement.to} ghost=${movement.sourceGhost ? 1 : 0}`)
  activeEventFaceReady.value = false
  const presentationKey = movement.key
  const presentationSequence = movement.sequence
  const presentationGeneration = viewportGeneration
  const preparationToken = ++activePreparationToken
  const ownsActivePresentation = () => active.value?.key === presentationKey
    && viewportGeneration === presentationGeneration
    && activePreparationToken === preparationToken
  const registerStartedPresentation = (movement: Movement) => {
    if (movement.entryTransactionKey)
      props.sequenceCoordinator.registerEntryMovementTransaction(movement.entryTransactionKey)
    props.sequenceCoordinator.registerPresentationFact(presentationSequence)
  }
  notifyBusy()
  const coverDestination = () => {
    if (!ownsActivePresentation()) return false
    const destination = authorityVisibilityElement(movement)
    if (!(destination instanceof HTMLElement)) return true
    coverTarget(movement, destination)
    // The flight owns the visible transform. If a preceding state change left
    // this authority node mid-motion, finish it while covered for handoff.
    try {
      settleElementGeometry(destination)
      return true
    } catch {
      revealTarget()
      return false
    }
  }
  const finish = () => {
    dbgStep('FINISH t=' + Math.round(performance.now()) + ' key=' + (active.value?.key ?? '-')
      + ' started=' + (active.value?.presentationStarted ? 1 : 0))
    // 只按 key 判定归属：generation/token 会在快照换代时变化，若在这里提前返回，
    // active 永远不清空，之后所有位移（含区域间移动）都会排队等一个永不释放的槽位。
    if (active.value?.key !== presentationKey) return
    activePreparationToken++
    if (timer) clearTimeout(timer)
    movement.stage?.remove()
    cleanupEntryImpact(movement)
    if (activeGhostAnimation) {
      activeGhostAnimation.onfinish = null
      activeGhostAnimation.oncancel = null
      try { activeGhostAnimation.commitStyles() } catch { /* A cancelled animation has no frame to retain. */ }
      activeGhostAnimation.cancel()
    }
    activeGhostAnimation = null
    const destination = destinationElement(movement)
    if (destination instanceof HTMLElement) settleElementGeometry(destination)
    activeGhostWrapper = null
    // Template-rendered flights have no prepared visual owner to release their
    // destination lease. Cloned holders remain owned by the coordinator so a
    // successor can take over without revealing authority between actions.
    if (!movement.visualOwner) revealTarget(movement)
    const release = movement.presentationRelease
    movement.presentationRelease = undefined
    release?.(Boolean(movement.presentationStarted))
    active.value = null
    activeEventFaceReady.value = false
    timer = null
    showNext()
    notifyBusy()
  }
  try {
    const ghost = movement.sourceGhost
    if (ghost) {
      const source = movement.fromRect
      const target = movement.toRect
      const wrapper = movement.holderWrapper
      if (!wrapper || !movement.visualOwner) {
        dbgStep(`BAIL ${!wrapper ? 'no-wrapper' : 'no-owner'} ${movement.from}>${movement.to}`)
        finish()
        return
      }
      dbgStep(`play ${movement.from}>${movement.to}`)
      stampMovementLandingGeometry(movement)
      if (movement.preparedFaceGhost) {
        ghost.replaceWith(movement.preparedFaceGhost)
        movement.sourceGhost = movement.preparedFaceGhost
      }
      activeGhostWrapper = wrapper
      // The prepared public face has already passed decode on this same
      // node. Moving it to its sole holder doesn't change its image source.
      const decodedFace = movement.ordinaryPlayStartedAt !== undefined && movement.preparedFaceGhost
        ? Promise.resolve(movementFaceIsDecoded(movement.preparedFaceGhost))
        : waitForDecodedMovementFace(wrapper)
      void decodedFace.then(decoded => {
        if (!ownsActivePresentation()) return
        if (!decoded || !coverDestination()) {
          if (movementConsoleEnabled())
            console.debug('[l12-move] bail', { reason: !decoded ? 'face-not-decoded' : 'cover-failed',
              type: movement.from + '>' + movement.to })
          finish()
          return
        }
        const dx = target.x - source.x
        const dy = target.y - source.y
        const scale = fitScale(target, source, .45, 1.8)
        const lift = -Math.min(40, Math.hypot(dx, dy) * .08)
        const tilt = Math.max(-3, Math.min(3, dx * .01))
        let duration = movementDuration(movement)
        if (movement.cutIn && movement.card && allowCutIn()) {
          const full = replayDuration(movement.cutIn.art.ms, 520, 260)
          movement.stage = mountCutIn(wrapper, movement.cutIn, movement.card, visibleViewport(), disasterRevealFocusRect(), full)
          duration = full
        }
        // Read after decoding and cover, before the flight dirties style.
        // Keep this measurement in the synchronous launch, never across frames.
        let measured: ReturnType<typeof prepareEntryBoard>
        try { measured = prepareEntryBoard(movement) }
        catch (error) { dbgStep('IMPACTERR ' + (error instanceof Error ? error.message : String(error))) }
        wrapper.style.setProperty('--move-duration', `${duration}ms`)
        const directFrames = [
          { transform: `translate3d(0,0,0) scale(1) rotate(${movement.fromRotation ?? 0}deg)`, opacity:1 },
          { transform: `translate3d(${dx}px,${dy}px,0) scale(${scale}) rotate(${movement.toRotation ?? 0}deg)`, opacity:1 },
        ]
        const frames = movement.disasterReveal
          ? disasterRevealFrames(movement)
          : movement.legionEntry
          ? movement.entrySimplified ? directFrames : legionEntryFrames(movement)
          : [
              { transform: `translate3d(0,0,0) scale(1) rotate(${movement.fromRotation ?? 0}deg)`, opacity: 1 },
              { transform: `translate3d(${dx / 2}px,${dy / 2 + lift}px,0) scale(${(1 + scale) / 2}) rotate(${((movement.fromRotation ?? 0) + (movement.toRotation ?? 0)) / 2 + tilt}deg)`, opacity: 1, offset: .5 },
              { transform: `translate3d(${dx}px,${dy}px,0) scale(${scale * .985}) rotate(${movement.toRotation ?? 0}deg)`, opacity: 1, offset: .88 },
              { transform: `translate3d(${dx}px,${dy}px,0) scale(${scale}) rotate(${movement.toRotation ?? 0}deg)`, opacity: 1 },
            ]
        if (movement.playedCard && !movement.legionEntry && !movement.disasterReveal)
          frames.splice(0, frames.length, ...playedCardFrames(movement))
        if (props.director && !movement.disasterReveal) directorFlight(movement, frames)
        if (movement.disasterReveal) wrapper.classList.add('zone-card-movement', 'movement-ready')
        if (debugOn.value) {
          dbgStep(`ANIM ${movement.from}>${movement.to} t=${Math.round(performance.now())} frames=${frames.length} dur=${duration}`)
          dbgStep('ANIMFRAMES ' + JSON.stringify(frames).slice(0, 420))
          dbgStep('ANIMRECT from=' + Math.round(movement.fromRect.x) + ',' + Math.round(movement.fromRect.y)
            + ' ' + Math.round(movement.fromRect.width) + 'x' + Math.round(movement.fromRect.height)
            + ' to=' + Math.round(movement.toRect.x) + ',' + Math.round(movement.toRect.y)
            + ' ' + Math.round(movement.toRect.width) + 'x' + Math.round(movement.toRect.height)
            + ' dx=' + Math.round(dx) + ' dy=' + Math.round(dy)
            + ' scale=' + scale.toFixed(3))
          const hostRect = landscapeTeleportElement()?.getBoundingClientRect()
          const visual = window.visualViewport
          dbgStep(`ANIMCOORD expected=${Math.round(source.x)},${Math.round(source.y)} host=${hostRect
            ? `${Math.round(hostRect.x)},${Math.round(hostRect.y)} ${Math.round(hostRect.width)}x${Math.round(hostRect.height)}` : 'missing'} `
            + `viewport=${window.innerWidth}x${window.innerHeight} visual=${visual
              ? `${Math.round(visual.width)}x${Math.round(visual.height)}@${Math.round(visual.offsetLeft)},${Math.round(visual.offsetTop)}` : 'missing'} `
            + `local=${wrapper.style.left},${wrapper.style.top}`)
        }
        const animationCreatedAt = performance.now()
        try {
          activeGhostAnimation = wrapper.animate(frames,
            { duration, easing: movement.legionEntry || movement.disasterReveal || movement.playedCard ? 'linear' : 'cubic-bezier(.2,.72,.2,1)', fill: 'forwards' })
          if (debugOn.value) dbgStep('ANIM_CREATED playState=' + activeGhostAnimation.playState
            + ' startTime=' + String(activeGhostAnimation.startTime)
            + ' currentTime=' + formatMovementAnimationClockValue(activeGhostAnimation.currentTime)
            + ' timeline=' + formatMovementAnimationClockValue(activeGhostAnimation.timeline?.currentTime)
            + ' pending=' + (activeGhostAnimation.pending ? 1 : 0)
            + ' rate=' + activeGhostAnimation.playbackRate)
        } catch (error) {
          dbgStep('ANIM_FAIL ' + (error instanceof Error ? error.message : String(error)))
          finish()
          return
        }
        const animation = activeGhostAnimation
        if (!animation) {
          dbgStep('ANIM_FAIL no-animation-object')
          finish()
          return
        }
        // 完成接线必须紧跟动画创建：任何后续步骤（冲击效果、探针）抛错都不能让 active 失去收尾。
        timer = setTimeout(finish, duration + replayDuration(80, 20))
        try {
          activeGhostAnimation.onfinish = finish
          activeGhostAnimation.oncancel = finish
        } catch (error) {
          dbgStep('WIREERR ' + (error instanceof Error ? error.message : String(error)))
        }
        scheduleMovementStartRecovery(movement, animation, audioPreferences.animation, () => {
          if (active.value?.key !== presentationKey || activeGhostAnimation !== animation || !wrapper.isConnected) return
          const timelineTime = animation.timeline?.currentTime
          if (document.hidden || typeof timelineTime !== 'number' || animation.startTime !== null) return
          if (!restorePendingMovementAnimationStart(animation, timelineTime)) return
          // The safety timeout was armed at construction. Rebase it from the recovered start so
          // it cannot truncate a full-duration flight after a delayed WAAPI ready task.
          if (timer) clearTimeout(timer)
          timer = setTimeout(finish, duration + replayDuration(80, 20))
          dbgStep(`ANIM_START_RECOVER delay=${Math.round(performance.now() - animationCreatedAt)}ms current=${formatMovementAnimationClockValue(animation.currentTime)} timeline=${formatMovementAnimationClockValue(timelineTime)}`)
        })
        try { startEntryImpact(movement, duration, measured) }
        catch (error) { dbgStep('IMPACTERR ' + (error instanceof Error ? error.message : String(error))) }
        if (debugOn.value) {
          const t0 = performance.now()
          const snap = (label: string) => {
            const rr = wrapper.getBoundingClientRect()
            const ccs = getComputedStyle(wrapper)
            dbgStep('PROBE ' + label + ' ' + Math.round(performance.now() - t0) + 'ms ' + Math.round(rr.x) + ',' + Math.round(rr.y) + ' ' + Math.round(rr.width) + 'x' + Math.round(rr.height) + ' vis=' + ccs.visibility + ' conn=' + (wrapper.isConnected ? 1 : 0))
          }
          snap('t0')
          setTimeout(() => snap('t120'), 120)
          setTimeout(() => snap('t400'), 400)
        }
        try {
          movement.presentationStarted = true
          registerStartedPresentation(movement)
        } catch (error) {
          dbgStep('STARTEDERR ' + (error instanceof Error ? error.message : String(error)))
        }
        if (debugOn.value) try {
          const anim = activeGhostAnimation
          // Preserve null as a distinct clock value: null means unresolved, not a measured zero.
          if (movementConsoleEnabled()) {
            const chain: string[] = []
            for (let node: HTMLElement | null = wrapper; node && chain.length < 8; node = node.parentElement) {
              const st = getComputedStyle(node)
              chain.push(node.tagName.toLowerCase() + (node.className ? '.' + String(node.className).split(' ')[0] : '')
                + ':d=' + st.display + ',v=' + st.visibility + ',o=' + st.opacity)
              if (node === document.body) break
            }
            dbgStep('ANCTREE doc=' + document.visibilityState + ' hidden=' + (document.hidden ? 1 : 0) + ' | ' + chain.join(' < '))
          }
          const snap = (label: string) => {
            const r = wrapper.getBoundingClientRect()
            const cs = getComputedStyle(wrapper)
            const progress = anim?.effect?.getComputedTiming().progress ?? null
            dbgStep(`FR ${label} current=${formatMovementAnimationClockValue(anim?.currentTime)} start=${formatMovementAnimationClockValue(anim?.startTime)} timeline=${formatMovementAnimationClockValue(anim?.timeline?.currentTime)} state=${anim?.playState ?? '-'} pending=${anim?.pending ? 1 : 0} progress=${formatMovementAnimationClockValue(progress)} ${Math.round(r.x)},${Math.round(r.y)} ${Math.round(r.width)}x${Math.round(r.height)} vis=${cs.visibility} op=${cs.opacity}`)
          }
          snap('0')
          setTimeout(() => snap('120'), 120)
          setTimeout(() => snap('350'), 350)
        } catch (error) {
          dbgStep('ANIMERR ' + (error instanceof Error ? error.message : String(error)))
        }
      }).catch(error => {
        dbgStep('STAGEERR ' + (error instanceof Error ? error.message : String(error)))
        finish()
      })
      return
    }
    const duration = movementDuration(active.value)
    void nextTick(async () => {
      if (active.value?.key !== presentationKey) return
      const escapedKey = CSS.escape(presentationKey)
      const root = document.querySelector(`[data-movement-key="${escapedKey}"]`)
      if (movementConsoleEnabled()) {
        const byKey = document.querySelectorAll(`[data-movement-key="${escapedKey}"]`)
        const templates = document.querySelectorAll('[data-ui-contract="authoritative-zone-card-movement"]')
        const holders = document.querySelectorAll('.l12-zone-flight-ghost')
        dbgStep(`PROBEINIT key=${presentationKey} byKey=${byKey.length} tpl=${templates.length} holder=${holders.length}`)
        dbgStep(`PROBEACTIVE activeKey=${active.value?.key ?? '-'} same=${active.value?.key === presentationKey ? 1 : 0} ghost=${active.value?.sourceGhost ? 1 : 0}`)
        if (byKey[0] instanceof HTMLElement) {
          const el = byKey[0]
          const isTemplate = el.getAttribute('data-ui-contract') === 'authoritative-zone-card-movement'
          const removeObserver = new MutationObserver(records => {
            if (records.some(record => record.removedNodes.length > 0 && !el.isConnected)) {
              dbgStep(`PROBEREMOVE key=${presentationKey} connected=${el.isConnected ? 1 : 0}`)
              removeObserver.disconnect()
            }
          })
          removeObserver.observe(document.body, { childList: true, subtree: true })
          setTimeout(() => removeObserver.disconnect(), 2500)
          dbgStep(`PROBEROOT key=${presentationKey} template=${isTemplate ? 1 : 0} cls=${el.className.slice(0, 24)} connected=${el.isConnected ? 1 : 0}`)
        }
      }
      if (!root || !await waitForDecodedMovementFace(root) || !ownsActivePresentation()) {
        if (ownsActivePresentation()) finish()
        return
      }
      if (!coverDestination()) {
        finish()
        return
      }
      activeEventFaceReady.value = true
      if (debugOn.value) {
        const t0 = performance.now()
        const snap = (lbl: string) => {
          const node = document.querySelector(`[data-movement-key="${CSS.escape(presentationKey)}"]`)
          const card = node ? node.querySelector('.moving-card') as HTMLElement | null : null
          const rr = card ? card.getBoundingClientRect() : null
          const ccs = card ? getComputedStyle(card) : null
          dbgStep('TPLPROBE ' + lbl + ' ' + Math.round(performance.now() - t0) + 'ms node=' + (node ? 1 : 0) + ' card=' + (card ? 1 : 0) + ' ' + (rr ? Math.round(rr.x) + ',' + Math.round(rr.y) + ' ' + Math.round(rr.width) + 'x' + Math.round(rr.height) : '-') + ' op=' + (ccs ? ccs.opacity : '-') + ' vis=' + (ccs ? ccs.visibility : '-'))
        }
        snap('t0')
        setTimeout(() => snap('t150'), 150)
        setTimeout(() => snap('t400'), 400)
      }
      active.value.presentationStarted = true
      registerStartedPresentation(active.value)
      startEntryImpact(active.value, duration)
      timer = setTimeout(finish, duration + replayDuration(20, 10))
    }).catch(() => finish())
  } catch {
    finish()
  }
}

function cancelActiveMovement() {
  dbgStep('CANCEL t=' + Math.round(performance.now()) + ' key=' + (active.value?.key ?? '-')
    + ' started=' + (active.value?.presentationStarted ? 1 : 0))
  activePreparationToken++
  if (timer) clearTimeout(timer)
  timer = null
  if (activeGhostAnimation) {
    activeGhostAnimation.onfinish = null
    activeGhostAnimation.oncancel = null
    try { activeGhostAnimation.commitStyles() } catch { /* A cancelled animation has no frame to retain. */ }
    activeGhostAnimation.cancel()
  }
  activeGhostAnimation = null
  const movement = active.value
  movement?.stage?.remove()
  if (movement) cleanupEntryImpact(movement)
  // 渲染持有者同样必须移除：否则被取消的位移会把克隆留在战场原位置。
  if (movement?.holderWrapper) {
    try { movement.holderWrapper.remove() } catch { /* 已脱离文档时忽略 */ }
    movement.holderWrapper = undefined
    pendingMovementHolders.delete(movement)
  }

  if (movement) {
    const destination = destinationElement(movement)
    if (destination instanceof HTMLElement) settleElementGeometry(destination)
  }
  // 取消时必须把飞行体从 DOM 移除：只置空引用会把这个克隆永久留在画面上，
  // 表现为"已经回到主宰区的军团仍留在战场那个位置"。
  if (activeGhostWrapper) {
    try { activeGhostWrapper.remove() } catch { /* 已被父级移除时忽略 */ }
    activeGhostWrapper = null
  }
  // 走统一回收：取消预约、释放可见性租约、清理冲击效果，并移除持有者节点。
  if (movement) disposeMovementHolder(movement)
  if (movement && !movement.visualOwner) revealTarget(movement)
  const release = movement?.presentationRelease
  if (movement) movement.presentationRelease = undefined
  release?.(Boolean(movement?.presentationStarted))
  active.value = null
  activeEventFaceReady.value = false
  notifyBusy()
}
function reset() {
  viewportGeneration++
  cancelPreparationBatches()
  cancelActiveMovement()
  for (const movement of queue) {
    cleanupEntryImpact(movement)
    const release = movement.presentationRelease
    movement.presentationRelease = undefined
    release?.(false)
  }
  queue.length = 0
  for (const movement of [...pendingMovementHolders]) disposeMovementHolder(movement)
  resetMovementClaimState(movementClaims, Math.max(0, ...props.events.map(event => event.sequence)),
    props.revision, collectKnownCardZones(props.players))
  sourceZoneHints.clear()
  for (const reservation of pendingReservations) reservation.cancel()
  pendingReservations.clear()
  props.sequenceCoordinator.clearEntryMovementTransactions()
  props.sequenceCoordinator.clearPresentationFacts()
  for (const [instanceId, zone] of collectKnownCardZones(props.players)) sourceZoneHints.set(instanceId, zone)
  for (const [instanceId, zone] of collectPromptSourceZoneHints(props.prompts)) sourceZoneHints.set(instanceId, zone)
  notifyBusy()
}

watch(() => props.matchId, () => {
  reset()
  // reset cancels old work synchronously, but props.revision can still be the
  // previous match's value here. Rebase once from the coherent pre-render tuple.
  awaitingMatchBaseline = true
}, { flush: 'sync', immediate: true })
watch(() => [props.revision, props.synchronizing, props.events.map(event => event.sequence).join(','), props.matchId] as const, async ([revision, synchronizing]) => {
  if (awaitingMatchBaseline) {
    awaitingMatchBaseline = false
    reset()
    return
  }
  if (synchronizing || (props.playbackSpeed && revision < movementClaims.zoneRevision)) {
    reset()
    return
  }
  // This advances the cursor synchronously, before the first await below. A
  // rapid next snapshot therefore cannot reclaim events still being prepared.
  // 顺序很重要：必须先确定本批事务是否被接受，再领取事件。
  // 领取会立即推进游标（visualTransitionProjection.ts:201），若先领取后被告知 batch=null，
  // 这批事件就永久消失（零 draft、零日志）。批次未被接受时不推进游标，留给下一快照。
  const authoritativeZones = collectKnownCardZones(props.players)
  const transactionBatch = beginMovementTransactionBatch(movementClaims, revision, authoritativeZones)
  const fresh = transactionBatch ? claimFreshMovementEvents(props.events, movementClaims) : []
  const drafts: Array<{ event: ActionEvent; cardIndex: number; draft: Movement }> = []
  if (debugOn.value) {
    dbgStep(`batch=${transactionBatch ? 'ok' : 'REJECTED'} fresh=${fresh.length} rev=${revision} paused=${props.paused ? 1 : 0} q=${queue.length}`)
    dbgStep("fresh " + fresh.map(e => e.type + ":" + (e.cards ? e.cards.length : 0)).join(","))
  }
  const debugMovement = movementConsoleEnabled()
  if (debugMovement)
    console.debug('[l12-move] batch', { hasBatch: Boolean(transactionBatch), fresh: fresh.length })
  const isSupersededLeaveEvent = createLeaveMatcher(fresh)
  if (transactionBatch) for (const sourceEvent of fresh) {
    const event = props.director ? sourceEvent : disasterMovementEvent(sourceEvent, fresh)
    if (isSupersededLeaveEvent(event) || isCombatDefeatLeaveEvent(event)) continue
    const cards = movementCardsForEvent(event)
      .filter(card => event.type !== 'reveal' || !isMovementCardConcealed(event, card))
    for (const [cardIndex, card] of cards.entries()) {
      const draft = movementFromEvent(event, cardIndex,
        fallbackRect('center', event.playerIndex ?? props.viewerPlayerIndex),
        fallbackRect('center', event.playerIndex ?? props.viewerPlayerIndex), card, transactionBatch.cursor)
      if (debugMovement)
        console.debug('[l12-move] draft', { type: event.type, seq: event.sequence, instanceId: card?.instanceId,
          ok: Boolean(draft), from: draft?.from, to: draft?.to })
      if (!draft) continue
      const claimed = claimMovementTransaction(movementClaims, transactionBatch, {
        key: draft.key,
        sequence: draft.sequence,
        cardIndex,
        instanceId: draft.card?.instanceId ?? `cardless-${draft.sequence}-${cardIndex}`,
        from: draft.from,
        to: draft.to,
        allowSameZone: event.type === 'move' || event.type === 'disaster-reveal',
      })
      if (debugOn.value) {
        dbgStep(`CLAIM ${event.type} ${draft.from}>${draft.to} claimed=${claimed ? 1 : 0} concealed=${draft.concealed ? 1 : 0} src=${draft.sourceEvidence ?? '-'}`)
        dbgStep(`EV seq=${event.sequence} id=${draft.card?.instanceId ?? '-'} rev=${revision} origin=${String(event.originZone ?? '-')} cursor=${movementClaims.zones.get(draft.card?.instanceId ?? '') ?? '-'}`)
      }
      if (debugMovement)
        console.debug('[l12-move] claim-result', { claimed, type: event.type, from: draft.from, to: draft.to,
          instanceId: draft.card?.instanceId })
      if (claimed) {
        // Opponent/spectator projections deliberately omit private hand
        // instances. A public legion/artifact `play` with a stable enter identity
        // and its matching public destination is itself an authoritative movement
        // contract; generic `put` layout fallbacks never receive this evidence.
        const entrySourceEvidence = draft.sourceEvidence === 'fallback' && event.type === 'play'
          ? 'play-contract'
          : draft.sourceEvidence
        const entryTransactionKey = entryMovementTransactionKey(event, draft.from, draft.to, entrySourceEvidence)
        draft.entryTransactionKey = entryTransactionKey ?? undefined
        if (debugOn.value) dbgStep(`DRAFT ${event.type} ${draft.from}>${draft.to} concealed=${draft.concealed ? 1 : 0} legion=${draft.legionEntry ? 1 : 0}`)
        drafts.push({ event, cardIndex, draft })
      }
    }
  }
  if (transactionBatch) finalizeMovementTransactionBatch(movementClaims, transactionBatch, authoritativeZones)
  let wakeMixedEntry = false
  if (!props.playbackSpeed && !props.paused && !props.prompts.length) {
    const speed = audioPreferences.animation
    wakeMixedEntry = mixedEntryWake(drafts, fresh, props.ordinaryEntryPlayer, speed)
    const ordinary = ordinaryPlayFlight(drafts, fresh, props.ordinaryEntryPlayer, speed)
    if (ordinary !== undefined) drafts[0]!.draft.ordinaryPlayStartedAt = performance.now()
    const duration = ordinary ?? (props.allowCompactEntry ? compactEntryFlight(drafts, fresh, props.viewerPlayerIndex, speed) : undefined)
    if (duration !== undefined) for (const { draft } of drafts) draft.compactFlightMs = duration
  }
  const reservations = drafts.map(({ event, draft }) => {
    const visualKey = draft.card?.instanceId
    const reservation = props.sequenceCoordinator.reserve(event.sequence, 20, {
      preferEntryFrame: draft.ordinaryPlayStartedAt !== undefined || wakeMixedEntry,
      visualKey,
      role: draft.entryTransactionKey ? 'entry-movement' : undefined,
      sourceInstanceId: draft.entryTransactionKey ? draft.card?.instanceId : undefined,
      transactionKey: draft.entryTransactionKey,
    })
    reservation.setPaused(props.paused)
    draft.presentationReservation = reservation
    pendingReservations.add(reservation)
    return reservation
  })
  reservationCount.value += reservations.length
  const hasMovement = drafts.length > 0
  const generation = viewportGeneration
  const preparation = hasMovement ? beginPreparationBatch(generation) : null
  // Read phase: resolve every event's source pixels and geometry before this
  // batch writes any DOM node. Interleaving the two made the browser re-lay out
  // the board once per event of the same snapshot.
  const crop = props.director && hasMovement
    ? presentationRoot.value?.closest('[data-l12-game-stage]')?.getBoundingClientRect() : null
  const starts = drafts.map(({ draft }) => {
    // A disaster is revealed from its dedicated deck/active-disaster anchor,
    // not cloned from the newly visible session thumbnail.  Using that
    // thumbnail as a source would skip the card-back/front flip entirely.
    // Public library-boundary events present the authoritative event face.
    // Their source instance may already have disappeared, while cardElement
    // can now resolve to the final graveyard face or library back. Never clone
    // that post-update DOM in reverse; start from the real zone anchor instead.
    const source = draft.disasterReveal || draft.authoritativeFace ? null
      : draft.from === 'attached' ? attachmentElement(draft.card?.instanceId)
      : cardElementInZone(draft.card?.instanceId, draft.from, draft.masterAnchorInstanceId)
    const anchor = directorAnchor(draft.from, draft.playerIndex)
    const publicHolder = anchor ? null : draft.disasterReveal ? disasterDestinationElement()
      : source instanceof HTMLElement ? source : publicSourceHolder(draft.from, draft.playerIndex)
    const usesGraveyardAnchor = !(source instanceof HTMLElement) && draft.from === 'graveyard'
      && publicHolder instanceof HTMLElement
    // A closed graveyard only exposes its current pile top, which may be a
    // different instance. Borrow that node's public geometry, never its face.
    const pixelSource = publicHolder instanceof HTMLElement && publicHolder.matches('[data-l12-persistent-card-zone]')
      ? resolveAuthoritativeCardVisibilitySurface(publicHolder) : publicHolder
    let sourceGhost = draft.disasterReveal ? disasterPublicSourceGhost()
      : draft.concealed ? genericPublicSourceGhost(draft.from)
      : publicHolder instanceof HTMLElement
      ? usesGraveyardAnchor ? genericPublicSourceGhost(draft.from) : pixelSource?.cloneNode(true) as HTMLElement | undefined
      : undefined
    if (sourceGhost && !draft.concealed && pixelSource instanceof HTMLElement && !usesGraveyardAnchor && !draft.disasterReveal) {
      snapshotDecodedAuthoritativeCardVisual(pixelSource, sourceGhost)
      if (pixelSource !== publicHolder) {
        // The flight applies rotation once. Do not retain the master art's
        // internal containment/rotation or clone its name and health metadata.
        for (const face of sourceGhost.querySelectorAll<HTMLElement>('img,canvas'))
          Object.assign(face.style, { width:'100%', height:'100%', maxWidth:'none', maxHeight:'none', transform:'none' })
      }
    }
    if (sourceGhost && pixelSource !== publicHolder && !sourceGhost.querySelector('img,canvas'))
      sourceGhost = undefined
    // No face to clone (for example a master that has already left its
    // anchor). Keep one owner from pre-render until landing. Decode the
    // public face into that same flight instead of adding a second holder.
    const fallback = !sourceGhost && Boolean(draft.card)
    if (fallback) sourceGhost = genericPublicSourceGhost(draft.from)
    const start = {
      rect: anchor ?? elementRect(publicHolder) ?? resolveRect(draft.from, draft.playerIndex,
        draft.disasterReveal || draft.authoritativeFace ? undefined : draft.card?.instanceId),
      ghost: sourceGhost,
      rotation: sourceGhost?.dataset.l12ShortSnapshot ? 0 : elementRotation(publicHolder),
      // Any zone-level fallback is only an anchor, even when the pile happens
      // to expose a public face: the pile top may be a different grave card.
      // Replace it with the authority event card before motion starts.
      genericBack: fallback || (!draft.disasterReveal && !(source instanceof HTMLElement) && publicHolder instanceof HTMLElement),
    }
    if (!draft.disasterReveal && !sourceGhost?.dataset.l12ShortSnapshot)
      start.rect = flightCardRect(start.rect, props.director)
    draft.fromRect = start.rect
    draft.fromRotation = start.rotation
    draft.sourceGhost = start.ghost
    draft.sourceWasGenericBack = start.genericBack
    return start
  })
  // Write phase. The holder is the only DOM mutation of this block, and it is a
  // fixed-position overlay appended to the landscape teleport host, so appending
  // it cannot move any element whose geometry the read phase above captured.
  if (crop && directorClip.value)
    directorClip.value.style.clipPath = `inset(${crop.top}px ${window.innerWidth - crop.right}px ${window.innerHeight - crop.bottom}px ${crop.left}px)`
  drafts.forEach(({ draft }, index) => {
    const start = starts[index]!
    if (start.ghost && !draft.disasterReveal) createMovementHolder(draft, start.ghost)
  })
  // Only the single public play needs this early path. Never warm a hidden
  // hand card or carry an image node from one reservation to the next.
  // Share the existing face preparation window. Only one optional request per
  // batch. Never request private cards, library backs or a hidden placement.
  const candidate = preparation && allowCutIn() ? drafts.find(({ draft }) =>
    !draft.concealed && !draft.covered && canShowCardFace(draft.card)
    && cutInFor(draft.card, !!draft.disasterReveal, draft.legionEntry))?.draft : undefined
  const cue = candidate && cutInFor(candidate.card, !!candidate.disasterReveal, candidate.legionEntry)
  const artwork = cue && candidate?.card && preparation
    ? waitForBoundedResult(prepareCutIn(candidate.card, cue), preparation.controller.signal, 180)
    : undefined
  const single = drafts[0]?.draft
  const face = single?.ordinaryPlayStartedAt !== undefined && single.sourceWasGenericBack && !single.concealed && single.card && preparation
    ? new Image() : undefined
  const warmingFace = face && single?.card && preparation
    ? prepareMovementImage(single.card, preparation.controller.signal, face) : undefined
  try {
    await nextTick()
    if (generation !== viewportGeneration || preparation?.controller.signal.aborted) {
      for (const reservation of reservations) {
        reservation.cancel()
        pendingReservations.delete(reservation)
      }
      return
    }
    // Read phase: capture every destination of this batch from the same
    // post-render DOM state, before the loop below can take a visibility lease.
    // That lease only sets visibility:hidden, which keeps the layout box, so no
    // later read in this batch would have observed a different geometry.
    const destinationReads = drafts.map(({ draft }) => {
      const element = destinationElement(draft)
      return { element, rect: directorAnchor(draft.to, draft.playerIndex) ?? elementRect(element), rotation: elementRotation(element) }
    })
    // Faces are warmed in parallel before the sequential pass below: each movement
    // otherwise pays its own 340-500 ms image round trip one after another. The
    // per-card await then reads preparedImageUrls instead of fetching again.
    if (preparation) {
      const warming = new Map<string, Promise<unknown>>()
      for (const [index, { draft }] of drafts.entries()) {
        const movement = draft
        if (!movement?.card || movement.concealed || (movement === single && warmingFace)) continue
        if (!(movement.disasterReveal || !movement.sourceGhost || movement.sourceWasGenericBack)) continue
        const key = `${movement.card.cardId}\n${movement.card.imageUrl ?? ''}`
        if (!preparedImageUrls.has(key) && !warming.has(key))
          warming.set(key, prepareMovementImage(movement.card, preparation.controller.signal))
      }
      if (warming.size) {
        await Promise.all(warming.values())
        if (generation !== viewportGeneration || preparation.controller.signal.aborted) {
          for (const reservation of reservations) {
            reservation.cancel()
            pendingReservations.delete(reservation)
          }
          return
        }
      }
    }
    for (const [index, { draft }] of drafts.entries()) {
      const destinationRead = destinationReads[index]
      const destination = destinationRead?.element ?? null
    // An attach event may contain host and source in either order. Only cards that
    // actually became attached receive a movement; the host keeps its stable DOM.
      if ((draft.attachment || draft.disasterReveal) && !destination) {
        reservations[index]?.cancel()
        if (reservations[index]) pendingReservations.delete(reservations[index]!)
        continue
      }
    // Keep the exact transaction-normalized from/to identity accepted above.
    // Re-deriving it after nextTick would read the final snapshot and collapse
    // a same-revision field→grave→field chain back into field→field.
      // 起点锚点取不到时不要整条丢弃：回退到来源区域矩形，登场动画（居中聚焦 + 砸地）仍要播。
      const movement = draft
      if (movement) {
        movement.fromRect = starts[index]!.rect
        movement.toRect = destinationRead?.rect
          ?? resolveRect(draft.to, draft.playerIndex, draft.disasterReveal ? undefined : draft.card?.instanceId)
        movement.sourceGhost = starts[index]?.ghost
        movement.fromRotation = starts[index]?.rotation ?? 0
        movement.toRotation = movementTerminalTapped(movement.to, movement.card,
          movement.publicPlacement, (destinationRead?.rotation ?? 0) === 90) ? 90 : 0
        // The cropped image already carries the rested pose. The mobile
        // readout and its 7:8 frame stay upright through a field move.
        if (movement.sourceGhost?.dataset.l12ShortSnapshot && movement.to === 'field') {
          movement.sourceGhost.dataset.l12ShortTapped = String(movement.toRotation === 90)
          movement.toRotation = 0
        }
        stampMovementLandingGeometry(movement)
      }
      if (movement?.sourceGhost && !movement.disasterReveal && !movement.holderWrapper
        && !createMovementHolder(movement, movement.sourceGhost)) {
        reservations[index]?.cancel()
        pendingReservations.delete(reservations[index]!)
        continue
      }
      if (movement?.disasterReveal && movement.sourceGhost && !movement.holderWrapper) {
        if (!await waitForDecodedMovementFace(movement.sourceGhost)
          || !createMovementHolder(movement, movement.sourceGhost)) {
          reservations[index]?.cancel()
          if (reservations[index]) pendingReservations.delete(reservations[index]!)
          continue
        }
      }
      // Destination DOM only exists after the authoritative snapshot render.
      // Refreshing the already-bound owner acquires the visibility lease only
      // when this reservation is the current, unpaused visual owner.  An inline
      // choice therefore keeps the real card visible and clickable.
      if (movement?.holderWrapper && movement.visualOwner)
        movement.presentationReservation?.prepareVisualOwner(movement.visualOwner)
      if (movement && (movement.disasterReveal || !movement.sourceGhost || movement.sourceWasGenericBack)
        && !movement.concealed && movement.card && preparation) {
        if (movement === single && warmingFace) movement.preparedImageUrl = await warmingFace
        else movement.preparedImageUrl = await prepareMovementImage(movement.card, preparation.controller.signal)
        if (generation !== viewportGeneration || preparation.controller.signal.aborted) {
          for (const reservation of reservations.slice(index)) {
            reservation.cancel()
            pendingReservations.delete(reservation)
          }
          return
        }
        // A failed image request keeps the existing back. Never append
        // another flight for the same movement, even on the error path.
        if (movement.preparedImageUrl === CARD_IMAGE_PLACEHOLDER) {
          if (movement.sourceGhost)
            movement.sourceGhost.style.background = "center / cover url('/assets/l12/card-back-official-v3.webp')"
        } else if (movement.disasterReveal && movement.sourceGhost) {
          const front = document.createElement('img')
          front.className = 'disaster-reveal-front'
          front.src = movement.preparedImageUrl
          front.alt = movement.card.name ?? ''
          movement.sourceGhost.appendChild(front)
        } else if (movement.sourceWasGenericBack && movement.sourceGhost) {
          const preparedFace = movement.sourceGhost.cloneNode(false) as HTMLElement
          preparedFace.classList.remove('card-back', 'tapped', 'selected')
          preparedFace.dataset.l12ZoneAnimationFace = 'true'
          Object.assign(preparedFace.style, {
            width: '100%', height: '100%', margin: '0', transform: 'none', transition: 'none',
            visibility: 'visible', pointerEvents: 'none',
            border: '0', outline: 'none', boxShadow: 'none', background: 'transparent',
          })
          const image = movement === single && face ? face : document.createElement('img')
          image.className = 'l12-card-image'
          if (image !== face) image.src = movement.preparedImageUrl
          image.alt = movement.card.name ?? ''
          Object.assign(image.style, { width: '100%', height: '100%', objectFit: 'contain' })
          preparedFace.appendChild(image)
          if (image !== face && !await waitForDecodedMovementFace(preparedFace)) {
            revealTarget(movement)
            disposeMovementHolder(movement)
            reservations[index]?.cancel()
            if (reservations[index]) pendingReservations.delete(reservations[index]!)
            continue
          }
          // A public master returning and re-entering in the same snapshot
          // has no intermediate DOM face. Arm its next holder before the
          // coordinator transfers ownership, including a paused handoff.
          if (movement.masterAnchorInstanceId) {
            movement.sourceGhost.replaceWith(preparedFace)
            movement.sourceGhost = preparedFace
          } else movement.preparedFaceGhost = preparedFace
        }
      }
      if (movement === candidate && artwork && movement.holderWrapper
        && movement.preparedImageUrl !== CARD_IMAGE_PLACEHOLDER
        && (!movement.sourceWasGenericBack || movement.preparedFaceGhost || movement.disasterReveal))
        movement.cutIn = await artwork
      if (generation !== viewportGeneration || preparation?.controller.signal.aborted) {
        if (movement) {
          revealTarget(movement)
          disposeMovementHolder(movement)
        }
        for (const reservation of reservations.slice(index)) {
          reservation.cancel()
          pendingReservations.delete(reservation)
        }
        return
      }
      if (movement && preparation) {
        const reservation = reservations[index]!
        const release = await waitForReservationGrant(reservation, preparation.controller.signal)
        pendingReservations.delete(reservation)
        if (!release) {
          revealTarget(movement)
          disposeMovementHolder(movement)
          reservation.cancel()
          return
        }
        if (generation !== viewportGeneration) release(false)
        else {
          movement.presentationRelease = release
          queue.push(movement)
          pendingMovementHolders.delete(movement)
          showNext()
        }
      } else {
        reservations[index]?.cancel()
        if (reservations[index]) pendingReservations.delete(reservations[index]!)
      }
      if (movement?.card?.instanceId) sourceZoneHints.delete(movement.card.instanceId)
    }
  } finally {
    // Only reservations still owned by this preparation batch are pending.
    // Granted movements were removed before being handed to active/queue and
    // retain their normal presentation release callback.
    cancelPendingBatchReservations(reservations)
    finishPreparationBatch(preparation)
    showNext()
  }
}, { immediate: true })
watch(() => [props.prompts.length, audioPreferences.animation] as const, ([count, speed]) => {
  if (active.value?.stage && (count || speed !== 'standard')) activeGhostAnimation?.finish()
})
watch(() => props.paused, paused => {
  // An animation that has already become visible must yield to a newly opened
  // modal. It is presentation only, so do not replay it after the modal closes.
  // 但"准备中/尚未开播"的位移必须保留：它已经 claim 过事件，取消就是永久丢失。
  // 先登记"尚未开播"的位移（事件已 claim，取消即永久丢失），再按契约取消当前项。
  // 还没真正开播的位移不能丢：事件已经 claim 过，取消后不会重排，玩家就再也看不到它。
  // 先放回队列，等解除暂停后继续播；已开播的才按契约让位。
  if (paused && active.value && active.value.presentationStarted !== true) queue.unshift(active.value)
  if (paused && active.value) cancelActiveMovement()
  for (const reservation of pendingReservations) reservation.setPaused(paused)
  if (!paused) showNext()
})
onBeforeUnmount(() => { reset(); emit('busyChange', false) })
</script>

<template>
  <span ref="presentationRoot" class="zone-movement-presentation-layer" data-ui-contract="zone-movement-reservation-ledger"
    :data-movement-reservation-count="reservationCount" aria-hidden="true" />
  <div v-if="debugOn" class="l12-move-debug" style="position:fixed;left:8px;bottom:8px;z-index:2147483647;background:rgba(0,0,0,.82);color:#0f0;font:11px/1.35 monospace;padding:6px 8px;border:1px solid #0f0;border-radius:4px;pointer-events:none;max-width:46vw;white-space:pre-wrap">
    <div v-for="(row, i) in debugRows" :key="i">{{ row }}</div>
  </div>
  <Teleport :to="landscapeTeleportTarget()">
    <div v-if="director" ref="directorClip" aria-hidden="true" style="position:fixed;inset:0;pointer-events:none;z-index:902" />
    <div v-if="active && !active.sourceGhost" :key="active.key" class="zone-card-movement"
      :class="{ 'movement-ready': activeEventFaceReady }" :style="motionStyle"
      data-ui-contract="authoritative-zone-card-movement" :data-movement-key="active.key"
      :data-movement-instance-id="active.card?.instanceId" :data-movement-from="active.from" :data-movement-to="active.to"
      :data-entry-presentation="active.legionEntry ? 'legion-center-land' : undefined"
      :data-play-presentation="active.playedCard ? 'center-focus' : undefined"
      :data-entry-impact-tier="active.entryImpactTier"
      :data-movement-from-x="active.fromRect.x" :data-movement-from-y="active.fromRect.y"
      :data-movement-to-x="active.toRect.x" :data-movement-to-y="active.toRect.y"
      aria-hidden="true">
      <div class="moving-card" data-essential-motion :class="{ concealed: active.concealed, covered: active.covered,
        'disaster-reveal': active.disasterReveal, 'legion-entry': active.legionEntry, 'played-card': active.playedCard,
        'entry-simplified': active.entrySimplified }">
        <span v-if="active.legionEntry && !active.entrySimplified && active.entryImpactTier"
          class="legion-entry-impact" :data-entry-impact="active.entryImpactTier" aria-hidden="true" />
        <small v-if="active.caption" class="movement-caption">{{ active.caption }}</small>
        <template v-if="active.disasterReveal && active.preparedImageUrl">
          <span class="disaster-reveal-card">
            <img class="disaster-reveal-back" src="/assets/l12/card-back-disaster-v3.webp" alt="" />
            <img class="disaster-reveal-front" :src="active.preparedImageUrl" :alt="active.card?.name || ''" />
          </span>
        </template>
        <img v-else-if="active.concealed" :src="CARD_IMAGE_PLACEHOLDER" alt="" />
        <img v-else-if="active.preparedImageUrl" :src="active.preparedImageUrl" :alt="active.card?.name || ''" />
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.zone-movement-presentation-layer{display:none!important}
:global([data-l12-zone-animation-face="true"]::after){display:none!important}
.zone-card-movement{position:fixed;z-index:2147482988;left:0;top:0;width:0;height:0;pointer-events:none}.moving-card{position:absolute;width:72px;height:100.8px;transform:translate3d(calc(var(--move-from-x) - 36px),calc(var(--move-from-y) - 50.4px),0);animation:l12-zone-card-flight var(--move-duration,.44s) var(--l12-ease-standard) both;filter:drop-shadow(0 8px 10px rgba(0,0,0,.72));will-change:transform,opacity}.moving-card>img,.moving-card :deep(.l12-card-image){width:100%;height:100%;object-fit:contain}.moving-card.concealed>img{object-fit:cover;border:1px solid #d6c488}
.zone-card-movement:not(.movement-ready) .moving-card{visibility:hidden;animation-play-state:paused}.zone-card-movement.movement-ready .moving-card{visibility:visible;animation-play-state:running}
.moving-card.covered:not(.concealed){filter:grayscale(.45) brightness(.72) drop-shadow(0 12px 14px #000)}
.moving-card.legion-entry:not(.entry-simplified){animation-name:l12-legion-entry-flight;animation-timing-function:linear}
.moving-card.legion-entry.entry-simplified{animation-name:l12-legion-entry-handoff;animation-timing-function:linear}
.moving-card.played-card:not(.legion-entry){animation-name:l12-played-card-flight;animation-timing-function:linear}
.legion-entry-impact{position:absolute;inset:-18%;z-index:-1;border:1px solid #f6d891;border-radius:50%;box-shadow:0 0 10px #e5b55d88,inset 0 0 6px #f1cb7144;opacity:0;pointer-events:none;transform:scale(.45);transform-origin:center;animation:l12-legion-entry-impact var(--move-duration,.82s) linear both}
.zone-card-movement:not(.movement-ready) .legion-entry-impact{animation-play-state:paused}.zone-card-movement.movement-ready .legion-entry-impact{animation-play-state:running}
.movement-caption{position:absolute;z-index:2;left:50%;bottom:calc(100% + 7px);width:max-content;max-width:240px;transform:translateX(-50%);padding:3px 7px;border:1px solid #8cc6d2;background:rgba(7,16,20,.94);color:#eef6f5;font-size:12px;line-height:1.35;text-align:center;white-space:normal;overflow-wrap:anywhere}
.disaster-reveal-card{position:relative;display:block;width:100%;height:100%;perspective:800px;transform-style:preserve-3d}.disaster-reveal-card>img{position:absolute;inset:0;width:100%;height:100%;object-fit:contain;backface-visibility:hidden}.disaster-reveal-back{animation:l12-disaster-card-back var(--move-duration,.44s) ease-in both}.disaster-reveal-front{animation:l12-disaster-card-front var(--move-duration,.44s) ease-out both}
:global(.l12-disaster-reveal-holder .disaster-reveal-card){position:relative;display:block;width:100%!important;height:100%!important;perspective:900px;transform-style:preserve-3d}
:global(.l12-disaster-reveal-holder .disaster-reveal-card>img){position:absolute!important;inset:0;width:100%!important;height:100%!important;margin:0!important;object-fit:contain!important;backface-visibility:hidden;animation-play-state:paused!important}
:global(.l12-disaster-reveal-holder:not(.movement-ready) .disaster-reveal-back){opacity:1;transform:rotateY(0)}
:global(.l12-disaster-reveal-holder:not(.movement-ready) .disaster-reveal-front){opacity:0;transform:rotateY(-90deg)}
:global(.l12-disaster-reveal-holder.movement-ready .disaster-reveal-back){animation:l12-disaster-card-back var(--move-duration,1.04s) linear both!important}
:global(.l12-disaster-reveal-holder.movement-ready .disaster-reveal-front){animation:l12-disaster-card-front var(--move-duration,1.04s) linear both!important}
@keyframes l12-zone-card-flight{0%{opacity:1;transform:translate3d(calc(var(--move-from-x) - 36px),calc(var(--move-from-y) - 50.4px),0) scale(var(--move-from-scale)) rotate(var(--move-from-rotation,0deg))}88%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px),0) scale(var(--move-flight-contact-scale)) rotate(var(--move-to-rotation,0deg))}100%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px),0) scale(var(--move-to-scale)) rotate(var(--move-to-rotation,0deg))}}
@keyframes l12-played-card-flight{0%{opacity:1;transform:translate3d(calc(var(--move-from-x) - 36px),calc(var(--move-from-y) - 50.4px),0) scale(var(--move-from-scale)) rotate(var(--move-from-rotation,0deg))}36%,58%{opacity:1;transform:translate3d(calc(var(--move-center-x) - 36px),calc(var(--move-center-y) - 50.4px),0) scale(var(--move-center-scale)) rotate(0);filter:drop-shadow(0 18px 14px rgba(0,0,0,.54))}88%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px),0) scale(var(--move-contact-scale)) rotate(var(--move-to-rotation,0deg));filter:drop-shadow(0 2px 3px rgba(0,0,0,.78))}100%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px),0) scale(var(--move-to-scale)) rotate(var(--move-to-rotation,0deg))}}
@keyframes l12-legion-entry-flight{0%{opacity:1;transform:translate3d(calc(var(--move-from-x) - 36px),calc(var(--move-from-y) - 50.4px),0) scale(var(--move-from-scale)) rotate(var(--move-from-rotation,0deg))}30%{opacity:1;transform:translate3d(calc(var(--move-center-x) - 36px),calc(var(--move-center-y) - 50.4px),0) scale(calc(var(--move-center-scale) * .96)) rotate(0)}40%,55%{opacity:1;transform:translate3d(calc(var(--move-center-x) - 36px),calc(var(--move-center-y) - 50.4px),0) scale(var(--move-center-scale)) rotate(0)}65%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px - var(--move-drop-lift)),0) scale(var(--move-raised-scale)) rotate(var(--move-to-rotation,0deg));filter:drop-shadow(0 34px 22px rgba(0,0,0,.42));animation-timing-function:cubic-bezier(.55,0,.9,.45)}82%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px),0) scale(var(--move-impact-scale)) rotate(var(--move-to-rotation,0deg))}92%,100%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px),0) scale(var(--move-to-scale)) rotate(var(--move-to-rotation,0deg))}}
@keyframes l12-legion-entry-handoff{0%{opacity:1;transform:translate3d(calc(var(--move-from-x) - 36px),calc(var(--move-from-y) - 50.4px),0) scale(var(--move-from-scale)) rotate(var(--move-from-rotation,0deg))}100%{opacity:1;transform:translate3d(calc(var(--move-to-x) - 36px),calc(var(--move-to-y) - 50.4px),0) scale(var(--move-to-scale)) rotate(var(--move-to-rotation,0deg))}}
@keyframes l12-legion-entry-impact{0%,66%{opacity:0;transform:scale(.45)}78%{opacity:var(--entry-impact-opacity,0);transform:scale(var(--entry-impact-mid-scale,.68))}100%{opacity:0;transform:scale(var(--entry-impact-end-scale,1.08))}}
@keyframes l12-disaster-card-back{0%,42%{opacity:1;transform:rotateY(0)}58%,100%{opacity:0;transform:rotateY(90deg)}}
@keyframes l12-disaster-card-front{0%,42%{opacity:0;transform:rotateY(-90deg)}58%,100%{opacity:1;transform:rotateY(0)}}
@media(max-width:700px){.moving-card small{bottom:-18px;font-size:var(--l12-board-copy,13px)}}
.zone-card-movement{z-index:902}
</style>
