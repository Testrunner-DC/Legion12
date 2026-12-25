import fs from 'node:fs'
import path from 'node:path'
import assert from 'node:assert/strict'
import './test-battle-animation-precedence.mjs'
import './test-entry-drop-impact.mjs'
import './test-entry-before-effect-lifecycle-20261026.mjs'
import './test-battlefield-impact-context-20261026.mjs'
import './test-card-state-3d-handoff-20261025.mjs'
import './test-combat-3d-ownership-20261025.mjs'
import './test-prompt-auto-focus-single-owner.mjs'
import './test-public-reveal-owner-lifecycle.mjs'
import './test-preparation-waiting-summary.mjs'

const root = process.cwd()
const read = file => fs.readFileSync(path.join(root, file), 'utf8').replace(/\r\n?/g, '\n')
const motion = read('src/l12/motion.css')
const main = read('src/main.ts')
const app = read('src/App.vue')
const hand = read('src/l12/game/HandArea.vue')
const movement = read('src/l12/game/ZoneMovementPresentationLayer.vue')
const combat = read('src/l12/game/CombatMotionPresentationLayer.vue')
const stateTransition = read('src/l12/game/CardStateTransitionLayer.vue')
const attackConnection = read('src/l12/game/AttackConnectionPresentationLayer.vue')
const attackConnectionProjection = read('src/l12/game/attackConnectionPresentation.ts')
const visibilityLease = read('src/l12/game/authoritativeCardVisibility.ts')
const sharedPixelCapture = read('src/l12/game/authoritativeCardVisualSnapshot.ts')
const visualProjection = read('src/l12/game/visualTransitionProjection.ts')
const coordinator = read('src/l12/game/presentationSequenceCoordinator.ts')
const mobileViewport = read('src/l12/mobileViewport.ts')
const board = read('src/l12/game/GameBoard.vue')
const tile = read('src/l12/CardTile.vue')
const between = (source, start, end) => {
  const first = source.indexOf(start)
  const last = source.indexOf(end, first + start.length)
  return first >= 0 && last > first ? source.slice(first, last) : ''
}
const statePreparation = between(stateTransition, 'function createPreparedTransition(', '\nfunction beginTransition(')
const statePixelCapture = sharedPixelCapture
const stateFinalization = between(stateTransition, 'function finalizeActive(', '\nfunction cancelActive(')
const zonePreparation = between(movement, 'function createMovementHolder(', '\nfunction showNext(')
const zoneTargetCover = between(movement, 'function coverTarget(', '\nfunction disposeMovementHolder(')
const stateTargetCover = between(stateTransition, 'function coverTransitionTarget(', '\nlet wrapper:')
const cloneStyleIsVisible = source => /Object\.assign\(sourceGhost\.style,\s*\{[^}]*visibility:\s*'visible'/.test(source)
const hasZoneCloneOwnership = source => {
  const preparation = between(source, 'function createMovementHolder(', '\nfunction showNext(')
  const capture = source.indexOf('snapshotDecodedAuthoritativeCardVisual(pixelSource, sourceGhost)')
  const holder = source.indexOf('if (start.ghost && !draft.disasterReveal) createMovementHolder(draft, start.ghost)')
  return cloneStyleIsVisible(preparation)
    && preparation.includes("sourceGhost.classList.remove('tapped', 'selected')")
    && preparation.indexOf("visibility: 'visible'") < preparation.indexOf('wrapper.appendChild(sourceGhost)')
    && preparation.includes("visibility: 'hidden'")
    && source.includes('let sourceGhost = draft.disasterReveal ? disasterPublicSourceGhost()')
    && source.includes(': publicHolder instanceof HTMLElement')
    && source.includes("? resolveAuthoritativeCardVisibilitySurface(publicHolder) : publicHolder")
    && source.includes('usesGraveyardAnchor ? genericPublicSourceGhost(draft.from) : pixelSource?.cloneNode(true)')
    && source.includes('pixelSource instanceof HTMLElement && !usesGraveyardAnchor && !draft.disasterReveal')
    && capture >= 0 && holder > capture
    && source.includes('if (movement?.disasterReveal && movement.sourceGhost && !movement.holderWrapper)')
    && source.includes('|| !createMovementHolder(movement, movement.sourceGhost)')
}
const hasSemanticZoneGeometry = source => source.includes('function cardElementInZone(instanceId: string | undefined, zone: Zone, masterAnchorInstanceId?: string)')
  && source.includes("const anchorId = zone === 'master' && masterAnchorInstanceId ? masterAnchorInstanceId : instanceId")
  && source.includes("element.closest('[data-l12-zone]')?.getAttribute('data-l12-zone') === zone")
  && source.includes('cardElementInZone(movement.card?.instanceId, movement.to, movement.masterAnchorInstanceId)')
  && source.includes('cardElementInZone(draft.card?.instanceId, draft.from, draft.masterAnchorInstanceId)')
const hasCurrentAuthorityOwnership = source => source.includes('function authorityVisibilityElement(movement: Movement)')
  && source.includes('const instanceId = movement.card?.instanceId')
  && source.includes('[data-l12-game-stage] [data-card-instance-id="${CSS.escape(instanceId)}"]')
  && source.includes('return current ?? destinationElement(movement)')
  && source.split('const destination = authorityVisibilityElement(movement)').length === 4
const stateLayerMarkup = board.slice(board.indexOf('<CardStateTransitionLayer'),
  board.indexOf('/>', board.indexOf('<CardStateTransitionLayer')) + 2)
const zoneLayerMarkup = board.slice(board.indexOf('<ZoneMovementPresentationLayer'),
  board.indexOf('/>', board.indexOf('<ZoneMovementPresentationLayer')) + 2)
const hasZoneFlightArcAndSettle = source => {
  const frames = between(source, 'const lift = -Math.min(40', '\n        if (movement.playedCard')
  const arc = frames.indexOf('offset: .5')
  const contact = frames.indexOf('opacity: 1, offset: .88')
  const settled = frames.indexOf('scale(${scale})', contact)
  return frames.includes('Math.hypot(dx, dy) * .08') && frames.includes('dy / 2 + lift')
    && frames.includes('scale(${scale * .985})') && !frames.includes('scaleX')
    && arc >= 0 && contact > arc && settled > contact
}
const attackRestFrames = source => between(source,
  '] : [\n        { transform: startPose }', '\n      ]\n      // Attack keyframe offsets')
const hasAttackLungeAndRest = source => {
  const frames = attackRestFrames(source)
  const phases = ['offset: .18', 'offset: .42', 'offset: .56', 'offset: .82']
  let cursor = -1
  for (const phase of phases) {
    const next = frames.indexOf(phase, cursor + 1)
    if (next <= cursor) return false
    cursor = next
  }
  return frames.includes('pose(lungeX * .08') && frames.includes('pose(lungeX, lungeY')
    && frames.includes("{ transform: endPose, filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))' }")
    && !/,\s*1\.\d+\),/.test(frames)
}

