import type { ActionEvent, Card, PlayerView, Prompt } from '../types'

export type VisualZone = 'hand' | 'library' | 'field' | 'graveyard' | 'relic' | 'master' | 'center' | 'disaster' | 'resolving' | 'attached'

// Presentation only: use the public action-time value, never printed power or
// a later field snapshot. Cap physical displacement without extending latency.
export function publicBattleMotionTroops(card: Pick<Card, 'hidden' | 'troops'> | undefined) {
  return card && !card.hidden && typeof card.troops === 'number' && Number.isFinite(card.troops)
    ? Math.max(0, card.troops) : undefined
}

export function battleMotionStrength(value: unknown) {
  return typeof value === 'number' && Number.isFinite(value) && value > 0
    ? Math.sqrt(Math.min(value, 10000) / 10000) : 0
}

export function movementTerminalTapped(to: VisualZone, eventCard: Pick<Card, 'instanceId' | 'tapped'> | undefined,
  publicPlacement: ActionEvent['playerPublicPlacement'], destinationTapped: boolean) {
  // AddEvent stores an action-time Card clone. A later authority revision can
  // already contain a second rest/ready action by the time the movement layer
  // resolves its destination DOM. Keep the first motion's terminal frame on
  // its own public fact so the next state owner begins at the same angle.
  if (to === 'field' || to === 'relic' || to === 'master' || to === 'attached') {
    const placementTapped = eventCard?.instanceId && publicPlacement?.instanceId === eventCard.instanceId
      ? publicPlacement.tapped : undefined
    return placementTapped ?? eventCard?.tapped ?? destinationTapped
  }
  return destinationTapped
}

export function isCardEffectPresentationEvent(event: ActionEvent) {
  return Boolean(event.effectSceneId && event.effectResultStatus !== 'declared'
    && (event.type === 'effect-result' || event.type === 'effect-trigger'
      || event.type === 'effect-response' || event.type === 'effect-activation'))
}

export function cardEffectPresentationCards(event: ActionEvent) {
  // Structured effect events publish the source first. Remaining cards are
  // targets/results and must not be presented as additional activators.
  if (isCardEffectPresentationEvent(event)) return event.cards?.slice(0, 1) ?? []
  return event.cards ?? []
}

function entryPresentationSource(event: ActionEvent) {
  const sourceInstanceId = event.playerLogSemantic?.sourceInstanceId ?? event.cards?.[0]?.instanceId
  if (!sourceInstanceId) return null
  const source = event.cards?.find(card => card.instanceId === sourceInstanceId)
  // Ordinary public event cards serialize identityKnown=false by default. That
  // flag only means "unknown" while the card is still covered; use the same
  // public/concealed contract as movement presentation instead of treating the
  // model default as a private identity signal.
  if (!source || isMovementCardConcealed(event, source)) return null
  return source
}

export function entryPresentationTransactionKey(event: ActionEvent) {
  const groupId = event.playerLogGroupId?.trim()
  const timing = event.playerLogTiming
  const source = entryPresentationSource(event)
  if (!groupId || (timing !== 'enter' && timing !== 'promotion-enter') || !source) return null
  return `${groupId}\u001f${timing}\u001f${source.instanceId}`
}

/**
 * A resolved entry effect is a text continuation only when its stable public
 * log identity matches a preceding authoritative play/put of the same source.
 * Missing metadata deliberately falls back to the existing full-card reveal.
 */
export type MovementSourceEvidence = 'event' | 'cursor' | 'hint' | 'play-contract' | 'fallback'

const visualZones = new Set<VisualZone>([
  'hand', 'library', 'field', 'graveyard', 'relic', 'master', 'center', 'disaster', 'resolving', 'attached',
])

export function movementOriginZone(value: unknown): VisualZone | null {
  return typeof value === 'string' && visualZones.has(value as VisualZone)
    ? value as VisualZone : null
}

/** The public master anchor deliberately has no stored entity ID. Bind it only
 * for an identified public master entity crossing its own seat's master zone. */
