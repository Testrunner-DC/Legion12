import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'

const source = readFileSync(new URL('../src/l12/game/visualTransitionProjection.ts', import.meta.url), 'utf8')
const output = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText
const model = await import(`data:text/javascript;base64,${Buffer.from(output).toString('base64')}`)

const card = (instanceId, cardId = 'S02-0609', tapped = false) => ({
  instanceId, cardId, name: instanceId, cardType: 'legion', faction: 'otherworld', cost: 1,
  baseTroops: 1000, troops: 1000, disasterLevel: 0, tapped, summonRound: 1,
})
// Physical zones only. The same illustration on another card or in a reader
// must not cause the top of a pile or the other seat's master to disappear.
{
  const first = card('first'), twin = card('twin')
  const master = { ...card('deployed','test-master'), cardType:'master', isMasterLegion:true }
  const event = { type:'return', playerIndex:0, cards:[master], text:'返回主宰区' }
  const player = { playerIndex:0, master:{ masterId:'test-master' }, libraryTop:twin, graveyard:[twin,first] }
  const owned = new Set([first.instanceId, master.instanceId])
  const zones = (p=player, events=[event]) => model.movingZoneFaces(p, events, owned)
  assert.deepEqual(zones(), { library:false, graveyard:true, master:true })
  assert.deepEqual(zones({ ...player, libraryTop:first, graveyard:[first,twin] }),
    { library:true, graveyard:false, master:true })
  assert.equal(zones({ ...player, playerIndex:1 }).master, false)
  assert.equal(zones({ ...player, master:{masterId:'another'} }).master, false)
  assert.equal(zones(player,[{ ...event, cards:[{ ...master, hidden:true }] }]).master, false)
  assert.equal(zones(player,[event,{...event,cards:[{ ...master, instanceId:'another' }]}]).master, false)
  assert.equal(zones({ ...player, libraryTop:null }).library, false)
  owned.clear()
  assert.deepEqual(zones(), { library:false, graveyard:false, master:false })
}
const sourceCard = card('nuada', 'ST06-M1')
const targetCard = card('target')
assert.deepEqual(model.resolveMovementSourceZone('hand', sourceCard.instanceId, 'field', 'field', 'graveyard'),
  { zone:'hand', evidence:'event' }, 'a valid event origin outranks stale cursor, hint and text fallback')
assert.deepEqual(model.resolveMovementSourceZone('not-a-zone', sourceCard.instanceId, 'field', 'hand', 'graveyard'),
  { zone:'hand', evidence:'cursor' }, 'an invalid event origin cannot displace the existing cursor contract')
assert.deepEqual(model.resolveMovementSourceZone(undefined, sourceCard.instanceId, 'field', undefined, 'hand'),
  { zone:'hand', evidence:'hint' }, 'an old event without the field keeps the existing source hint fallback')
assert.deepEqual(model.resolveMovementSourceZone(undefined, undefined, 'field', 'hand', 'graveyard'),
  { zone:'field', evidence:'fallback' }, 'a cardless legacy event cannot borrow another card source')
assert.equal(model.movementTerminalTapped('field', sourceCard, undefined, true), false,
  'a later rested destination cannot pull the preceding movement past its action-time active frame')
assert.equal(model.movementTerminalTapped('field', { ...sourceCard, tapped:true }, undefined, false), true,
  'an action-time rested public card remains the movement terminal state')
assert.equal(model.movementTerminalTapped('field', sourceCard,
  { instanceId:sourceCard.instanceId, tapped:true }, false), true,
  'a matching authoritative public placement outranks the generic event-card clone')
assert.equal(model.movementTerminalTapped('field', sourceCard,
  { instanceId:'different-copy', tapped:true }, false), false,
  'a placement for another instance cannot change this movement terminal state')
assert.equal(model.movementTerminalTapped('graveyard', { ...sourceCard, tapped:true }, undefined, false), false,
  'non-oriented destination piles keep their rendered destination orientation')
const event = {
  sequence: 10, type: 'effect-trigger', playerIndex: 0, text: '银臂努阿达触发', effectSceneId: 'nuada-rune-buff',
  effectResultStatus: 'resolved', cards: [sourceCard, targetCard],
}

assert.equal(model.isCardEffectPresentationEvent(event), true, 'structured trigger must enter the shared card-art queue')
assert.equal(model.isCardEffectPresentationEvent({ ...event, effectSceneId: undefined }), false, 'rule hints without a scene must not masquerade as card triggers')
assert.equal(model.isCardEffectPresentationEvent({ ...event, effectResultStatus: 'declared' }), false, 'declarations must wait for a real result')
assert.equal(model.isCardEffectPresentationEvent({ ...event, type: 'effect-announced' }), false, 'whole-effect announcements stay out of presentation')
assert.deepEqual(model.cardEffectPresentationCards(event).map(item => item.instanceId), ['nuada'], 'only the source card is presented')
const entryGroup = 'play:entry-source'
const entryPlay = { sequence:8, type:'play', playerIndex:0, text:'打出登场军团', playerLogGroupId:entryGroup, playerLogTiming:'enter', cards:[sourceCard] }
const entryResult = { ...event, sequence:10, type:'effect-result', playerLogGroupId:entryGroup, playerLogTiming:'enter', cards:[sourceCard] }
const entryKey = `${entryGroup}\u001fenter\u001f${sourceCard.instanceId}`
const ownsEntry = key => key === entryKey
assert.equal(model.entryPresentationTransactionKey(entryPlay), entryKey, 'stable group/timing/source identity owns an entry transaction')
assert.equal(model.entryPresentationTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, hidden:false, identityKnown:false }] }), entryKey,
  'real serialized public cards keep entry identity even when identityKnown has its ordinary false default')
