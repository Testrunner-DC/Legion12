import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { parse } from '@vue/compiler-sfc'
import ts from 'typescript'
const impactSource = readFileSync(new URL('../src/l12/game/battlefieldImpactPresentation.ts', import.meta.url), 'utf8')
const cardStateSource = readFileSync(new URL('../src/l12/game/CardStateTransitionLayer.vue', import.meta.url), 'utf8')
const hasOnlyLiteralWaapiEasings = source => !/\beasing\s*:[^,\n]*\bvar\s*\(/.test(source)

// Exercise the real hand reorder logic with geometry reads and writes traced.
const flipTs = readFileSync(new URL('../src/l12/useFlip.ts', import.meta.url), 'utf8')
const flipJs = ts.transpileModule(flipTs, { compilerOptions: {
  target:ts.ScriptTarget.ES2022, module:ts.ModuleKind.CommonJS,
} }).outputText
let teardown, enabled = true
const useFlip = Function('exports', 'require', flipJs + '\nreturn exports.useFlip')({}, () => ({
  nextTick: () => Promise.resolve(), onBeforeUnmount: fn => { teardown = fn },
  l12AnimationDuration: value => enabled ? value : 0,
}))
const moves = useFlip()
const visits = []
let shifted = false
const elements = ['a','b','c'].map(flipId => ({
  dataset:{ flipId },
  getBoundingClientRect() { visits.push('read-' + flipId); return { left:shifted ? 30 : 0, top:0 } },
  animate(frames) {
    visits.push('write-' + flipId)
    assert.equal(frames[0].transform, 'translate(-30px,0px)')
    return { cancel() { visits.push('cancel-' + flipId) } }
  },
}))
const hand = { querySelectorAll: () => elements }
enabled = false
moves.capture(hand)
await moves.play(hand)
assert.deepEqual(visits, [], 'disabled motion never reads a fan')
enabled = true
moves.capture(hand)
shifted = true
await Promise.all([moves.play(hand), moves.play(hand)])
const reads = ['read-a','read-b','read-c']
assert.deepEqual(visits, [...reads, ...reads, 'write-a','write-b','write-c'])
visits.length = 0
moves.capture(hand)
const stale = moves.play(hand)
moves.capture(hand)
await stale
assert.deepEqual(visits, [...reads, ...reads], 'a later capture supersedes earlier playback')
const pending = moves.play(hand)
teardown()
await pending
assert.deepEqual(visits, [...reads, ...reads, 'cancel-a','cancel-b','cancel-c'])

// Keep the single-entity/source-pixel contract. Staged routes are restricted to
// public play, public legion entry and public disaster reveal; ordinary zone
// moves and concealed or identity-less events never receive a center focus.
export function hasScopedZoneMovementMotion(source, troopSource = impactSource) {
  try {
    source = source.replace(/\r\n?/g, '\n')
    assert(hasOnlyLiteralWaapiEasings(source), 'WAAPI easing values must be concrete strings, not CSS var()')
    for (const required of ['pixelSource?.cloneNode(true)',
      '? resolveAuthoritativeCardVisibilitySurface(publicHolder) : publicHolder',
      'snapshotDecodedAuthoritativeCardVisual(pixelSource, sourceGhost)',
      'usesGraveyardAnchor ? genericPublicSourceGhost(draft.from)',
      'if (fallback) sourceGhost = genericPublicSourceGhost(draft.from)',
      'ghost.replaceWith(movement.preparedFaceGhost)',
      'activeGhostAnimation = wrapper.animate(frames,',
      'disasterPublicSourceGhost()', 'disasterRevealFrames(movement)',
      "easing:'cubic-bezier(.22, 1, .36, 1)', offset:.30",
      "easing:'cubic-bezier(.22, 1, .36, 1)', offset:.26",
      "back.src = '/assets/l12/card-back-disaster-v3.webp'",
      "document.querySelector('[data-l12-battle-layout]')",
      'button.current-disaster-card[data-l12-zone="disaster"]',
      'pixelSource instanceof HTMLElement && !usesGraveyardAnchor && !draft.disasterReveal'])
      assert(source.includes(required), required)
    assert(!source.includes('--move-mid-x') && !source.includes('l12-zone-card-pulse'))
    assert(source.includes("playedCard: event.type === 'play' && !concealed && Boolean(card?.instanceId)"))
    assert(source.includes('function playedCardFrames(movement: Movement): Keyframe[]'))
    assert(source.includes('if (movement.playedCard && !movement.legionEntry && !movement.disasterReveal)'))
    assert(source.includes('frames.splice(0, frames.length, ...playedCardFrames(movement))'))
    const holderStart = source.indexOf('function createMovementHolder(')
    const holderEnd = source.indexOf('\nfunction showNext(', holderStart)
    const holder = source.slice(holderStart, holderEnd)
    assert(holder.includes('if (destination instanceof HTMLElement) coverTarget(movement, destination)'))
    assert(holder.includes("wrapper.style.visibility = 'hidden'\n      revealTarget(movement)"))
    assert(source.includes("observer.observe(root, { childList:true, subtree:true, attributes:true,\n    attributeFilter:['data-card-instance-id'] })"))
    assert(!source.includes("attributeFilter:['data-card-instance-id','style']"))
    assert(source.includes('if (start.ghost && !draft.disasterReveal) createMovementHolder(draft, start.ghost)'))
    assert(source.includes('if (movement?.disasterReveal && movement.sourceGhost && !movement.holderWrapper)'))
    assert(source.includes('|| !createMovementHolder(movement, movement.sourceGhost)'))
    const setup = parse(source).descriptor.scriptSetup?.content
    assert(setup)
    const helperJs = ts.transpileModule(troopSource, {
      compilerOptions: { target:ts.ScriptTarget.ES2022, module:ts.ModuleKind.CommonJS },
    }).outputText
    const troopStrength = Function('exports', helperJs + '\nreturn exports.battlefieldImpactStrengthFromTroops')({})
    const tree = ts.createSourceFile('movement.ts', setup, ts.ScriptTarget.Latest, true, ts.ScriptKind.TS)
    const actualFunction = name => {
      const declaration = tree.statements.find(node => ts.isFunctionDeclaration(node) && node.name?.text === name)
      assert(declaration, name)
      const js = ts.transpileModule(declaration.getText(tree), {
        compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext },
      }).outputText
      return Function('battlefieldImpactStrengthFromTroops', js + '\nreturn ' + name)(troopStrength)
    }
    const compact = actualFunction('compactEntryFlight')
    const entries = Array.from({ length: 3 }, (_, n) => ({
      event: { playerIndex: 0, sequence: n + 1, type: 'put' },
      draft: { legionEntry: true, from: 'hand', sourceEvidence: 'cursor', card: { instanceId: String(n) } },
    }))
    const checkFlight = (list, speed = 'fast', viewer = 0, fresh = list.map(item => item.event)) =>
      compact(list, fresh, viewer, speed)
    for (const n of [1, 2, 3]) {
      const batch = entries.slice(0, n)
      const fast = checkFlight(batch)
      assert(fast > 0 && n * fast <= 350)
      assert(checkFlight(batch, 'off') > 0 && checkFlight(batch, 'off') <= fast)
      assert.equal(checkFlight(batch, 'standard'), undefined)
      assert.equal(checkFlight(batch, 'fast', 1), undefined)
    }
    for (const patch of [{ concealed:true }, { covered:true }, { from:'library' },
      { sourceEvidence:'fallback' }, { legionEntry:false }, { card:undefined }]) {
      const other = { ...entries[1], draft: { ...entries[1].draft, ...patch } }
      assert.equal(checkFlight([entries[0], other]), undefined)
    }
    assert.equal(checkFlight([{ ...entries[0], event:{ playerIndex:0, effectSceneId:'public' } }]), undefined)
    assert.equal(checkFlight(entries, 'fast', 0, [...entries.map(x => x.event), { type:'reveal' }]), undefined)
    assert(setup.includes('if (!props.playbackSpeed && !props.paused && !props.prompts.length)'))
    assert(setup.includes('props.allowCompactEntry ? compactEntryFlight('))
    const ordinary = actualFunction('ordinaryPlayFlight')
    const card = { instanceId:'public' }
    const enter = { type:'play', playerIndex:1, playerLogTiming:'enter', cards:[card] }
    const flight = { legionEntry:true, entryTransactionKey:'group', from:'hand', to:'field', card }
    const single = (event, draft, speed, player, fresh = [event]) =>
      ordinary([{ event, draft }], fresh, player, speed)
    for (const [speed, expected] of [['fast',190], ['off',80], ['standard',undefined]]) {
      assert.equal(single(enter, flight, speed, 1), expected)
      assert.equal(single(enter, { ...flight, sourceEvidence:'fallback' }, speed, 1), expected)
    }
    for (const player of [0, undefined]) assert.equal(single(enter, flight, 'fast', player), undefined)
    for (const patch of [{type:'reveal'}, {type:'put'}, {effectSceneId:'effect'},
      {playerLogTiming:'promotion-enter'}, {cards:[]}, {cards:[card,card]}, {cards:[{instanceId:'different'}]}])
      assert.equal(single({ ...enter, ...patch }, flight, 'fast', 1), undefined)
    for (const patch of [{concealed:true}, {covered:true}, {from:'library'}, {to:'graveyard'},
      {legionEntry:false}, {card:undefined}, {entryTransactionKey:undefined}])
      assert.equal(single(enter, { ...flight, ...patch }, 'fast', 1), undefined)
    assert.equal(single(enter, flight, 'off', 1, [enter, { type:'reveal' }]), undefined)
    assert.equal(single(enter, flight, 'fast', 1, [{ ...enter }]), undefined)
    assert(setup.includes('if (movement.compactFlightMs !== undefined) return movement.compactFlightMs'))
    const wake = actualFunction('mixedEntryWake')
    const mixed = [enter, { type:'log' }]
    const candidate = (event = enter, draft = flight, speed = 'fast', player = 1, batch = mixed) =>
      wake([{ event, draft }], batch, player, speed)
    assert.equal(candidate(), true)
    for (const speed of ['standard','off']) assert.equal(candidate(enter, flight, speed), false)
    assert.equal(wake([{event:enter, draft:flight}], mixed, undefined, 'fast'), false)
    assert.equal(wake([{event:enter, draft:flight}], mixed, 0, 'fast'), false)
    assert.equal(wake([{event:enter, draft:flight}], [enter], 1, 'fast'), false)
    assert.equal(wake([{event:enter, draft:flight}, {event:enter, draft:flight}], mixed, 1, 'fast'), false)
    for (const patch of [{ concealed:true }, { covered:true }, { from:'library' }, { to:'graveyard' },
      { legionEntry:false }, { card:undefined }, { entryTransactionKey:undefined }])
      assert.equal(candidate(enter, { ...flight, ...patch }), false)
    assert(setup.includes('preferEntryFrame: draft.ordinaryPlayStartedAt !== undefined || wakeMixedEntry'))
    const remaining = actualFunction('remainingEntryFlight')
    assert.equal(remaining(80, 15, true), 80)
    assert.equal(remaining(80, 38.9, true), 62)
    assert.equal(remaining(80, 50, true), 50)
    assert.equal(remaining(80, 200, true), 50)
    assert.equal(remaining(80, 50, false), 80)
    assert.equal(remaining(190, 50, true), remaining(190, 50))
    assert.equal(remaining(80, Number.NaN, true), 80)
    for (const wait of [0, -1, Number.NaN, Infinity, 40]) assert.equal(remaining(190, 20, false, wait), 170)
    assert.equal(remaining(190, 20, true, 90.9), 120)
    assert.equal(remaining(190, 20, false, 150), 80)
    assert.equal(remaining(190, 110, true, 2000), 80)
    assert.equal(remaining(80, 15, true, 500), 80)
    assert.equal(remaining(80, 15, false, 500), 80)
    assert(setup.includes('movement.compactFlightMs === 190 ? props.readEntryWait?.() : 0'))
    for (const [nominal, minimum] of [[190,80], [80,50]]) {
      for (const elapsed of [-1, 0, Number.NaN, Infinity]) assert.equal(remaining(nominal, elapsed), nominal)
      let last = nominal
      for (const elapsed of [1, 15, 32, 70, 110.2, 140, 320, 5000]) {
        const current = remaining(nominal, elapsed)
        assert(Number.isInteger(current) && current >= minimum && current <= last)
        last = current
      }
      assert.equal(last, minimum)
    }
    assert(setup.includes('if (ordinary !== undefined) drafts[0]!.draft.ordinaryPlayStartedAt = performance.now()'))
    assert(setup.includes('movement.effectiveFlightMs ??= remainingEntryFlight'))
    assert(setup.includes('Boolean(movement.sourceWasGenericBack && movement.preparedFaceGhost)'))
    assert(setup.includes('if (movement.effectiveFlightMs !== undefined) return movement.effectiveFlightMs'))
    assert(setup.includes('if (image !== face && !await waitForDecodedMovementFace(preparedFace))'))
    const formatAnimationClock = actualFunction('formatMovementAnimationClockValue')
    assert.equal(formatAnimationClock(null), 'null')
    assert.equal(formatAnimationClock(undefined), 'undefined')
    assert.equal(formatAnimationClock(0), '0')
    assert.equal(formatAnimationClock(134.26), '134.3')
    const restoreAnimationStart = actualFunction('restorePendingMovementAnimationStart')
    const pendingAnimation = { startTime: null }
    assert.equal(restoreAnimationStart(pendingAnimation, 250), true)
    assert.equal(pendingAnimation.startTime, 250)
    assert.equal(restoreAnimationStart({ startTime: 10 }, 300), false)
    assert.equal(restoreAnimationStart({ startTime: null }, null), false)
    assert.equal(restoreAnimationStart({ startTime: null }, Infinity), false)
    const scheduleRecovery = actualFunction('scheduleMovementStartRecovery')
    assert(source.includes('scheduleMovementStartRecovery(movement, animation, audioPreferences.animation, () => {'))
    const probe = (speed, started, duration, startTime = null, timelineReady = true) => {
      const frames = [], attempts = [], animation = { startTime }
      let now = 0
      scheduleRecovery({ ordinaryPlayStartedAt: started, compactFlightMs: duration }, animation, speed, () => {
        attempts.push(now)
        restoreAnimationStart(animation, timelineReady || now === 2 ? now : null)
      }, callback => frames.push(callback))
      assert.deepEqual(attempts, [])
      for (now = 1; now <= 2; now++) frames.shift()?.()
      assert.equal(frames.length, 0)
      assert.equal(animation.startTime, startTime ?? attempts.at(-1))
      return attempts
    }
    assert.deepEqual(probe('fast', 0, 190), [1])
    assert.deepEqual(probe('fast', 1, 190, null, false), [1, 2])
    assert.deepEqual(probe('fast', 1, 190, 12), [2])
    assert.deepEqual(probe('fast', undefined, 190), [2])
    assert.deepEqual(probe('fast', 1, 451), [2])
    assert.deepEqual(probe('standard', 1, 190), [2])
    assert.deepEqual(probe('off', 1, 80), [2])
    assert(source.includes('restorePendingMovementAnimationStart(animation, timelineTime)'))
    assert(source.includes('current=${formatMovementAnimationClockValue(anim?.currentTime)}'))
    assert(source.includes('ANIMCOORD expected=${Math.round(source.x)},${Math.round(source.y)} host=${hostRect'))
    assert(source.includes('animation.startTime !== null) return'))
    assert(source.includes('if (document.hidden || typeof timelineTime !== \'number\' || animation.startTime !== null) return'))
    assert(!source.includes('Number(anim.currentTime) || 0'), 'unresolved animation time must not be reported as a zero-time frame')
    const entry = actualFunction('isLegionEntryMovement')
    for (const type of ['play', 'put', 'enter', 'move', 'attach', 'reveal', 'counter-set', 'mill'])
      for (const cardType of ['legion', 'tactic', 'relic', 'master', undefined])
        for (const from of ['hand', 'library', 'graveyard', 'resolving', 'field'])
          for (const to of ['field', 'hand', 'graveyard'])
            for (const concealed of [false, true]) {
              const expected = !concealed && cardType === 'legion' && from !== 'field' && to === 'field'
                && ['play', 'put', 'enter'].includes(type)
              assert.equal(Boolean(entry({ type }, { cardType }, from, to, concealed)), expected)
            }
    assert.equal(Boolean(entry({ type: 'play' }, undefined, 'hand', 'field', false)), false)

    const impact = actualFunction('legionEntryImpact')
    for (const troops of [undefined, null, 0, -1, NaN, Infinity, '3000', true])
      assert.deepEqual(impact({ troops }), { strength: 0 })
    assert.deepEqual(impact({ troops: 2000 }), { tier: 'light', strength: .35 })
    assert.deepEqual(impact({ troops: 3000 }), { tier: 'medium', strength: .65 })
    assert.deepEqual(impact({ troops: 6000 }), { tier: 'heavy', strength: 1 })
    assert.deepEqual(impact({ troops: null, baseTroops: 6000 }), { tier: 'heavy', strength: 1 })
    assert.deepEqual(impact({ troops: 0, baseTroops: 6000 }), { strength: 0 })

    const simplified = actualFunction('simplifiedEntryMotion')
    // Execute only this actual pure preference predicate with isolated globals.
    const preference = Function('l12BattleMotionDisabled', 'window', `return (${simplified.toString()})()`)
    for (const off of [false, true]) for (const reduce of [false, true])
      assert.equal(preference(() => off,
        { matchMedia: query => ({ matches: query === '(prefers-reduced-motion: reduce)' && reduce }) }), off)

    const declarations = new Map()
    const walk = node => {
      if (ts.isVariableDeclaration(node) && ts.isIdentifier(node.name)
        && ['frames', 'directFrames'].includes(node.name.text)) {
        assert(!declarations.has(node.name.text), 'ambiguous frame selector')
        declarations.set(node.name.text, node.initializer)
      }
      ts.forEachChild(node, walk)
    }
    const showNext = tree.statements.find(node => ts.isFunctionDeclaration(node) && node.name?.text === 'showNext')
    assert(showNext)
    walk(showNext)
    const frames = declarations.get('frames')
    const direct = declarations.get('directFrames')
    assert(ts.isArrayLiteralExpression(direct) && direct.elements.length === 2)
    assert(ts.isConditionalExpression(frames) && frames.condition.getText(tree) === 'movement.disasterReveal')
    assert.equal(frames.whenTrue.getText(tree), 'disasterRevealFrames(movement)')
    const ordinaryFrames = frames.whenFalse
    assert(ts.isConditionalExpression(ordinaryFrames) && ordinaryFrames.condition.getText(tree) === 'movement.legionEntry')
    const entryFrames = ordinaryFrames.whenTrue
    assert(ts.isConditionalExpression(entryFrames) && entryFrames.condition.getText(tree) === 'movement.entrySimplified')
    assert.equal(entryFrames.whenTrue.getText(tree), 'directFrames')
    assert.equal(entryFrames.whenFalse.getText(tree), 'legionEntryFrames(movement)')
    assert(ts.isArrayLiteralExpression(ordinaryFrames.whenFalse) && ordinaryFrames.whenFalse.elements.length === 4)
    for (const regular of [direct, ordinaryFrames.whenFalse]) {
      assert(!/center|focus|legionEntryFrames|impactScale/.test(regular.getText(tree)))
    }
    assert(!ordinaryFrames.whenFalse.getText(tree).includes('playedCardFrames'),
      'ordinary move/discard/return frames must remain outside the public play focus route')
    const disasterFrames = tree.statements.find(node => ts.isFunctionDeclaration(node)
      && node.name?.text === 'disasterRevealFrames')
    assert(disasterFrames?.body)
    const simplifiedDisaster = disasterFrames.body.statements.find(node => ts.isIfStatement(node))
    assert(ts.isIfStatement(simplifiedDisaster)
      && simplifiedDisaster.expression.getText(tree) === 'movement.disasterSimplified')
    assert(ts.isReturnStatement(simplifiedDisaster.thenStatement)
      && ts.isArrayLiteralExpression(simplifiedDisaster.thenStatement.expression)
      && simplifiedDisaster.thenStatement.expression.elements.length === 2)
    const fullDisaster = disasterFrames.body.statements.at(-1)
    assert(ts.isReturnStatement(fullDisaster) && ts.isArrayLiteralExpression(fullDisaster.expression)
      && fullDisaster.expression.elements.length === 6)
    for (const css of [
      '.moving-card.legion-entry:not(.entry-simplified){animation-name:l12-legion-entry-flight;',
      '.moving-card.legion-entry.entry-simplified{animation-name:l12-legion-entry-handoff;',
      '.zone-card-movement:not(.movement-ready) .legion-entry-impact{animation-play-state:paused}',
    ]) assert(source.includes(css), css)
    return true
  } catch {
    return false
  }
}