export function persistentMasterMovementAnchorId(event: Pick<ActionEvent, 'playerIndex'>,
  card: Card | undefined, from: VisualZone, to: VisualZone, players: PlayerView[]) {
  if ((from !== 'master' && to !== 'master') || event.playerIndex === undefined
    || !card?.instanceId || card.cardType !== 'master' || card.isMasterLegion !== true
    || card.hidden || !card.cardId) return null
  const player = players.find(player => player.playerIndex === event.playerIndex)
  return player?.master.masterId === card.cardId ? `master-${player.playerIndex}` : null
}

// The public seat anchor carries no private id. Only a public return for
// this seat's current master proves which moving instance it represents.
export function returnedMasterLegion(player: PlayerView, events: ActionEvent[]) {
  if (player.master.deployedAsLegion) return
  for (let i = events.length - 1; i >= 0; i--) {
    const event = events[i]!
    if (event.playerIndex !== player.playerIndex || (event.type !== 'return' && event.type !== 'leave')) continue
    const returning = event.cards?.find(card =>
      persistentMasterMovementAnchorId(event, card, 'field', 'master', [player]) !== null)
    if (returning) return returning
  }
}

// Piles render just their public top. Readers and prompt art are separate views.
export function movingZoneFaces(player: PlayerView, events: ActionEvent[], owned: ReadonlySet<string>) {
  const covers = (card?: Card | null) => Boolean(card?.instanceId && owned.has(card.instanceId))
  return {
    master: owned.size > 0 && covers(returnedMasterLegion(player, events)),
    library: covers(player.libraryTop),
    graveyard: covers(player.graveyard?.at(-1)),
  }
}

export function resolveMovementSourceZone(originZone: unknown, instanceId: string | undefined,
  fallback: VisualZone, cursorZone?: VisualZone, hintedZone?: VisualZone):
  { zone: VisualZone; evidence: MovementSourceEvidence } {
  const explicit = movementOriginZone(originZone)
  if (explicit) return { zone:explicit, evidence:'event' }
  if (!instanceId) return { zone:fallback, evidence:'fallback' }
  if (cursorZone) return { zone:cursorZone, evidence:'cursor' }
  if (hintedZone) return { zone:hintedZone, evidence:'hint' }
  return { zone:fallback, evidence:'fallback' }
}

export function entryMovementTransactionKey(event: ActionEvent, from: VisualZone, to: VisualZone,
  sourceEvidence: MovementSourceEvidence) {
  const transactionKey = entryPresentationTransactionKey(event)
  const source = entryPresentationSource(event)
  const ordinaryLegionEntry = source?.cardType === 'legion'
    && (event.type === 'play' || event.type === 'put')
    && (from === 'hand' || from === 'resolving') && to === 'field'
  const ordinaryArtifactEntry = source?.cardType === 'artifact'
    && event.type === 'play' && from === 'hand' && to === 'relic'
  if (!transactionKey || !source || (!ordinaryLegionEntry && !ordinaryArtifactEntry)
    || (event.type !== 'play' && event.type !== 'put')
    || sourceEvidence === 'fallback'
    || (sourceEvidence === 'play-contract'
      && (event.type !== 'play' || event.playerLogTiming !== 'enter'))) return null
  return transactionKey
}

export function entryEffectContinuationTransaction(event: ActionEvent, ownsEntryMovement: (transactionKey: string) => boolean) {
  if (!isCardEffectPresentationEvent(event)) return null
  const transactionKey = entryPresentationTransactionKey(event)
  if (!transactionKey) return null
  return ownsEntryMovement(transactionKey) ? transactionKey : null
}

/**
 * A terminal effect keeps its text but drops the second full-card reveal only
 * after every referenced authority fact has actually started a presentation.
 * Missing, malformed, legacy, or partly unclaimed references retain the
 * existing full-card fallback; this function never guesses from card identity
 * or neighbouring event sequences.
 */