assert.equal(model.entryMovementTransactionKey(entryPlay, 'hand', 'field', 'cursor'), entryKey, 'a cursor-proven hand-to-field legion movement registers the entry transaction')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, type:'put' }, 'resolving', 'field', 'hint'), entryKey, 'a hint-proven resolving-to-field legion put registers the entry transaction')
assert.equal(model.entryMovementTransactionKey(entryPlay, 'hand', 'field', 'play-contract'), entryKey,
  'a public legion play contract survives an opponent projection without private hand instances')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, playerLogTiming:'promotion-enter' }, 'hand', 'field', 'play-contract'), null,
  'the private-hand play contract does not broaden to promotion entry')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, type:'put' }, 'resolving', 'field', 'fallback'), null,
  'an unknown put source may use resolving for layout but cannot register an entry continuation')
assert.equal(model.entryEffectContinuationTransaction(entryResult, ownsEntry), entryKey, 'matching entry result consumes the registered movement transaction without a second full card')
assert.equal(model.entryEffectContinuationTransaction(entryResult, () => false), null, 'matching log metadata alone cannot invent an unclaimed movement transaction')
assert.equal(model.entryEffectContinuationTransaction({ ...entryResult, playerLogGroupId:undefined }, ownsEntry), null, 'missing group never guesses an entry transaction')
assert.equal(model.entryEffectContinuationTransaction({ ...entryResult, playerLogTiming:undefined }, ownsEntry), null, 'missing timing never guesses an entry transaction')
assert.equal(model.entryEffectContinuationTransaction({ ...entryResult, cards:[targetCard] }, ownsEntry), null, 'a different instance cannot borrow the entry transaction')
assert.equal(model.entryEffectContinuationTransaction({ ...entryResult, playerLogGroupId:'play:later-entry' }, ownsEntry), null, 'a later real entry group is independent')
assert.equal(model.entryEffectContinuationTransaction({ ...entryResult, cards:[{ ...sourceCard, hidden:true }] }, ownsEntry), null, 'hidden sources retain their existing presentation boundary')
assert.equal(model.entryEffectContinuationTransaction({ ...entryResult, playerLogTiming:'active' }, ownsEntry), null, 'an already-field active effect remains a full-card presentation')
const factResult = { ...entryResult, playerPresentationFactSequences:[19] }
assert.deepEqual(model.effectResultPresentationFactContinuation(factResult, sequence => sequence === 19), [19],
  'a result becomes a text-only continuation only after its exact authority fact is visibly owned')
assert.equal(model.effectResultPresentationFactContinuation(factResult, () => false), null,
  'an unclaimed fact retains the full-card fallback')
assert.equal(model.effectResultPresentationFactContinuation({ ...factResult, playerPresentationFactSequences:[] }, () => true), null,
  'an empty reference list cannot suppress a card')
assert.equal(model.effectResultPresentationFactContinuation({ ...factResult, playerPresentationFactSequences:[19, 20] }, sequence => sequence === 19), null,
  'partial ownership cannot suppress a multi-fact result')
assert.equal(model.effectResultPresentationFactContinuation({ ...factResult, playerPresentationFactSequences:[19, 19] }, () => true), null,
  'malformed duplicate references fail safe instead of changing presentation')
assert.equal(model.effectResultPresentationFactContinuation({ ...factResult, type:'effect-trigger' }, () => true), null,
  'non-terminal presentation events do not borrow result fact references')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, cardType:'artifact' }] }, 'hand', 'relic', 'cursor'), entryKey,
  'an ordinary public artifact hand-to-relic movement owns the same entry transaction as its effect result')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, cardType:'artifact' }] }, 'hand', 'relic', 'play-contract'), entryKey,
  'an opponent projection without private hand instances retains the public artifact play contract')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, cardType:'artifact' }], type:'put' }, 'hand', 'relic', 'cursor'), null,
  'an artifact put does not borrow the ordinary hand-play transaction')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, cardType:'artifact' }] }, 'graveyard', 'relic', 'cursor'), null,
  'a graveyard artifact play retains a separate effect presentation')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, cardType:'artifact' }] }, 'hand', 'relic', 'fallback'), null,
  'an unproven artifact source cannot suppress its full-card fallback')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, cardType:'master' }] }, 'hand', 'field', 'cursor'), null, 'master movement never owns a legion entry continuation')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, cards:[{ ...sourceCard, cardType:'' }] }, 'hand', 'field', 'cursor'), null, 'missing card type keeps the existing full-card effect presentation')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, type:'put' }, 'graveyard', 'field', 'cursor'), null, 'graveyard put retains a separate effect presentation')
assert.equal(model.entryMovementTransactionKey({ ...entryPlay, type:'put' }, 'library', 'field', 'cursor'), null, 'library put retains a separate effect presentation')
const reentryPlay = { ...entryPlay, sequence:20, playerLogGroupId:'play:reentry' }
const reentryResult = { ...entryResult, sequence:21, playerLogGroupId:'play:reentry' }
const reentryKey = model.entryMovementTransactionKey(reentryPlay, 'hand', 'field', 'cursor')
assert.equal(model.entryEffectContinuationTransaction(reentryResult, key => key === reentryKey),
  `play:reentry\u001fenter\u001f${sourceCard.instanceId}`, 'a true later re-entry owns a new visual transaction')