const guidance = read('src/l12/tutorial/TutorialGuidanceOverlay.vue')
const victory = read('src/l12/game/OsirisVictorySequence.vue')
const selector = read('src/l12/SavedDeckSelector.vue')
const checks = [
  ['tutorial and deck choices share brass without changing cover motion',
    [guidance, selector].every(s => s.includes('var(--l12-brass-face,') && s.includes('var(--l12-brass-depth)'))
    && motion.includes('--l12-brass-face:') && guidance.includes('tutorial-step-copy')],
  ['victory fits the canvas and keeps skip and completion',
    victory.includes('container-type:size') && victory.includes('min(88cqw,80cqh,660px)')
    && victory.includes('setTimeout(finish, 7000)') && victory.includes("event.key === 'Escape'")
    && victory.includes('data-ui-contract="osiris-victory-skip"')],
  ['impact material matches across the transferred and rendered card',
    movement.includes("border:'1px solid #f6d891'") && movement.includes('border:1px solid #f6d891')
    && movement.split('0 0 10px #e5b55d88,inset 0 0 6px #f1cb7144').length === 3],
  ['motion tokens imported once', main.includes("import './l12/motion.css'")],
  ['five duration tokens', [1, 2, 3, 4, 5].every(n => motion.includes(`--l12-dur-${n}:`))],
  ['preference scale consumed', motion.includes('var(--l12-animation-scale, 1)')],
  ['reduced motion fallback', motion.includes('prefers-reduced-motion: reduce')],
  ['dead motion duration removed', !app.includes('--l12-motion-duration')],
  ['immersive and site route transitions', app.includes('name="page-fade"') && app.includes('name="page-slide"')],
  ['hand FLIP anchors', hand.includes('useFlip') && hand.includes('data-flip-id')],
  ['public hand-add presentation preserved', movement.includes('publicHandAddCaption') && movement.includes("event.type === 'reveal' && /加入手牌/")],
  ['zone flight arc, .88 contact compression and terminal settle', hasZoneFlightArcAndSettle(movement)],
  ['template flights release their authority lease on finish and cancellation',
    between(movement, '  const finish = () => {', '\n  try {').includes('if (!movement.visualOwner) revealTarget(movement)')
    && between(movement, 'function cancelActiveMovement()', '\nfunction reset()').includes('if (movement && !movement.visualOwner) revealTarget(movement)')
    // 取消时必须把飞行体/持有者从 DOM 移除：只置空引用会把克隆永久留在画面上，
    // 表现为"已经返回主宰区的军团仍留在战场位置的幽灵"。
    && between(movement, 'function cancelActiveMovement()', '\nfunction reset()').includes('activeGhostWrapper.remove()')
    && between(movement, 'function cancelActiveMovement()', '\nfunction reset()').includes('movement.holderWrapper.remove()')
    // 取消必须走统一回收（取消预约、释放租约、移除节点），不能只删 DOM。
    && between(movement, 'function cancelActiveMovement()', '\nfunction reset()').includes('disposeMovementHolder(movement)')],
  ['the visible movement debug panel never opens from a persisted localStorage flag alone',
    /debugOn\.value = new URLSearchParams\(window\.location\.search\)\.has\('movedebug'\)/.test(movement)
    && !/debugOn\.value[\s\S]{0,200}localStorage/.test(movement)],
  ['attack lunge and rest share one visible transaction', statePreparation.includes("holderWrapper.dataset.motionKind = transition.attackSequence === undefined ? 'state' : 'attack-rest'")
    && hasAttackLungeAndRest(stateTransition)
    && !combat.includes("event.type === 'attack' &&") && !combat.includes("event.type === 'attack') animateAttack")],
  ['one authority attack owns one directional connection without the fixed decorative slash',
    board.includes("import AttackConnectionPresentationLayer from './AttackConnectionPresentationLayer.vue'")
    && board.includes('<AttackConnectionPresentationLayer :pending-defense="game.pendingDefense" :events="game.recentEvents ?? []"')
    && !board.includes('class="combat-trace"') && !board.includes('.combat-trace{')
    && attackConnection.includes('data-ui-contract="authoritative-attack-connection"')
    && attackConnectionProjection.includes("return attack ? { kind: 'intro', sequence: attack.sequence } : { kind: 'retain' }")
    && attackConnectionProjection.includes('event.sequence > state.lastEventSequence')],
  ['attack connection baselines recovery and replay while retaining mobile and explicit animation-off safety',
    attackConnectionProjection.includes('input.synchronizing || input.revision < state.revision')
    && attackConnectionProjection.includes("return { kind: input.pending ? 'baseline' : 'none' }")
    && attackConnection.includes('attackConnectionGeometry(viewportRect(source), viewportRect(target), viewport.width)')
    && attackConnection.includes("addEventListener('transitionend', cardSettled)")
    && attackConnection.includes("addEventListener('l12-viewport-change', refreshGeometry)")
    && attackConnection.includes('if (!(source instanceof HTMLElement) || !(target instanceof HTMLElement))')
    && attackConnection.includes('.attack-connection-layer.is-paused .attack-connection-orb{visibility:hidden}')
    && attackConnection.includes('html[data-l12-animation="off"]')
    && !attackConnection.includes('prefers-reduced-motion')],
  ['authoritative state layer solely owns ready and rest motion', !motion.includes('l12-rest-settle')
    && !motion.includes('.formation-slot .card-tile.tapped')
    && stateLayerMarkup.includes(':paused="modalPresentationPaused"')
    && !stateLayerMarkup.includes(':paused="passivePresentationPaused"')],
  ['authoritative zone movement cannot replay after a blocking prompt',
    zoneLayerMarkup.includes(':paused="modalPresentationPaused"')
    && !zoneLayerMarkup.includes(':paused="passivePresentationPaused"')],
  ['authority boundaries invalidate pending public presentations before late grants',
    board.includes('function resetCardPresentations()')
    && board.includes('presentationEpoch++')
    && board.includes('if (epoch !== presentationEpoch) {\n    release()\n    return\n  }')
    && board.includes('publicRevealWaitingReservation?.cancel()')
    && board.includes('publicRevealWaiting = false')
    && board.includes('publicRevealQueue.length = 0')
    && board.includes('diceRevealQueue.length = 0')
    && board.includes('cardPresentationCoordinator.reset()')
    && board.includes('const newMatch = resetMatchId !== presentationBaselineMatchId')
    && board.includes('lastPublicRevealSequence.value = newMatch ? baseline : Math.max(lastPublicRevealSequence.value, baseline)')
    && board.includes('lastHiddenRevealSequence.value = newMatch ? baseline : Math.max(lastHiddenRevealSequence.value, baseline)')
    && board.includes('lastDiceSequence.value = newMatch ? baseline : Math.max(lastDiceSequence.value, baseline)')],
  ['site and battle modal language', motion.includes('.site-modal-mask > .site-modal')
    && motion.includes('.l12-prompt-overlay:not(.passive-waiting) > .prompt-panel')
    && motion.includes('.mobile-safe-overlay:not(.passive-waiting) > :not(button)')],
  ['ready and rest snapshot handoff', board.includes('<CardStateTransitionLayer') && stateTransition.includes("flush: 'pre', immediate: true")
    && stateTransition.includes('const sourceGhost = source.cloneNode(true)') && stateTransition.includes('sourceGhost.style.visibility = \'visible\'')
    && stateTransition.includes('sourceRect: { left: sourceRect.left') && stateTransition.includes('acquireAuthoritativeCardVisibility(target)')],
  ['zone movement clones never inherit a temporary hidden authority lease', hasZoneCloneOwnership(movement)],
  ['disaster reveal owns an official back before decoded face and releases the exact current slot',
    movement.includes("back.src = '/assets/l12/card-back-disaster-v3.webp'")
    && movement.includes("document.querySelector('[data-l12-battle-layout]')")
    && movement.includes('button.current-disaster-card[data-l12-zone="disaster"]')
    && movement.includes('movement.disasterReveal ? disasterDestinationElement()')
    && movement.includes('movement.preparedImageUrl = await prepareMovementImage(movement.card, preparation.controller.signal)')
    && movement.indexOf('createMovementHolder(movement, movement.sourceGhost)')
      < movement.indexOf('movement.preparedImageUrl = await prepareMovementImage')
    && movement.indexOf('movement.preparedImageUrl = await prepareMovementImage')
      < movement.indexOf('front.src = movement.preparedImageUrl')
    && zonePreparation.includes('if (destination instanceof HTMLElement) coverTarget(movement, destination)')
    && zonePreparation.includes("wrapper.style.visibility = 'hidden'\n      revealTarget(movement)")],
  ['ready and rest never clone hidden target state', !stateTransition.includes('source: HTMLElement')
    && stateTransition.includes("sourceGhost.style.visibility = 'visible'")
    && cloneStyleIsVisible(statePreparation)
    && statePreparation.includes('revealTransitionTarget(prepared)')
    && statePreparation.indexOf('revealTransitionTarget(prepared)', statePreparation.indexOf('dispose:'))
      < statePreparation.indexOf('holderWrapper.remove()', statePreparation.indexOf('dispose:'))
    && stateFinalization.indexOf('settleElementGeometry(target)') < stateFinalization.indexOf('transition?.presentationRelease?.(')],
  ['ready and rest use revision-scoped authority transactions', board.includes(':revision="game.revision"')
    && board.includes(':events="game.recentEvents ?? []"')
    && stateTransition.includes('claimCardStateTransitions(stateClaims, revision, next, props.events)')
    && visualProjection.includes('if (revision <= state.revision) return []')
    && visualProjection.includes('transactionKey: `${revision}:${change.instanceId}')],
  ['state observer is layout neutral', stateTransition.includes('.card-state-transition-layer{display:none!important}') && board.includes('.felt-board :deep(.battlefield-half.my-half){grid-row:3}')],
  ['ready and rest use global timing language, resolved WAAPI easing and explicit game preference', stateTransition.includes('l12AnimationDuration')
    && stateTransition.includes("easing: transition.attackSequence === undefined ? 'cubic-bezier(.22, 1, .36, 1)' : 'linear'")
    && !/\beasing\s*:[^,\n]*\bvar\s*\(/.test(stateTransition)
    && stateTransition.includes('l12BattleMotionDisabled()') && !stateTransition.includes('prefers-reduced-motion')],
  ['multi-card movement stays per instance', movement.includes('movementCardsForEvent(event)') && visualProjection.includes("event.type === 'move' || event.type === 'attach'")],
  ['cross-source movement descriptions share one authority transaction', movement.includes('beginMovementTransactionBatch(movementClaims, revision, authoritativeZones)')
    && movement.includes('claimMovementTransaction(movementClaims, transactionBatch')
    && movement.includes('finalizeMovementTransactionBatch(movementClaims, transactionBatch, authoritativeZones)')
    && movement.includes('card, transactionBatch.cursor')
    && visualProjection.includes('cursor: new Map(state.zones)')
    && visualProjection.includes('`${revision}:${fact.instanceId}:${fact.from}>${fact.to}`')
    && visualProjection.includes('current !== undefined && current !== fact.from')],
  ['movement geometry only reuses a card in its semantic zone', hasSemanticZoneGeometry(movement)],
  ['interim movement owns current same-instance pixels without changing destination geometry', hasCurrentAuthorityOwnership(movement)],
  ['imperative motion shares the logical mobile canvas', mobileViewport.includes('export function landscapeTeleportElement()')
    && statePreparation.includes('const host = landscapeTeleportElement()')
    && statePreparation.includes('host.appendChild(holderWrapper)')
    && zonePreparation.includes('const host = directorClip.value ?? landscapeTeleportElement()')
    && movement.includes('<Teleport :to="landscapeTeleportTarget()">')
    && movement.includes('<div v-if="director" ref="directorClip"')
    && zonePreparation.includes('host.appendChild(wrapper)')
    && combat.includes('landscapeTeleportElement()?.appendChild(wrapper)')],
  ['visual viewport jitter preserves claimed motion', !movement.includes("addEventListener('l12-viewport-change'")
    && combat.includes('function viewportChanged()')
    && !combat.slice(combat.indexOf('function viewportChanged()'), combat.indexOf('onMounted(', combat.indexOf('function viewportChanged()'))).includes('reset()')],
  ['card geometry uses stable layout size instead of transient transformed bounds', mobileViewport.includes('export function viewportLayoutRect(element: HTMLElement)')
    && mobileViewport.includes('const width = element.offsetWidth * scaleX')
    && movement.includes('const rect = viewportLayoutRect(element)')
    && movement.includes("transformOrigin: 'center'")
    && combat.includes('function cardSnapshotRect(element: HTMLElement)')
    && combat.includes('return viewportLayoutRect(element)')
    && stateTransition.includes('const sourceRect = viewportLayoutRect(source)')],
  ['covered authority cards finish CSS motion before ghost handoff', mobileViewport.includes('export function settleElementGeometry(element: HTMLElement)')
    && mobileViewport.includes('element.getAnimations()')
    && stateTransition.includes('settleElementGeometry(target)')
    && movement.includes('settleElementGeometry(destination)')],
  ['combat defender defeat resolves the opposite graveyard without owner metadata', combat.includes("event.type === 'combat' && index === 1")
    && combat.includes('return 1 - event.playerIndex')
    && combat.includes('const owner = defeatOwner(event, captured.card, index)')],
  ['combat layer cannot replay a second ordinary attack animation', !combat.includes('function animateAttack(')
    && combat.includes('state layer owns a normal attack as one combined lunge/rest')],
  ['attachment target uses stable instance identity', tile.includes('data-attached-card-instance-ids') && movement.includes('attachmentElement')
    && movement.includes('(draft.attachment || draft.disasterReveal) && !destination')],
  ['private-zone source hints survive prompt removal', movement.includes('sourceZoneHints') && movement.includes('collectPromptSourceZoneHints') && visualProjection.includes("key.endsWith(':zone')")],
  ['effect card art includes authority source only', board.includes('isCardEffectPresentationEvent(event)') && board.includes('presentationCards(event)') && visualProjection.includes('event.effectSceneId') && visualProjection.includes('event.cards?.slice(0, 1)')],
  ['overlapping presentation layers share one visibility lease', movement.includes("from './authoritativeCardVisibility'")
    && stateTransition.includes("from './authoritativeCardVisibility'")
    && movement.includes('coverTarget(movement, destination)')
    && zoneTargetCover.includes('acquireAuthoritativeCardVisibility(target)')
    && stateTransition.includes('acquireAuthoritativeCardVisibility(target)')
    && !movement.includes('hiddenTargetVisibility') && !stateTransition.includes('hiddenTargetVisibility')
    && visibilityLease.includes('new WeakMap<HTMLElement, VisibilityLeaseState>()')
    && visibilityLease.includes('if (current.count > 0) return')
    && stateTransition.includes('function finalizeActive(generation: number, advance: boolean)')
    && stateTransition.includes('generation !== activeGeneration')
    && stateTransition.includes('animation.oncancel = () => finalize(false)')
    && stateTransition.includes('settled.then(() => finalize(true), () => finalize(false))')
    && movement.includes('activeGhostAnimation.oncancel = finish')
    && movement.includes('activeGhostAnimation.oncancel = null')
    && movement.includes('timer = setTimeout(finish')],
  ['entry effects continue one stable movement transaction without a second full card',
    visualProjection.includes('playerLogGroupId') && visualProjection.includes("timing !== 'enter' && timing !== 'promotion-enter'")
    && visualProjection.includes("const ordinaryLegionEntry = source?.cardType === 'legion'")
    && visualProjection.includes("(from === 'hand' || from === 'resolving') && to === 'field'")
    && visualProjection.includes("const ordinaryArtifactEntry = source?.cardType === 'artifact'")
    && visualProjection.includes("event.type === 'play' && from === 'hand' && to === 'relic'")
    && visualProjection.includes('(!ordinaryLegionEntry && !ordinaryArtifactEntry)')
    && visualProjection.includes("sourceEvidence === 'fallback'")
    && visualProjection.includes("sourceEvidence === 'play-contract'")
    && visualProjection.includes("event.playerLogTiming !== 'enter'")
    && movement.includes('draft.sourceEvidence')
    && movement.includes("event.type === 'play'")
    && movement.includes('draft.entryTransactionKey = entryTransactionKey ?? undefined')
    && movement.includes('registerEntryMovementTransaction(movement.entryTransactionKey)')
    && movement.includes('registerStartedPresentation(movement)')
    && movement.indexOf('activeGhostAnimation = wrapper.animate') < movement.indexOf('registerStartedPresentation(movement)')
    && board.includes('cardPresentationCoordinator.ownsEntryMovementTransaction')
    && board.includes('cardPresentationCoordinator.ownsPresentationFact')
    && board.includes('const continuation = Boolean(entryTransactionKey || presentationFacts)')
    && board.includes('cards: continuation || linkedPublicContinuation ? [] : next.cards')
    && board.includes("presentationFacts ? 'fact-continuation' : entryTransactionKey ? 'entry-continuation' : 'full-card'")],
  ['blocking prompt cancels only started presentation while preparation retains sequence', stateTransition.includes('if (paused && active.value && animation) cancelActive()')
    && stateTransition.includes('await waitUntilUnpaused(preparation.signal)')
    && movement.includes('if (paused && active.value) cancelActiveMovement()')],
  ['state transition only grants decoded visual ownership and registers facts after actual WAAPI starts',
    stateTransition.includes('function waitForDecodedStateImage(image: HTMLImageElement, signal: AbortSignal, timeoutMs = 1800)')
    && statePreparation.includes('prepared.visualReady = waitForDecodedStateFace(holderWrapper, visualPreparation.signal)')
    && statePreparation.includes('if (!decoded || visualPreparation.signal.aborted)')
    && statePreparation.indexOf('if (!decoded || visualPreparation.signal.aborted)')
      < statePreparation.lastIndexOf('prepared.presentationReservation.prepareVisualOwner(visualOwner)')
    && stateTransition.includes('const sourcePixelsReady = snapshotDecodedAuthoritativeCardVisual(source, sourceGhost)')
    && stateTransition.includes("from './authoritativeCardVisualSnapshot'")
    && movement.includes("from './authoritativeCardVisualSnapshot'")
    && statePreparation.includes('if (sourcePixelsReady) {')
    && statePreparation.includes('prepared.visualReady = Promise.resolve(true)')
    && statePixelCapture.includes('!source.complete || source.naturalWidth <= 0 || source.naturalHeight <= 0')
    && statePixelCapture.includes('const layoutWidth = source.offsetWidth')
    && statePixelCapture.includes('const layoutHeight = source.offsetHeight')
    && statePixelCapture.includes('context.drawImage(source, x, y, drawWidth, drawHeight)')
    && statePixelCapture.includes('if (captures.some(capture => !capture)) return false')
    && statePixelCapture.includes('capture!.clone.replaceWith(capture!.canvas)')
    && stateTransition.includes('if (!await transition.visualReady)')
    && stateTransition.indexOf('if (!await transition.visualReady)') < stateTransition.indexOf('animation = wrapper.animate(frames')
    && stateTransition.includes('if (!wrapper.isConnected || !stateFaceIsDecoded(wrapper)) { finalize(true); return }')
    && stateTransition.indexOf('animation = wrapper.animate(frames')
      < stateTransition.indexOf('props.sequenceCoordinator.registerPresentationFact(transition.presentationFactSequence)')
    && stateTransition.includes('activePreparation?.abort()')
    && stateTransition.includes('preparation?.abort()')],
  ['zone movement never hides authority before its exact face is decoded',
    movement.includes('waitForDecodedMovementFace(root)')
    && movement.includes(".zone-card-movement:not(.movement-ready) .moving-card{visibility:hidden;animation-play-state:paused}")
    && movement.includes('viewportGeneration === presentationGeneration')
    && movement.includes('activePreparationToken === preparationToken')
    && movement.includes('if (movement.preparedImageUrl === CARD_IMAGE_PLACEHOLDER)')
    && movement.includes('reservations[index]?.cancel()')
    && movement.includes('if (!root || !await waitForDecodedMovementFace(root) || !ownsActivePresentation())')
    && movement.indexOf('if (!coverDestination())', movement.indexOf('if (!root || !await waitForDecodedMovementFace(root)'))
      < movement.indexOf('activeEventFaceReady.value = true', movement.indexOf('if (!root || !await waitForDecodedMovementFace(root)'))
    && movement.indexOf('activeEventFaceReady.value = true', movement.indexOf('if (!root || !await waitForDecodedMovementFace(root)'))
      < movement.indexOf('registerStartedPresentation(active.value)', movement.indexOf('if (!root || !await waitForDecodedMovementFace(root)'))
    && movement.includes('activePreparationToken++\n  if (timer) clearTimeout(timer)')],
  ['zone movement preparation is bounded and generation-cancellable without leaking busy state',
    movement.includes('const pendingPreparationBatches = new Set<PreparationBatch>()')
    && movement.includes('function cancelPreparationBatches()')
    && movement.includes('pendingPreparationBatches.clear()\n  preparationCount = 0')
    && movement.includes("resolveCardAssetUrls(card.cardId, card.imageUrl, 'board'), controller.signal, 1800")
    && movement.includes('function waitForImage(url: string, signal: AbortSignal, face?: HTMLImageElement, timeoutMs = 1800)')
    && movement.includes('const overallTimeout = setTimeout(cancel, 4200)')
    && movement.includes('if (controller.signal.aborted || parentSignal.aborted) return CARD_IMAGE_PLACEHOLDER')
    && movement.indexOf('if (controller.signal.aborted || parentSignal.aborted) return CARD_IMAGE_PLACEHOLDER')
      < movement.indexOf('preparedImageUrls.set(key, url)')
    && movement.includes('function waitForReservationGrant(reservation: PresentationReservation, signal: AbortSignal)')
    && movement.includes('if (parentSignal.aborted) return CARD_IMAGE_PLACEHOLDER')
    && movement.includes('function cancelPendingBatchReservations(reservations: PresentationReservation[])')
    && movement.includes('cancelPendingBatchReservations(reservations)\n    finishPreparationBatch(preparation)')
    && movement.includes('if (!batch || !pendingPreparationBatches.delete(batch)) return')
    && movement.includes('cancelPreparationBatches()\n  cancelActiveMovement()')],
  ['presentation fact ledger resets on match, recovery, and backward replay boundaries',
    board.includes('matchId !== presentationBoundaryMatchId || synchronizing')
    && board.includes('revision < presentationBoundaryRevision')
    && board.includes('if (resetFacts) {\n    resetCardPresentations()')
    && board.includes('cardPresentationCoordinator.reset()')
    && coordinator.includes('presentationFacts.clear()')
    && coordinator.includes('entryMovementTransactions.clear()')],
  ['legacy state changes share ordering without treating a watermark as an explicit fact',
    stateTransition.includes('props.sequenceCoordinator.reserve(change.orderingSequence, 30,')
    && stateTransition.includes('{ visualKey: instanceId }')
    && visualProjection.includes('orderingSequence: event.sequence')
    && visualProjection.includes('freshEvents.at(-1)?.sequence ?? state.lastEventSequence')
    && visualProjection.includes('presentationFactSequence: event.sequence')
    && !stateTransition.includes('if (!transition.presentationReservation)')],
  ['visual successor inherits its lease before predecessor disposal and no motion is coalesced',
    coordinator.includes('activeVisualOwners') && coordinator.includes('settleReleasedVisualOwner')
    && coordinator.indexOf('owner.show()') < coordinator.indexOf('previous.owner.dispose()')
    && coordinator.includes('current.item.released') && coordinator.includes('owner.dispose()')
    && !coordinator.includes('presentedVisualTransactions') && !coordinator.includes('motionRequired')],
  ['only actually mounted prompts block spectator card presentations',
    board.replace(/\s+/g, ' ').includes("const promptOverlayMounted = computed(() => !props.readOnly || props.game.phase === 'DisasterPreparation' || props.game.phase === 'Initiative')")
    && board.replace(/\s+/g, ' ').includes('const replayPromptOverlayMounted = computed(() => Boolean(promptOverlayMounted.value && !(props.readOnly && props.replayPlaybackSpeed)))')
    && board.includes('const visibleBoardPromptIds = computed(() => !props.readOnly && !boardControlMinimized.value')
    && board.includes('visibleBoardPromptId.value') && board.includes('|| visiblePromptModal.value')
    && board.includes('<PromptOverlay v-if="replayPromptOverlayMounted"')
    && board.includes(':suppressed-prompt-ids="activeBoardPromptIds"')
    && board.includes('const inlinePromptIds = new Set(activeBoardPromptIds.value)')
    && board.includes('!inlinePromptIds.has(item.promptId)')
    && board.includes('&& routedPromptModal.value && !promptMinimized.value')],
  ['replacement DOM is covered before the prior target lease is released',
    [zoneTargetCover, stateTargetCover].every(source => source.includes('coveredTarget === target')
      && source.includes('const releaseNext = acquireAuthoritativeCardVisibility(target)')
      && source.includes('const releasePrevious =') && source.includes('releasePrevious?.()')
      && source.indexOf('acquireAuthoritativeCardVisibility(target)') < source.indexOf('releasePrevious?.()'))],
  ['movement terminal posture belongs to its action and discarded successors cannot retain owners',
    movement.includes('movement.toRotation = movementTerminalTapped(movement.to, movement.card,')
    && visualProjection.includes('publicPlacement?.instanceId === eventCard.instanceId')
    && visualProjection.includes('return placementTapped ?? eventCard?.tapped ?? destinationTapped')
    && coordinator.includes('!item.cancelled && !item.released && item.visualKey === visualKey')],
  ['match-only changes establish a coherent baseline before the next real action',
    [stateTransition, movement].every(source => source.includes('let awaitingMatchBaseline = true')
      && source.includes("props.events.map(event => event.sequence).join(','), props.matchId] as const")
      && source.includes('if (awaitingMatchBaseline) {\n    awaitingMatchBaseline = false')
      && source.indexOf('if (awaitingMatchBaseline) {') < source.indexOf('if (synchronizing ||'))
    && stateTransition.includes('Cancel immediately; baseline only after the complete prop tuple arrives.')
    && movement.includes('Rebase once from the coherent pre-render tuple.')],
]

const replacementCounterexamples = [
  ['hidden zone clone reintroduced', movement.replace(zonePreparation, zonePreparation.replace("visibility: 'visible'", "visibility: 'hidden'")), hasZoneCloneOwnership],
  ['master metadata cloned instead of its card surface', movement.replace('? resolveAuthoritativeCardVisibilitySurface(publicHolder) : publicHolder', '? publicHolder : publicHolder'), hasZoneCloneOwnership],
  ['decoded source capture removed', movement.replace('snapshotDecodedAuthoritativeCardVisual(pixelSource, sourceGhost)', 'void pixelSource'), hasZoneCloneOwnership],
  ['master alias applied outside the master zone', movement.replace("zone === 'master' && masterAnchorInstanceId", 'masterAnchorInstanceId'), hasSemanticZoneGeometry],
  ['semantic destination check removed', movement.replace("element.closest('[data-l12-zone]')?.getAttribute('data-l12-zone') === zone", 'true'), hasSemanticZoneGeometry],
  ['interim geometry mistaken for current authority owner', movement.replace('const destination = authorityVisibilityElement(movement)', 'const destination = destinationElement(movement)'), hasCurrentAuthorityOwnership],
  ['zone lift arc removed', movement.replace('Math.hypot(dx, dy) * .08', '0'), hasZoneFlightArcAndSettle],
  ['zone .88 contact removed', movement.replace('opacity: 1, offset: .88', 'opacity: 1, offset: .87'), hasZoneFlightArcAndSettle],
  ...['.18', '.42', '.56', '.82'].map(offset => [
    `attack ${offset} phase removed`, stateTransition.replace(`offset: ${offset}`, `offset: ${Number(offset) + .001}`), hasAttackLungeAndRest,
  ]),
  ['attack terminal rest removed', stateTransition.replace(
    "{ transform: pose(dx, dy, 2, -2, toAngle, 1), offset: .82 },\n        { transform: endPose, filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))' }",
    "{ transform: pose(dx, dy, 2, -2, toAngle, 1), offset: .82 },\n        { transform: startPose, filter: 'drop-shadow(0 8px 10px rgba(0,0,0,.72))' }"), hasAttackLungeAndRest],
  ['attack rebound reintroduced', stateTransition.replace(
    'fromAngle + (toAngle - fromAngle) * .62, .985)',
    'fromAngle + (toAngle - fromAngle) * .62, 1.08)'), hasAttackLungeAndRest],
]
for (const [name, changed, accepts] of replacementCounterexamples)
  assert.equal(accepts(changed), false, `motion contract must reject: ${name}`)

const failures = checks.filter(([, ok]) => !ok)
if (failures.length) {
  for (const [name] of failures) console.error(`FAIL ${name}`)
  process.exit(1)
}
console.log(`L12 motion contract replacement counterexamples passed: ${replacementCounterexamples.length}/${replacementCounterexamples.length}`)
console.log(`L12 motion contracts passed: ${checks.length}/${checks.length}`)