export function effectResultPresentationFactContinuation(event: ActionEvent,
  ownsPresentationFact: (sequence: number) => boolean) {
  if (event.type !== 'effect-result') return null
  const sequences = [...new Set((event.playerPresentationFactSequences ?? [])
    .filter(sequence => Number.isSafeInteger(sequence) && sequence > 0))]
  if (sequences.length === 0 || sequences.length !== (event.playerPresentationFactSequences?.length ?? 0)) return null
  return sequences.every(ownsPresentationFact) ? sequences : null
}

export function movementCardsForEvent(event: ActionEvent) {
  if (event.type === 'move' || event.type === 'attach' || event.type === 'mill') return event.cards ?? []
  return (event.cards ?? []).slice(0, 1)
}

export type MovementClaimState = {
  initialized: boolean
  lastSequence: number
  claimedKeys: Set<string>
  zoneInitialized: boolean
  zoneRevision: number
  zones: Map<string, VisualZone>
  transactionKeys: Set<string>
}

export function createMovementClaimState(): MovementClaimState {
  return {
    initialized: false,
    lastSequence: 0,
    claimedKeys: new Set<string>(),
    zoneInitialized: false,
    zoneRevision: 0,
    zones: new Map<string, VisualZone>(),
    transactionKeys: new Set<string>(),
  }
}

export function resetMovementClaimState(state: MovementClaimState, baselineSequence = 0,
  baselineRevision = 0, baselineZones = new Map<string, VisualZone>()) {
  // An explicit match reset establishes a baseline even when the new match has
  // no events yet. Its first later movement is live and must be animated.
  state.initialized = true
  state.lastSequence = baselineSequence
  state.claimedKeys.clear()
  state.zoneInitialized = true
  state.zoneRevision = baselineRevision
  state.zones = new Map(baselineZones)
  state.transactionKeys.clear()
}

// 一次性排查开关：localStorage['l12-move-debug']='1' 后刷新页面，控制台会打印动作领取链的每个分支。
const moveDebug = () => typeof localStorage !== 'undefined' && localStorage.getItem('l12-move-debug') === '1'

export function claimFreshMovementEvents(events: ActionEvent[], state: MovementClaimState) {
  // Reconnect windows may be unordered. Collect bounds and new events in
  // one pass, without spreading the whole history into function arguments.
  let highest = 0
  let oldestRetained = events.length ? Infinity : 0
  let ordered = true
  const fresh: ActionEvent[] = []
  for (const event of events) {
    const sequence = event.sequence
    highest = Math.max(highest, sequence)
    oldestRetained = Math.min(oldestRetained, sequence)
    if (state.initialized && sequence > state.lastSequence) {
      if (fresh.length && sequence < fresh[fresh.length - 1]!.sequence) ordered = false
      fresh.push(event)
    }
  }
  if (!state.initialized) {
    state.initialized = true
    state.lastSequence = highest
    return []
  }
  if (!ordered) fresh.sort((left, right) => left.sequence - right.sequence)
  if (moveDebug()) console.debug('[l12-move] claim', { cursor: state.lastSequence, highest, fresh: fresh.length,
    types: fresh.map(event => event.type).slice(0, 8) })
  // Commit the authoritative cursor before image decoding, nextTick, or the
  // global sequence coordinator can yield. Vue watchers may re-enter while
  // those asynchronous steps are pending; the same snapshot must not be
  // claimed a second time.
  state.lastSequence = Math.max(state.lastSequence, highest)
  for (const key of state.claimedKeys) {
    const separator = key.indexOf(':')
    if (separator > 0 && Number(key.slice(0, separator)) < oldestRetained) state.claimedKeys.delete(key)
  }
  return fresh
}

export function movementFactKey(event: ActionEvent, cardIndex: number, card: Card | undefined,
  from: VisualZone, to: VisualZone) {
  return `${event.sequence}:${cardIndex}:${card?.instanceId ?? 'cardless'}:${from}>${to}`
}

export function claimMovementFact(state: MovementClaimState, key: string) {
  if (state.claimedKeys.has(key)) return false
  state.claimedKeys.add(key)
  return true
}

export type MovementTransactionFact = {
  key: string
  sequence: number
  cardIndex: number
  instanceId: string
  from: VisualZone
  to: VisualZone
  allowSameZone?: boolean
}