assert.deepEqual(model.movementCardsForEvent({ ...event, type: 'move', cards: [sourceCard, targetCard] }).map(item => item.instanceId), ['nuada', 'target'], 'every card in a swap/multi-move is retained')
assert.deepEqual(model.movementCardsForEvent({ ...event, type: 'attach', cards: [targetCard, sourceCard] }).map(item => item.instanceId), ['target', 'nuada'], 'attach host/source order is not guessed in the projection model')
assert.deepEqual(model.movementCardsForEvent({ ...event, type: 'mill', cards: [sourceCard, targetCard] }).map(item => item.instanceId), ['nuada', 'target'], 'every milled card keeps authoritative event order')

const claims = model.createMovementClaimState()
assert.deepEqual(model.claimFreshMovementEvents([{ ...event, sequence: 8 }], claims), [], 'first snapshot is a reconnect/replay baseline, not a fresh animation')
const firstFresh = model.claimFreshMovementEvents([{ ...event, sequence: 8 }, { ...event, sequence: 10, type: 'discard', cards: [sourceCard] }], claims)
assert.deepEqual(firstFresh.map(item => item.sequence), [10], 'new movement event is claimed once')
assert.deepEqual(model.claimFreshMovementEvents([{ ...event, sequence: 8 }, { ...event, sequence: 10, type: 'discard', cards: [sourceCard] }], claims), [], 'reentrant watcher snapshot cannot reclaim a sequence while its animation is preparing')
assert.deepEqual(model.claimFreshMovementEvents([{ ...event, sequence: 8 }, { ...event, sequence: 10, type: 'discard', cards: [sourceCard] }, { ...event, sequence: 11, type: 'return', cards: [sourceCard] }], claims).map(item => item.sequence), [11], 'a later real movement of the same instance remains fresh')
const discardKey = model.movementFactKey({ ...event, sequence: 10 }, 0, sourceCard, 'hand', 'graveyard')
assert.equal(model.claimMovementFact(claims, discardKey), true, 'first authoritative movement fact is admitted')
assert.equal(model.claimMovementFact(claims, discardKey), false, 'same sequence/card-index/from/to fact is deduplicated')
assert.equal(model.claimMovementFact(claims, model.movementFactKey({ ...event, sequence: 11 }, 0, sourceCard, 'graveyard', 'library')), true, 'same instance at a later sequence and different direction is not swallowed')
assert.equal(model.claimMovementFact(claims, model.movementFactKey({ ...event, sequence: 11 }, 1, sourceCard, 'graveyard', 'library')), true, 'event-local card order is part of movement identity')
const publicHit = { ...event, type: 'reveal', effectSceneId: 'EX02-0001:ability:enter:id:presentation:search-hit' }
assert.equal(model.isMovementCardConcealed(publicHit, { ...sourceCard, hidden: false }, 'library', 'hand'), false)
assert.equal(model.isMovementCardConcealed(publicHit, { ...sourceCard, cardId: 'hidden-card' }, 'library', 'hand'), true)
assert.equal(model.isMovementCardConcealed(publicHit, { ...sourceCard, hidden: true, identityKnown: false }, 'library', 'hand'), true)
assert.equal(model.isMovementCardConcealed({ ...publicHit, type: 'draw' }, sourceCard, 'library', 'hand'), true)
assert.equal(model.isMovementCardConcealed({ ...publicHit, effectSceneId: undefined }, sourceCard, 'library', 'hand'), true)
const resetClaims = model.createMovementClaimState()
model.resetMovementClaimState(resetClaims, 0)
assert.deepEqual(model.claimFreshMovementEvents([{ ...event, sequence: 1, type: 'mill', cards: [sourceCard] }], resetClaims).map(item => item.sequence), [1], 'first live event after an empty new-match baseline is animated')
assert.equal(model.isAuthoritativePublicFaceMovement({ ...event, type: 'mill' }, 'library', 'graveyard'), true, 'public mill owns a face-up authority fact across the hidden library boundary')
assert.equal(model.isMovementCardConcealed({ ...event, type: 'mill' }, { ...sourceCard, hidden: true, identityKnown: false }, 'library', 'graveyard'), false, 'public mill displays the authoritative event face while moving')
assert.equal(model.isMovementCardConcealed({ ...event, type: 'mill' }, { ...sourceCard, cardId: 'hidden-card' }, 'library', 'graveyard'), true, 'a viewer projection without public identity must keep the library card concealed')
assert.equal(model.isMovementCardConcealed({ ...event, type: 'put' }, sourceCard, 'library', 'field'), true, 'unclassified library-origin movement remains concealed')
assert.equal(model.isAuthoritativePublicFaceMovement({ ...event, type: 'return' }, 'graveyard', 'library'), true, 'graveyard return owns a face-up authority fact until it reaches the library')
assert.equal(model.isMovementCardConcealed({ ...event, type: 'return' }, sourceCard, 'graveyard', 'library'), false, 'public graveyard return keeps its known face during movement')
assert.equal(model.isMovementCardConcealed({ ...event, type: 'return' }, { ...sourceCard, hidden: true, identityKnown: false }, 'graveyard'), true, 'genuinely unknown identity remains concealed')
{
  const cursor = model.createMovementClaimState()
  const window = Array.from({length:1600}, (_, i) => ({sequence:i + 1}))
  assert.deepEqual(model.claimFreshMovementEvents(window, cursor), [])
  model.claimMovementFact(cursor, '1:expired')
  model.claimMovementFact(cursor, '2:retained')
  const a = {sequence:1602}, b = {sequence:1601}, tie = {sequence:1602}
  const unordered = [a, ...window.slice(1), b, tie]
  assert.deepEqual(model.claimFreshMovementEvents(unordered, cursor), [b,a,tie])
  assert.equal(unordered[0],a)
  assert.deepEqual([...cursor.claimedKeys], ['2:retained'])
  assert.deepEqual(model.claimFreshMovementEvents([], cursor), [])
  assert.deepEqual(model.claimFreshMovementEvents(window, cursor), [])
  assert.equal(cursor.lastSequence,1602)
}
{
  let reads = 0
  const destinations = ['grave','discard','return','move','derived-vanished'].map((type,i) => ({
    type, get cards() { reads++; return [card('instance-'+i)] },
  }))
  const leaves = Array.from({length:60}, (_,i) => ({type:'leave',cards:[card('instance-'+i)]}))
  const paired = model.createLeaveMatcher([...leaves,...destinations])
  assert.equal(paired(destinations[0]), false)
  assert.equal(reads,0)
  assert.deepEqual(leaves.filter(paired), leaves.slice(0,5))
  assert.equal(reads,5)
  assert.equal(paired({type:'leave',cards:[card('other'),card('instance-2')]}),true)
  assert.equal(paired({type:'leave',cards:[]}),false)
  assert.equal(model.createLeaveMatcher(leaves)(leaves[0]),false)
}
const costLeave = { ...event, type:'leave', text:'加拉哈德作为主动效果的费用被弃置', cards:[sourceCard] }
assert.equal(model.isCombatDefeatLeaveEvent(costLeave), false, 'ordinary field costs must not be swallowed by combat defeat motion')
assert.equal(model.leaveMovementDestination(costLeave), 'graveyard', 'ordinary field costs must animate toward graveyard')
assert.equal(model.leaveMovementDestination({ ...costLeave, text:'返回所有者手牌' }), 'hand')
assert.equal(model.leaveMovementDestination({ ...costLeave, text:'返回所有者牌库顶部' }), 'library')
assert.equal(model.leaveMovementDestination({ ...costLeave, cards:[{ ...sourceCard, isMasterLegion:true }] }), 'master', 'master legions return to the master anchor')
assert.equal(model.leaveMovementDestination({ ...costLeave, text:'被效果移出游戏' }), 'center', 'explicit removals must not falsely fly to the graveyard')
assert.equal(model.isCombatDefeatLeaveEvent({ ...costLeave, playerDeparture:{ code:'defeat', zone:'graveyard', cause:'combat' } }), true, '权威离场事实为 defeat 时才算阵亡')
  assert.equal(model.isCombatDefeatLeaveEvent({ ...costLeave, text:'因兵力不高于0阵亡' }), false, '阵亡不得再由文本推断')