const source = readFileSync(new URL('../src/l12/game/ZoneMovementPresentationLayer.vue', import.meta.url), 'utf8').replace(/\r\n?/g, '\n')
assert(hasScopedZoneMovementMotion(source), 'actual movement source must retain scoped choreography and old source/ordinary-move guards')
assert(hasOnlyLiteralWaapiEasings(cardStateSource), 'card-state WAAPI easing values must be concrete strings, not CSS var()')
assert(cardStateSource.includes("easing: transition.attackSequence === undefined ? 'cubic-bezier(.22, 1, .36, 1)' : 'linear'"),
  'card-state standard easing must retain the resolved standard motion curve')
const mutations = [
    ['incomplete public face handoff', 'Boolean(movement.sourceWasGenericBack && movement.preparedFaceGhost)', 'Boolean(movement.sourceWasGenericBack || movement.preparedFaceGhost)'],
  ['concealed entries', '!concealed && card?.cardType', 'card?.cardType'],
  ['non-legion entries', "card?.cardType === 'legion'", 'true'],
  ['field-to-field entries', "&& from !== 'field'", ''],
  ['non-field destination', "&& to === 'field'", ''],
  ['other event entries', "event.type === 'enter')", "event.type === 'enter' || event.type === 'move')"],
  ['source identity', 'pixelSource?.cloneNode(true)', 'pixelSource?.cloneNode(false)'],
  ['persistent master metadata is not the physical face', '? resolveAuthoritativeCardVisibilitySurface(publicHolder) : publicHolder', '? publicHolder : publicHolder'],
  ['decoded source pixels', 'snapshotDecodedAuthoritativeCardVisual(pixelSource, sourceGhost)', 'unverifiedSourcePixels(pixelSource, sourceGhost)'],
  ['unknown-zone card back', 'usesGraveyardAnchor ? genericPublicSourceGhost(draft.from)', 'usesGraveyardAnchor ? guessedSourceFace(draft.from)'],
  ['missing anchor back', 'if (fallback) sourceGhost = genericPublicSourceGhost(draft.from)', 'if (fallback) sourceGhost = undefined'],
  ['duplicate flight', 'ghost.replaceWith(movement.preparedFaceGhost)', 'wrapper.appendChild(movement.preparedFaceGhost)'],
  ['single WAAPI path', 'activeGhostAnimation = wrapper.animate(frames,', 'activeGhostAnimation = wrapper.animate([],'],
  ['WAAPI easing cannot be a CSS variable', "easing:'cubic-bezier(.2,.8,.3,1)'", "easing:'var(--l12-ease-standard)'"],
  ['unscoped staged animation', 'const frames = movement.disasterReveal', 'const frames = true'],
  ['generic disaster staging', 'const frames = movement.disasterReveal', 'const frames = movement.disasterReveal || movement.legionEntry'],
  ['disaster uses legion choreography', '? disasterRevealFrames(movement)', '? legionEntryFrames(movement)'],
  ['disaster loses essential handoff', 'if (movement.disasterSimplified) return [', 'if (false) return ['],
  ['disaster back guessed from authority face', "back.src = '/assets/l12/card-back-disaster-v3.webp'", "back.src = movement.card.imageUrl"],
  ['disaster pixels snapshot from settled face', '&& !usesGraveyardAnchor && !draft.disasterReveal)', '&& !usesGraveyardAnchor)'],
  ['disaster target leaves battle layout', "document.querySelector('[data-l12-battle-layout]')", 'document'],
  ['disaster target widened to a zone', 'button.current-disaster-card[data-l12-zone="disaster"]', '[data-l12-zone="disaster"]'],
  ['disaster owner skips release', "wrapper.style.visibility = 'hidden'\n      revealTarget(movement)", "wrapper.style.visibility = 'hidden'"],
  ['attribute-only destination owner', "observer.observe(root, { childList:true, subtree:true, attributes:true,\n    attributeFilter:['data-card-instance-id'] })", "observer.observe(root, { childList:true, subtree:true })"],
  ['visibility observer style feedback', "attributeFilter:['data-card-instance-id']", "attributeFilter:['data-card-instance-id','style']"],
  ['reduced animation central flight', '? movement.entrySimplified ? directFrames : legionEntryFrames(movement)', '? movement.entrySimplified ? legionEntryFrames(movement) : legionEntryFrames(movement)'],
  ['regular move central flight', ': [\n              { transform:', ': legionEntryFrames(movement) || [\n              { transform:'],
  ['off preference bypass', 'return l12BattleMotionDisabled()', 'return false'],
  ['system preference override', 'return l12BattleMotionDisabled()', "return l12BattleMotionDisabled() || window.matchMedia('(prefers-reduced-motion: reduce)').matches"],
  ['zero troop fallback', 'rawTroops == null ?', '!rawTroops ?'],
  ['unguarded template entry', '.moving-card.legion-entry:not(.entry-simplified)', '.moving-card'],
  ['unpaused preparation impact', '.zone-card-movement:not(.movement-ready) .legion-entry-impact', '.unrelated .legion-entry-impact'],
  ['old generic midpoint', '</style>', '.moving-card{--move-mid-x:0}</style>'],
  ['old generic pulse', '</style>', '@keyframes l12-zone-card-pulse{}</style>'],
]
for (const [name, before, after] of mutations) {
  assert(source.includes(before), `mutation target must exist: ${name}`)
  const changed = source.replace(before, after)
  assert.equal(hasScopedZoneMovementMotion(changed), false, `contract must reject ${name}`)
}
const invalidCardStateEasing = cardStateSource.replace(
  "easing: transition.attackSequence === undefined ? 'cubic-bezier(.22, 1, .36, 1)' : 'linear'",
  "easing: transition.attackSequence === undefined ? 'var(--l12-ease-standard)' : 'linear'")
assert.notEqual(invalidCardStateEasing, cardStateSource, 'card-state invalid easing mutation target must exist')
assert.equal(hasOnlyLiteralWaapiEasings(invalidCardStateEasing), false,
  'card-state contract must reject CSS variable values passed to WAAPI')
const helperMutations = [
  ['string troop coercion', "typeof value !== 'number' || !Number.isFinite(value)", '!Number.isFinite(Number(value))'],
  ['non-finite troops', '!Number.isFinite(value)', 'false'],
]
for (const [name, before, after] of helperMutations) {
  assert(impactSource.includes(before), `shared mutation target must exist: ${name}`)
  assert.equal(hasScopedZoneMovementMotion(source, impactSource.replace(before, after)), false,
    `contract must reject shared ${name}`)
}
console.log(`Scoped zone-motion source contract passed: actual source + ${mutations.length + helperMutations.length} hostile mutations`)