export function movementTransactionKey(revision: number, fact: MovementTransactionFact) {
  return `${revision}:${fact.instanceId}:${fact.from}>${fact.to}`
}

export type MovementTransactionBatch = {
  revision: number
  cursor: Map<string, VisualZone>
  transactionKeys: Set<string>
}

export function beginMovementTransactionBatch(state: MovementClaimState, revision: number,
  authoritativeZones: Map<string, VisualZone>): MovementTransactionBatch | null {
  if (!state.zoneInitialized) {
    state.zoneInitialized = true
    state.zoneRevision = revision
    state.zones = new Map(authoritativeZones)
    return null
  }
  // 只拒绝过期快照。相同 revision 不能一律拒绝：我方出牌的权威回包常与已处理的批次同修订号，
  // 一律拒绝会把「自己打出的牌」整批丢弃（对手出牌 revision 递增所以一直正常）。
  // 重复位移由 state.transactionKeys / batch.cursor 去重，不依赖这条判定。
  if (revision < state.zoneRevision) {
    if (moveDebug()) console.debug('[l12-move] batch rejected', { revision, zoneRevision: state.zoneRevision })
    return null
  }
  return { revision, cursor: new Map(state.zones), transactionKeys: new Set<string>() }
}

export function claimMovementTransaction(state: MovementClaimState, batch: MovementTransactionBatch,
  fact: MovementTransactionFact) {
  if (fact.from === fact.to) {
    if (!fact.allowSameZone) return false
    return claimMovementFact(state, fact.key)
  }
  const current = batch.cursor.get(fact.instanceId)
  if (current !== undefined && current !== fact.from) {
    if (moveDebug()) console.debug('[l12-move] cursor mismatch', { instanceId: fact.instanceId, from: fact.from,
      to: fact.to, cursor: current })
    return false
  }
  const transactionKey = movementTransactionKey(batch.revision, fact)
  if (batch.transactionKeys.has(transactionKey)) return false
  batch.transactionKeys.add(transactionKey)
  batch.cursor.set(fact.instanceId, fact.to)
  return true
}

export function finalizeMovementTransactionBatch(state: MovementClaimState, batch: MovementTransactionBatch,
  authoritativeZones: Map<string, VisualZone>) {
  state.zoneRevision = batch.revision
  state.zones = new Map(authoritativeZones)
  state.transactionKeys = new Set(batch.transactionKeys)
}

/**
 * Claims the semantic zone migrations represented by a snapshot. Event
 * sequence remains the identity for genuine same-zone moves, while cross-zone
 * moves are consumed against a simulated authoritative zone cursor. This
 * collapses play/put/enter descriptions of one migration without using time
 * windows, and still admits leave -> re-enter chains and concurrent cards.
 */
export function claimMovementTransactions(state: MovementClaimState, revision: number,
  authoritativeZones: Map<string, VisualZone>, facts: MovementTransactionFact[]) {
  const batch = beginMovementTransactionBatch(state, revision, authoritativeZones)
  if (!batch) return []
  const claimed: MovementTransactionFact[] = []
  for (const fact of facts) if (claimMovementTransaction(state, batch, fact)) claimed.push(fact)
  finalizeMovementTransactionBatch(state, batch, authoritativeZones)
  return claimed
}

export function isAuthoritativePublicFaceMovement(event: ActionEvent, from?: VisualZone, to?: VisualZone) {
  return (event.type === 'reveal' && from === 'library' && to === 'hand'
      && event.effectSceneId?.endsWith(':presentation:search-hit') === true)
    || (event.type === 'mill' && from === 'library' && to === 'graveyard')
    || (event.type === 'return' && from === 'graveyard' && to === 'library')
}