assert.equal(model.createLeaveMatcher([{ ...event, type:'return', sequence:11, cards:[sourceCard] }])(costLeave), true, 'paired authoritative destination event must own the movement once')
assert.equal(model.createLeaveMatcher([{ ...event, type:'grave', sequence:9, cards:[sourceCard] }])(costLeave), true, 'a dedicated destination event emitted before leave must still own the movement')
assert.equal(model.createLeaveMatcher([{ ...event, type:'derived-vanished', sequence:9, cards:[sourceCard] }])(costLeave), true, 'derived cards vanish instead of flying to graveyard')
assert.equal(model.createLeaveMatcher([{ ...event, type:'return', sequence:11, cards:[targetCard] }])(costLeave), false, 'different card movement must not suppress the leave visual')

const hints = model.collectPromptSourceZoneHints([{
  promptId: 'p1', playerIndex: 0, kind: 'optional-card', text: '', validChoices: [], minChoose: 1, maxChoose: 1,
  data: { 'hand-copy:zone': '手牌', 'deck-copy:zone': '牌库', 'grave-copy:zone': '墓地', unrelated: 'x' }, choiceLabels: {},
}])
assert.equal(hints.get('hand-copy'), 'hand')
assert.equal(hints.get('deck-copy'), 'library')
assert.equal(hints.get('grave-copy'), 'graveyard')
assert.equal(hints.has('unrelated'), false)

const player = field => ({ playerIndex: 0, name: 'A', deckName: '', faction: 'otherworld', master: { masterId: 'M', masterName: 'M', hp: 8, maxHp: 8 }, libraryCount: 0, morale: [], field, mulliganDone: true })
const before = model.collectVisualFieldState([player([[card('same', 'X', false), null, null], [null, null, null]])])
const after = model.collectVisualFieldState([player([[card('same', 'X', true), null, null], [null, null, null]])])
assert.deepEqual(model.changedTappedStates(before, after), [{ instanceId: 'same', fromTapped: false, toTapped: true }])
assert.deepEqual(model.changedTappedStates(after, before), [{ instanceId: 'same', fromTapped: true, toTapped: false }])
const relicStateBefore = model.collectVisualFieldState([{
  ...player([[null, null, null], [null, null, null]]),
  relic: card('primary-relic', 'S01-0215', false),
  extraRelics: [card('extra-relic', 'S01-0215', false)],
}])
const relicStateAfter = model.collectVisualFieldState([{
  ...player([[null, null, null], [null, null, null]]),
  relic: card('primary-relic', 'S01-0215', false),
  extraRelics: [card('extra-relic', 'S01-0215', true)],
}])
assert.deepEqual(model.changedTappedStates(relicStateBefore, relicStateAfter),
  [{ instanceId:'extra-relic', fromTapped:false, toTapped:true }],
  'extra relic state changes are collected independently from the primary relic')
const extraRelicClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(extraRelicClaims, 70, relicStateBefore, 200)
assert.deepEqual(model.claimCardStateTransitions(extraRelicClaims, 71, relicStateAfter).map(change => change.transactionKey),
  ['71:extra-relic:active>rested'], 'a newer extra relic authority revision owns one state transaction')
assert.deepEqual(model.claimCardStateTransitions(extraRelicClaims, 71, relicStateBefore), [],
  'same-revision replacement cannot replay or reverse an extra relic transaction')
model.resetCardStateClaimState(extraRelicClaims, 80, relicStateAfter, 210)
assert.deepEqual(model.claimCardStateTransitions(extraRelicClaims, 80, relicStateAfter), [],
  'extra relic reconnect baseline cannot backfill historical state motion')
const knownZones = model.collectKnownCardZones([{
  ...player([[card('field-copy'), null, null], [null, null, null]]),
  hand: [card('hand-copy')], graveyard: [card('grave-copy')], resolving: [card('resolving-copy')],
}])
assert.equal(knownZones.get('hand-copy'), 'hand')
assert.equal(knownZones.get('grave-copy'), 'graveyard')
assert.equal(knownZones.get('field-copy'), 'field')
assert.equal(knownZones.get('resolving-copy'), 'resolving')

const stateClaims = model.createCardStateClaimState()
assert.deepEqual(model.claimCardStateTransitions(stateClaims, 20, before), [], 'first authoritative snapshot establishes a state baseline')
const firstRest = model.claimCardStateTransitions(stateClaims, 21, after)
assert.deepEqual(firstRest.map(change => change.transactionKey), ['21:same:active>rested'], 'a newer authoritative revision claims one active-to-rested transaction')
assert.deepEqual(model.claimCardStateTransitions(stateClaims, 21, before), [], 'same-revision object replacement cannot roll the accepted state backward')
assert.deepEqual(model.claimCardStateTransitions(stateClaims, 21, after), [], 'same-revision replay cannot claim the same rest transaction twice')
assert.deepEqual(model.claimCardStateTransitions(stateClaims, 22, before).map(change => change.transactionKey), ['22:same:rested>active'], 'a later real ready transaction remains visible')
model.resetCardStateClaimState(stateClaims, 30, after)
assert.deepEqual(model.claimCardStateTransitions(stateClaims, 30, after), [], 'reconnect baseline never backfills historical state motion')
assert.deepEqual(model.claimCardStateTransitions(stateClaims, 29, before), [], 'stale snapshot cannot rewind live authoritative state')

const attackStateClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(attackStateClaims, 40, before, 100)
const attackEvent = { ...event, sequence:101, type:'attack', playerIndex:0, cards:[card('same'), targetCard] }
const [attackRest] = model.claimCardStateTransitions(attackStateClaims, 41, after, [attackEvent])
assert.equal(attackRest.transactionKey, '41:same:active>rested', 'attack rest keeps the authority revision transaction identity')
assert.equal(attackRest.attackSequence, 101, 'fresh attack event binds to the same active-to-rested transaction')
assert.equal(attackRest.attackTargetInstanceId, targetCard.instanceId, 'legion target is carried into the combined attack-rest motion')
assert.equal(attackRest.attackTargetPlayerIndex, 1, 'defending player is carried into the combined attack-rest motion')
assert.deepEqual(model.claimCardStateTransitions(attackStateClaims, 41, before, [attackEvent]), [], 'same revision cannot replay or reverse the combined attack-rest transaction')
model.resetCardStateClaimState(attackStateClaims, 50, after, 110)
assert.deepEqual(model.claimCardStateTransitions(attackStateClaims, 51, before, [{ ...attackEvent, sequence:110 }]).map(change => change.attackSequence),
  [undefined], 'a historical attack at the reconnect baseline cannot bind to a later real ready transaction')

const directAttackFactClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(directAttackFactClaims, 52, before, 100)
const directAttackFact = { ...attackEvent, playerCardStateTransition:{ instanceId:'same', fromTapped:false, toTapped:true } }
const [directAttackRest] = model.claimCardStateTransitions(directAttackFactClaims, 53, after, [directAttackFact])
assert.equal(directAttackRest.transactionKey, '101:same:active>rested',
  'an attack-bound state fact uses the existing attack event identity')
assert.equal(directAttackRest.attackSequence, 101,
  'the attack event can own and decorate its own active-to-rested fact')
assert.equal(directAttackRest.presentationFactSequence, 101,
  'the direct attack fact exposes the same authority sequence to the presentation coordinator')
assert.deepEqual(model.claimCardStateTransitions(directAttackFactClaims, 53, after, [directAttackFact]), [],
  'retransmitting the attack-bound fact in the same revision cannot replay it')

const thunderAbortFactClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(thunderAbortFactClaims, 54, before, 200)
const thunderAbortFact = { ...directAttackFact, sequence:201, type:'attack-ended' }
const [thunderAbortRest] = model.claimCardStateTransitions(thunderAbortFactClaims, 55, after, [thunderAbortFact])
assert.equal(thunderAbortRest.transactionKey, '201:same:active>rested',
  'a thunder abort owns one rest transaction on the actual attack-ended event')
assert.equal(thunderAbortRest.attackSequence, undefined,
  'attack-ended never invents a lunge transaction when no attack event was published')
assert.equal(thunderAbortRest.presentationFactSequence, 201,
  'the thunder abort exposes only the attack-ended authority identity')
assert.deepEqual(model.claimCardStateTransitions(thunderAbortFactClaims, 55, after, [thunderAbortFact]), [],
  'retransmitting the thunder abort fact cannot replay the rest animation')

const sameRevisionStateClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(sameRevisionStateClaims, 60, before, 300)
const restFact = { ...event, sequence:301, type:'state', playerCardStateTransition:{ instanceId:'same', fromTapped:false, toTapped:true } }
const readyFact = { ...event, sequence:302, type:'state', playerCardStateTransition:{ instanceId:'same', fromTapped:true, toTapped:false } }
const sameRevisionStateChanges = model.claimCardStateTransitions(sameRevisionStateClaims, 61, before, [readyFact, restFact])
assert.deepEqual(sameRevisionStateChanges.map(change => change.transactionKey),
  ['301:same:active>rested', '302:same:rested>active'],
  'ordered explicit facts preserve two real state transitions even when the final snapshot equals the baseline')