export function isMovementCardConcealed(event: ActionEvent, card: Card | undefined, from?: VisualZone, to?: VisualZone) {
  // These events have already made the moving identity public. Their animation
  // presents the authoritative card face even though one endpoint is a hidden
  // library. The settled library pile remains concealed by the board itself.
  if (isAuthoritativePublicFaceMovement(event, from, to) && card?.cardId && card.cardId !== 'hidden-card')
    return event.type === 'reveal' && card.hidden === true && card.identityKnown !== true
  // Other movement out of a normal library must not infer its top identity.
  if (from === 'library') return true
  // identityKnown is meaningful only for a card that is still covered. Normal
  // authoritative event cards keep the model default false even after their
  // identity has become public (for example, an opponent playing from hand).
  if (!card || event.type === 'counter-set') return true
  if (!card.cardId || card.cardId === 'hidden-card') return true
  return card.hidden === true && card.identityKnown !== true
}

export function isCombatDefeatLeaveEvent(event: ActionEvent) {
  // 只认权威离场事实（EFF-06）；旧文本正则会把替代/免死文本误判成阵亡。
  return event.type === 'leave' && event.playerDeparture?.code === 'defeat'
}

const destinationTypes = new Set(['grave', 'discard', 'return', 'move', 'derived-vanished'])

// A dedicated destination wins even when it precedes the leave. Build the
// lookup only for batches with a leave, never across revisions or seats.
export function createLeaveMatcher(batchEvents: ActionEvent[]) {
  let destinations: Set<string> | undefined
  return (event: ActionEvent) => {
    if (event.type !== 'leave' || !event.cards?.length) return false
    if (!destinations) {
      destinations = new Set<string>()
      for (const candidate of batchEvents) {
        if (!destinationTypes.has(candidate.type)) continue
        for (const card of candidate.cards ?? []) destinations.add(card.instanceId)
      }
    }
    for (const card of event.cards) if (destinations.has(card.instanceId)) return true
    return false
  }
}

export function leaveMovementDestination(event: ActionEvent): VisualZone {
  if (event.cards?.[0]?.isMasterLegion || /返回.*主宰区/.test(event.text)) return 'master'
  if (/返回.*手牌|加入.*手牌/.test(event.text)) return 'hand'
  if (/返回.*牌库|牌库顶|牌库底/.test(event.text)) return 'library'
  // A card that is explicitly removed/vanished has no graveyard destination.
  // Let it leave toward the neutral presentation anchor instead of implying a
  // graveyard move that never happened in the authoritative state.
  if (/移出|移除|消灭|不进入其他区域/.test(event.text)) return 'center'
  return 'graveyard'
}

function promptZone(value: string | undefined): VisualZone | null {
  if (value === '手牌') return 'hand'
  if (value === '牌库') return 'library'
  if (value === '墓地') return 'graveyard'
  if (value === '战场') return 'field'
  if (value === '圣物区') return 'relic'
  if (value === '主宰区') return 'master'
  return null
}

export function collectPromptSourceZoneHints(prompts: Prompt[]) {
  const result = new Map<string, VisualZone>()
  for (const prompt of prompts) for (const [key, value] of Object.entries(prompt.data ?? {})) {
    if (!key.endsWith(':zone')) continue
    const zone = promptZone(value)
    if (zone) result.set(key.slice(0, -':zone'.length), zone)
  }
  return result
}

export type VisualFieldState = { instanceId: string; tapped: boolean; zone?: 'field' | 'relic' | 'master' }

export type CardStateTransitionClaim = {
  instanceId: string
  fromTapped: boolean
  toTapped: boolean
  revision: number
  transactionKey: string
  /**
   * Orders the visual handoff without claiming that a legacy snapshot delta is
   * an explicit presentation fact.  Explicit facts use their event sequence;
   * the compatibility fallback uses the accepted event watermark for the same
   * authority revision.
   */
  orderingSequence: number
  presentationFactSequence?: number
  attackSequence?: number
  attackTroops?: number
  attackTargetInstanceId?: string
  attackTargetPlayerIndex?: number
}

export type CardStateClaimState = {
  initialized: boolean
  revision: number
  lastEventSequence: number
  states: Map<string, VisualFieldState>
}

export function createCardStateClaimState(): CardStateClaimState {
  return { initialized: false, revision: 0, lastEventSequence: 0, states: new Map<string, VisualFieldState>() }
}

export function resetCardStateClaimState(state: CardStateClaimState, revision: number,
  states: Map<string, VisualFieldState>, baselineEventSequence = state.lastEventSequence) {
  state.initialized = true
  state.revision = revision
  state.lastEventSequence = baselineEventSequence
  state.states = new Map(states)
}

export function claimCardStateTransitions(state: CardStateClaimState, revision: number,
  states: Map<string, VisualFieldState>, events: ActionEvent[] = []): CardStateTransitionClaim[] {
  const highestEventSequence = Math.max(0, ...events.map(event => event.sequence))
  if (!state.initialized) {
    // 基线序号必须是"本次之前已消费的最后一个事件"，不能用当前最大序号：
    // 否则本批里已经存在的状态事实（回合开始转活跃就属于这一类）会被判为旧事件，
    // 永远领不到，表现为"有事实但 claimed=0、没有过渡"。
    resetCardStateClaimState(state, revision, states, 0)
    return []
  }
  // One revision is one authority transaction. Replaced objects, duplicate
  // envelopes, or a stale snapshot must not mutate the accepted visual state.
  if (revision <= state.revision) return []
  const freshEvents = events.filter(event => event.sequence > state.lastEventSequence)
    .sort((left, right) => left.sequence - right.sequence)
  const pendingAttacks = new Map<string, ActionEvent>()
  const decorateAttack = (change: Pick<CardStateTransitionClaim, 'instanceId' | 'fromTapped' | 'toTapped'>,
    attack = pendingAttacks.get(change.instanceId)) => (
    !change.fromTapped && change.toTapped && attack ? {
      attackSequence: attack.sequence,
      attackTroops: publicBattleMotionTroops(attack.cards?.[0]),
      attackTargetInstanceId: attack.cards?.[1]?.instanceId,
      attackTargetPlayerIndex: attack.playerIndex === undefined
        ? undefined : 1 - attack.playerIndex,
    } : {})
  const cursor = new Map(state.states)
  const explicitChanges: CardStateTransitionClaim[] = []
  for (const event of freshEvents) {
    const attackerId = event.cards?.[0]?.instanceId
    if (event.type === 'attack' && attackerId) pendingAttacks.set(attackerId, event)
    const fact = event.playerCardStateTransition
    if (!fact || !fact.instanceId || fact.fromTapped === fact.toTapped) continue
    const current = cursor.get(fact.instanceId)
    // 事实自带 before/after 是权威依据；游标可能已被同批快照推进到目标态。
    // 只有"游标已是目标态"才跳过，避免重复播放；不再要求起点严格等于 fromTapped。
    if (!current || current.tapped === fact.toTapped) continue
    const change = {
      instanceId: fact.instanceId,
      fromTapped: fact.fromTapped,
      toTapped: fact.toTapped,
      revision,
      orderingSequence: event.sequence,
      presentationFactSequence: event.sequence,
      transactionKey: `${event.sequence}:${fact.instanceId}:${fact.fromTapped ? 'rested' : 'active'}>${fact.toTapped ? 'rested' : 'active'}`,
    }
    const attack = !change.fromTapped && change.toTapped ? pendingAttacks.get(change.instanceId) : undefined
    explicitChanges.push({ ...change, ...decorateAttack(change, attack) })
    if (attack || change.fromTapped || !change.toTapped) pendingAttacks.delete(change.instanceId)
    cursor.set(fact.instanceId, { instanceId: fact.instanceId, tapped: fact.toTapped })
  }
  const fallbackChanges = changedTappedStates(cursor, states).filter(change => {
    const priorZone = cursor.get(change.instanceId)?.zone
    const nextZone = states.get(change.instanceId)?.zone
    // A zone migration carries its terminal orientation. The metadata frame
    // and a relic becoming a legion are not independent rest/ready actions.
    if (priorZone && nextZone && priorZone !== nextZone) return false
    // A combined snapshot can start and finish with the same master anchor.
    // Its returning legion already carries the terminal rotation. Do not also
    // animate a synthetic turn of the seat. Explicit later facts still win.
    if (nextZone === 'master' && freshEvents.some(event =>
      (event.type === 'return' || event.type === 'leave')
      && event.playerIndex != null && change.instanceId === `master-${event.playerIndex}`
      && event.cards?.some(card => card.cardType === 'master' && card.isMasterLegion === true
        && !card.hidden && card.instanceId && card.tapped === change.toTapped))) return false
    const lastEvent = [...freshEvents].reverse().find(event =>
      event.cards?.some(card => card.instanceId === change.instanceId))
    if (!lastEvent || (lastEvent.type !== 'put' && lastEvent.type !== 'enter')) return true
    const card = lastEvent.cards?.find(card => card.instanceId === change.instanceId)
    if (!card || card.hidden || card.tapped !== change.toTapped) return true
    // Legacy master snapshots do not expose the stored identity or originZone.
    // An earlier return of this exact public master entity proves the boundary
    // within a return -> redeploy batch; a later real state fact is never lost.
    const returnedMaster = card.cardType === 'master' && card.isMasterLegion === true
      && freshEvents.some(event => event.sequence < lastEvent.sequence && event.type === 'return'
        && event.cards?.some(previous => previous.instanceId === card.instanceId
          && !previous.hidden && previous.isMasterLegion === true && previous.cardId === card.cardId))
    const explicitBoundary = lastEvent.originZone === 'master'
      ? card.cardType === 'master' && card.isMasterLegion === true
      : lastEvent.originZone === 'relic' && card.cardType === 'artifact'
    return !returnedMaster && !explicitBoundary
  }).map(change => {
    const orderingSequence = freshEvents.at(-1)?.sequence ?? state.lastEventSequence
    return {
      ...change,
      revision,
      orderingSequence,
      transactionKey: `${revision}:${change.instanceId}:${change.fromTapped ? 'rested' : 'active'}>${change.toTapped ? 'rested' : 'active'}`,
      ...decorateAttack(change),
    }
  })
  resetCardStateClaimState(state, revision, states, Math.max(state.lastEventSequence, highestEventSequence))
  return [...explicitChanges, ...fallbackChanges]
}