assert.deepEqual(sameRevisionStateChanges.map(change => change.presentationFactSequence), [301, 302],
  'each state transition carries its own existing authority event identity')
assert.deepEqual(model.claimCardStateTransitions(sameRevisionStateClaims, 61, before, [restFact, readyFact]), [],
  'same-revision delivery cannot replay explicit state facts')
const orderedAttackStateClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(orderedAttackStateClaims, 62, before, 300)
const laterAttack = { ...attackEvent, sequence:303 }
const laterAttackRest = { ...restFact, sequence:304 }
const orderedAttackChanges = model.claimCardStateTransitions(orderedAttackStateClaims, 63, after,
  [laterAttackRest, laterAttack, readyFact, restFact])
assert.deepEqual(orderedAttackChanges.map(change => change.transactionKey),
  ['301:same:active>rested', '302:same:rested>active', '304:same:active>rested'],
  'same-revision rest-ready-attack-rest facts preserve their exact authority order')
assert.deepEqual(orderedAttackChanges.map(change => change.attackSequence), [undefined, undefined, 303],
  'a later attack binds only its following rest fact and never retroactively turns an earlier rest into a lunge')
const staleExplicitStateClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(staleExplicitStateClaims, 70, before, 400)
assert.deepEqual(model.claimCardStateTransitions(staleExplicitStateClaims, 71, after,
  [{ ...restFact, sequence:399 }]).map(change => change.transactionKey), ['71:same:active>rested'],
  'an event at the recovery watermark is ignored and the current snapshot uses the legacy fallback once')

const sharedWatermarkClaims = model.createCardStateClaimState()
model.resetCardStateClaimState(sharedWatermarkClaims, 80, before, 500)
const [watermarkRest] = model.claimCardStateTransitions(sharedWatermarkClaims, 81, after)
const [watermarkReady] = model.claimCardStateTransitions(sharedWatermarkClaims, 82, before)
assert.deepEqual([watermarkRest.orderingSequence, watermarkReady.orderingSequence], [500, 500],
  'legacy rest and ready may legitimately share one accepted event watermark used only for ordering')
assert.deepEqual([watermarkRest.transactionKey, watermarkReady.transactionKey],
  ['81:same:active>rested', '82:same:rested>active'],
  'different authority revisions remain distinct visual actions despite sharing an ordering watermark')

const transactionClaims = model.createMovementClaimState()
const handZones = new Map([['entrant', 'hand'], ['second-entrant', 'hand']])
model.resetMovementClaimState(transactionClaims, 9, 40, handZones)
const fieldZones = new Map([['entrant', 'field'], ['second-entrant', 'field']])
const playFact = { key:'10:0:entrant:hand>field', sequence:10, cardIndex:0, instanceId:'entrant', from:'hand', to:'field' }
const enterFact = { key:'11:0:entrant:hand>field', sequence:11, cardIndex:0, instanceId:'entrant', from:'hand', to:'field' }
const secondPlay = { key:'12:0:second-entrant:hand>field', sequence:12, cardIndex:0, instanceId:'second-entrant', from:'hand', to:'field' }
assert.equal(model.movementTransactionKey(41, playFact), '41:entrant:hand>field', 'movement transaction identity is revision, instance and normalized zones rather than event source')
assert.deepEqual(model.claimMovementTransactions(transactionClaims, 41, fieldZones, [playFact, enterFact, secondPlay]).map(fact => fact.key),
  [playFact.key, secondPlay.key], 'different event sources describing one authoritative entry are collapsed while different instances remain independent')
assert.deepEqual(model.claimMovementTransactions(transactionClaims, 42, fieldZones, [enterFact]), [], 'later snapshots cannot replay an already settled cross-zone migration')
const graveZones = new Map([['entrant', 'graveyard'], ['second-entrant', 'field']])
const leaveFact = { key:'13:0:entrant:field>graveyard', sequence:13, cardIndex:0, instanceId:'entrant', from:'field', to:'graveyard' }
assert.deepEqual(model.claimMovementTransactions(transactionClaims, 43, graveZones, [leaveFact]).map(fact => fact.key), [leaveFact.key], 'a real later departure of the same instance remains visible')
const reenterFact = { key:'14:0:entrant:graveyard>field', sequence:14, cardIndex:0, instanceId:'entrant', from:'graveyard', to:'field' }
assert.deepEqual(model.claimMovementTransactions(transactionClaims, 44, fieldZones, [reenterFact]).map(fact => fact.key), [reenterFact.key], 'the same instance may enter again after an authoritative departure')
const duplicateEnterAtDestination = { key:'15:0:entrant:field>field', sequence:15, cardIndex:0, instanceId:'entrant', from:'field', to:'field' }
assert.deepEqual(model.claimMovementTransactions(transactionClaims, 45, fieldZones, [duplicateEnterAtDestination]), [], 'a later enter description cannot masquerade as a same-zone move after the card has settled')
const firstMove = { key:'16:0:entrant:field>field', sequence:16, cardIndex:0, instanceId:'entrant', from:'field', to:'field', allowSameZone:true }
const secondMove = { key:'17:0:entrant:field>field', sequence:17, cardIndex:0, instanceId:'entrant', from:'field', to:'field', allowSameZone:true }
assert.deepEqual(model.claimMovementTransactions(transactionClaims, 46, fieldZones, [firstMove, secondMove]).map(fact => fact.key),
  [firstMove.key, secondMove.key], 'same-zone movements retain their distinct authoritative event identities')