export function collectVisualFieldState(players: PlayerView[]) {
  const result = new Map<string, VisualFieldState>()
  for (const player of players) {
    for (const card of player.field.flat()) if (card) result.set(card.instanceId, { instanceId: card.instanceId, tapped: card.tapped, zone:'field' })
    for (const relic of [player.relic, ...(player.extraRelics ?? [])])
      if (relic) result.set(relic.instanceId, { instanceId: relic.instanceId, tapped: relic.tapped, zone:'relic' })
    if (!player.master.deployedAsLegion)
      result.set(`master-${player.playerIndex}`, { instanceId: `master-${player.playerIndex}`, tapped: Boolean(player.master.tapped), zone:'master' })
  }
  return result
}

export function collectKnownCardZones(players: PlayerView[]) {
  const result = new Map<string, VisualZone>()
  const append = (cards: Array<Card | null | undefined> | undefined, zone: VisualZone) => {
    for (const card of cards ?? []) if (card?.instanceId) result.set(card.instanceId, zone)
  }
  for (const player of players) {
    append(player.hand, 'hand')
    append(player.graveyard, 'graveyard')
    append(player.resolving, 'resolving')
    append([player.libraryTop], 'library')
    append([player.relic, ...(player.extraRelics ?? [])], 'relic')
    for (const fieldCard of player.field.flat()) {
      append([fieldCard], 'field')
      append(fieldCard?.attachedCards, 'attached')
    }
  }
  return result
}

export function changedTappedStates(previous: Map<string, VisualFieldState>, next: Map<string, VisualFieldState>) {
  const changes: Array<{ instanceId: string; fromTapped: boolean; toTapped: boolean }> = []
  for (const [instanceId, nextState] of next) {
    const prior = previous.get(instanceId)
    if (prior && prior.tapped !== nextState.tapped)
      changes.push({ instanceId, fromTapped: prior.tapped, toTapped: nextState.tapped })
  }
  return changes
}