model.resetMovementClaimState(transactionClaims, 17, 50, fieldZones)
assert.deepEqual(model.claimMovementTransactions(transactionClaims, 50, fieldZones, [playFact]), [], 'reconnect baseline does not backfill a historical entry')

const sameRevisionClaims = model.createMovementClaimState()
model.resetMovementClaimState(sameRevisionClaims, 20, 60, new Map([['chain-unit', 'field']]))
const sameRevisionBatch = model.beginMovementTransactionBatch(sameRevisionClaims, 61, new Map([['chain-unit', 'field']]))
assert.ok(sameRevisionBatch, 'a newer snapshot opens one ordered movement transaction batch')
const sameRevisionLeave = { key:'21:0:chain-unit:field>graveyard', sequence:21, cardIndex:0, instanceId:'chain-unit', from:'field', to:'graveyard' }
assert.equal(model.claimMovementTransaction(sameRevisionClaims, sameRevisionBatch, sameRevisionLeave), true, 'same-revision chain claims field-to-grave first')
assert.equal(sameRevisionBatch.cursor.get('chain-unit'), 'graveyard', 'accepted departure advances the per-instance batch cursor')
const sameRevisionReenter = { key:'22:0:chain-unit:graveyard>field', sequence:22, cardIndex:0, instanceId:'chain-unit', from:sameRevisionBatch.cursor.get('chain-unit'), to:'field' }
assert.equal(model.claimMovementTransaction(sameRevisionClaims, sameRevisionBatch, sameRevisionReenter), true, 'same-revision re-entry reads the accepted departure cursor')
assert.equal(sameRevisionBatch.cursor.get('chain-unit'), 'field', 'accepted re-entry advances the cursor back to field')

const duplicateDescriptionClaims = model.createMovementClaimState()
model.resetMovementClaimState(duplicateDescriptionClaims, 30, 70, new Map([['described-unit', 'hand']]))
const duplicateDescriptionBatch = model.beginMovementTransactionBatch(duplicateDescriptionClaims, 71, new Map([['described-unit', 'field']]))
assert.ok(duplicateDescriptionBatch, 'play snapshot opens a movement batch')
const describedPlay = { key:'31:0:described-unit:hand>field', sequence:31, cardIndex:0, instanceId:'described-unit', from:'hand', to:'field' }
assert.equal(model.claimMovementTransaction(duplicateDescriptionClaims, duplicateDescriptionBatch, describedPlay), true, 'play owns the hand-to-field migration')
const describedEnter = { key:'32:0:described-unit:field>field', sequence:32, cardIndex:0, instanceId:'described-unit', from:duplicateDescriptionBatch.cursor.get('described-unit'), to:'field' }
assert.equal(model.claimMovementTransaction(duplicateDescriptionClaims, duplicateDescriptionBatch, describedEnter), false, 'enter description at the accepted destination does not advance the cursor twice')

const interleavedClaims = model.createMovementClaimState()
model.resetMovementClaimState(interleavedClaims, 40, 80, new Map([['returning-unit', 'field'], ['other-unit', 'hand']]))
const interleavedBatch = model.beginMovementTransactionBatch(interleavedClaims, 81, new Map([['returning-unit', 'field'], ['other-unit', 'field']]))
assert.ok(interleavedBatch, 'interleaved instances share a batch without sharing cursors')
assert.equal(model.claimMovementTransaction(interleavedClaims, interleavedBatch,
  { key:'41:0:returning-unit:field>graveyard', sequence:41, cardIndex:0, instanceId:'returning-unit', from:'field', to:'graveyard' }), true)
assert.equal(model.claimMovementTransaction(interleavedClaims, interleavedBatch,
  { key:'42:0:other-unit:hand>field', sequence:42, cardIndex:0, instanceId:'other-unit', from:'hand', to:'field' }), true)
assert.equal(model.claimMovementTransaction(interleavedClaims, interleavedBatch,
  { key:'43:0:returning-unit:graveyard>field', sequence:43, cardIndex:0, instanceId:'returning-unit', from:interleavedBatch.cursor.get('returning-unit'), to:'field' }), true)
assert.deepEqual([...interleavedBatch.cursor.entries()].sort(), [['other-unit', 'field'], ['returning-unit', 'field']], 'different instance cursors remain isolated while event order is preserved')
model.finalizeMovementTransactionBatch(interleavedClaims, interleavedBatch, new Map([['returning-unit', 'field'], ['other-unit', 'field']]))
assert.equal(interleavedClaims.zoneRevision, 81, 'finalization commits the batch revision only after ordered claims finish')

const transformSource = { ...card('transform-real', 'S02-01M1', true), cardType:'master', isMasterLegion:true }
const transformPlayer = { ...player([[transformSource,null,null],[null,null,null]]),
  master:{ masterId:'S02-01M1', masterName:'public master', hp:8, maxHp:8, tapped:false, deployedAsLegion:true } }
let transformAssertions = 0
const transformEqual = (...args) => { assert.deepEqual(...args); transformAssertions++ }
transformEqual(model.persistentMasterMovementAnchorId({playerIndex:0}, transformSource,'master','field',[transformPlayer]),
  'master-0', 'a proven public master entity uses its own persistent source anchor without exposing its stored ID')
transformEqual(model.persistentMasterMovementAnchorId({playerIndex:0}, transformSource,'field','master',[transformPlayer]),
  'master-0', 'the same public identity binds the return destination')
for (const [event,source,from,to] of [
  [{},transformSource,'field','master'],
  [{playerIndex:1},transformSource,'field','master'],
  [{playerIndex:0},{...transformSource,hidden:true},'field','master'],
  [{playerIndex:0},{...transformSource,cardType:'legion'},'field','master'],
  [{playerIndex:0},{...transformSource,isMasterLegion:false},'field','master'],
  [{playerIndex:0},{...transformSource,cardId:'different-master'},'field','master'],
  [{playerIndex:0},transformSource,'field','graveyard'],
  [{playerIndex:0},{...transformSource,instanceId:''},'field','master'],
  [{playerIndex:0},undefined,'field','master'],
  [{playerIndex:0},{...transformSource,cardId:''},'field','master'],
]) transformEqual(model.persistentMasterMovementAnchorId(event,source,from,to,[transformPlayer]),null,
  'an unrelated, hidden, unowned or unproven entity must never borrow the master anchor')
transformEqual(model.collectVisualFieldState([transformPlayer]).has('master-0'),false,
  'a deployed master has one physical field entity; the empty metadata frame is not a state-animation entity')
const returnedPlayer={...transformPlayer,field:[[null,null,null],[null,null,null]],
  master:{...transformPlayer.master,deployedAsLegion:false,tapped:true}}
transformEqual(model.collectVisualFieldState([returnedPlayer]).get('master-0'),{instanceId:'master-0',tapped:true,zone:'master'},
  'a returned master resumes its ordinary public state identity')
const transformState=model.createCardStateClaimState()
// Coalesced updates expose the seat on both sides of a full round trip.
const seatBefore = model.collectVisualFieldState([{ ...returnedPlayer, master:{...returnedPlayer.master,tapped:false} }])
const seatAfter = model.collectVisualFieldState([returnedPlayer])
const returnedEvent = { sequence:21,type:'return',playerIndex:0,cards:[transformSource] }
model.resetCardStateClaimState(transformState,20,seatBefore,20)
transformEqual(model.claimCardStateTransitions(transformState,21,seatAfter,[returnedEvent]),[],
  'return already carries final rotation, including a merged snapshot')
model.resetCardStateClaimState(transformState,20,seatBefore,20)
transformEqual(model.claimCardStateTransitions(transformState,21,seatAfter,[{ ...returnedEvent,playerIndex:1 }]).length,1,
  'a return on the other seat does not consume this master turn')
transformEqual(model.returnedMasterLegion(returnedPlayer,[returnedEvent])?.instanceId,transformSource.instanceId,
  'a new turn during the return keeps the same physical owner')
const priorTransform=new Map([[transformSource.instanceId,{instanceId:transformSource.instanceId,tapped:true}]])
const nextTransform=new Map([[transformSource.instanceId,{instanceId:transformSource.instanceId,tapped:false}]])
const transformEvent={sequence:21,type:'put',playerIndex:0,originZone:'master',cards:[{...transformSource,tapped:false}]}
model.resetCardStateClaimState(transformState,20,priorTransform,20)
transformEqual(model.claimCardStateTransitions(transformState,21,nextTransform,[transformEvent]),[],
  'same-snapshot return/redeploy applies its orientation in the migration, without a second inferred state animation')
model.resetCardStateClaimState(transformState,20,priorTransform,20)
transformEqual(model.claimCardStateTransitions(transformState,21,nextTransform,[{...transformEvent,
  playerCardStateTransition:{instanceId:transformSource.instanceId,fromTapped:true,toTapped:false}}]).length,1,
  'a real explicit state fact is never suppressed by a form-change movement')
model.resetCardStateClaimState(transformState,20,priorTransform,20)
transformEqual(model.claimCardStateTransitions(transformState,21,nextTransform,[{...transformEvent,originZone:undefined}]).length,1,
  'an unknown origin retains the conservative ordinary state fallback')
model.resetCardStateClaimState(transformState,20,priorTransform,20)
transformEqual(model.claimCardStateTransitions(transformState,21,nextTransform,[{...transformEvent,originZone:'relic',
  cards:[{...transformSource,cardType:'artifact',tapped:false}]}]),[],
  'a proven relic-to-field form change uses the same orientation handoff')
model.resetCardStateClaimState(transformState,20,priorTransform,20)
transformEqual(model.claimCardStateTransitions(transformState,21,nextTransform,[]).length,1,
  'ordinary rest/ready still animates without a migration')
model.resetCardStateClaimState(transformState,20,priorTransform,20)
transformEqual(model.claimCardStateTransitions(transformState,22,nextTransform,[{...transformEvent,originZone:undefined,sequence:22},
  {sequence:21,type:'return',cards:[transformSource]}]),[],
  'legacy return/redeploy is proven by the ordered same-entity public return even without originZone')
model.resetCardStateClaimState(transformState,20,priorTransform,20)
transformEqual(model.claimCardStateTransitions(transformState,23,nextTransform,[transformEvent,
  {sequence:23,type:'state',cards:[{...transformSource,tapped:false}]}]).length,1,
  'a later independent state event must not be swallowed by an earlier migration with the same final orientation')
model.resetCardStateClaimState(transformState,20,new Map([[transformSource.instanceId,
  {instanceId:transformSource.instanceId,tapped:true,zone:'relic'}]]),20)
transformEqual(model.claimCardStateTransitions(transformState,21,new Map([[transformSource.instanceId,
  {instanceId:transformSource.instanceId,tapped:false,zone:'field'}]]),[]),[],
  'a known relic-to-field boundary is not an inferred standalone state turn, including legacy event shapes')

console.log(`Battle visual transition projection passed: ${120+transformAssertions}/${120+transformAssertions} assertions`)
