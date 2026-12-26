import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
import { parse } from '@vue/compiler-sfc'
import './test-opening-setup-countdown.mjs'
import './test-battle-result-lineup.mjs'

const path = new URL('../src/l12/game/PromptOverlay.vue', import.meta.url)
const gameBoardPath = new URL('../src/l12/game/GameBoard.vue', import.meta.url)
const source = readFileSync(path, 'utf8')
const gameBoardSource = readFileSync(gameBoardPath, 'utf8')
const parsed = parse(source, { filename: 'PromptOverlay.vue' })
assert.deepEqual(parsed.errors, [], 'PromptOverlay opening presentation must remain a valid Vue SFC')
assert.ok(parsed.descriptor.scriptSetup?.content, 'PromptOverlay must retain script setup')
assert.ok(parsed.descriptor.template?.content, 'PromptOverlay must retain its real template')
assert.ok(parsed.descriptor.styles.length, 'PromptOverlay must retain scoped presentation styles')

const faceoff = parse(readFileSync(new URL('../src/l12/game/OpeningFaceoff.vue', import.meta.url), 'utf8'))
assert.deepEqual(faceoff.errors, [])
const channel = readFileSync(new URL('../src/l12/openingChannel.ts', import.meta.url), 'utf8')
const transition = readFileSync(new URL('../src/l12/OpeningTransition.vue', import.meta.url), 'utf8')
assert.match(transition, /<OpeningFaceoff /)
assert.match(parsed.descriptor.template.content, /<OpeningFaceoff /)
assert.doesNotMatch(transition, /bridge-flank|>XII<|@keyframes/)
const script = [parsed.descriptor.scriptSetup.content, faceoff.descriptor.scriptSetup.content, channel].join('\n')
const template = parsed.descriptor.template.content + faceoff.descriptor.template.content
const style = [...parsed.descriptor.styles, ...faceoff.descriptor.styles].map(block => block.content).join('\n')
const scriptAst = ts.createSourceFile('PromptOverlay.ts', script, ts.ScriptTarget.Latest, true, ts.ScriptKind.TS)
assert.deepEqual(scriptAst.parseDiagnostics, [], 'PromptOverlay opening script must parse as TypeScript')

assert.doesNotMatch(script, /masterDeckBannerUrl|masterProfileUrl/,
  'the opening must use the real master card face instead of a separate banner/profile treatment')
assert.match(script, /const initiativeViewer = computed\(\(\) => props\.game\.players\.find\(player => player\.playerIndex === props\.game\.you\)/,
  'left/right identity must belong to the actual viewer instead of the sandbox-controlled actor')
assert.match(script, /\.\.\.props\.game\.players\.filter\(player => player\.playerIndex !== initiativeViewer\.value\.playerIndex\),\s*initiativeViewer\.value/,
  'the opponent must render before the viewer so the stage remains opponent-left and viewer-right')

assert.match(script, /function hasAuthoritativeInitiativeRolls\(\)[\s\S]*props\.game\.players\.every[\s\S]*Number\.isInteger\(value\) && value >= 1 && value <= 6/,
  'local presentation may settle only after every authoritative die is valid')
assert.match(script, /function settleInitiativeDice\(\) \{\s*if \(!hasAuthoritativeInitiativeRolls\(\)\) return false/,
  'skip must never settle a temporary random face as the match result')
assert.match(script, /function skipOpeningIntro\(\)[\s\S]*openingIntroSkipped\.value = true[\s\S]*diceAnimationReadyToSettle\.value = true[\s\S]*settleInitiativeDice\(\)/,
  'skip must accelerate only local presentation and still consume the authoritative result')
assert.match(script, /const openingIntroDurationMs = 6230/,
  'the approved 6.23-second standard opening must have one explicit duration source')
assert.match(template, /'--opening-duration': `\$\{openingIntroDurationMs\}ms`/)
assert.match(style, /calc\(var\(--opening-duration\) \* var\(--l12-animation-scale,1\)\)/)
assert.match(script, /const duration = l12AnimationDuration\(openingIntroDurationMs\)[\s\S]*duration <= 0[\s\S]*diceAnimationReadyToSettle\.value = true[\s\S]*settleInitiativeDice\(\)/,
  'only the in-game off setting skips local rolling without fabricating a result')
assert.doesNotMatch(script, /prefers-reduced-motion/, 'the OS preference must not override standard/fast')

assert.match(script, /watch\(\(\) => \[props\.game\.matchId, props\.game\.phase\] as const/,
  'match and phase must share one lifecycle boundary instead of racing independent watchers')
assert.doesNotMatch(script, /watch\(\(\) => props\.game\.phase/,
  'a phase-only watcher could attribute the previous match result to a new match')
assert.doesNotMatch(script, /playMulliganDeal|mulliganDealTimer/,
  'the first opening slice must not retain the unapproved, unconsumed mulligan expansion')
assert.match(script, /waitingPrompt\.value\?\.kind !== 'initiative'[\s\S]*waitingPrompt\.value \|\| waitingDefense\.value/,
  'the non-choosing initiative viewer must keep the shared full opening instead of entering the passive wait tile')

function runtimeFunction(name, bindings = {}) {
  const declaration = scriptAst.statements.find(node => ts.isFunctionDeclaration(node) && node.name?.text === name)
  assert.ok(declaration, `missing runtime function: ${name}`)
  const compiled = ts.transpileModule(`${declaration.getText(scriptAst)}\nglobalThis.__result = ${name};`, {
    compilerOptions: { target: ts.ScriptTarget.ES2020, module: ts.ModuleKind.None },
  }).outputText
  const scope = {}
  const bindingNames = Object.keys(bindings)
  new Function('globalThis', ...bindingNames, compiled)(scope, ...bindingNames.map(key => bindings[key]))
  return scope.__result
}

// The first pointer movement may show the inspector before its click is delivered.
// Reserve the same reading lane before that movement, not only after focus appears.
{
  const declarations = scriptAst.statements.filter(ts.isVariableStatement)
    .flatMap(statement => [...statement.declarationList.declarations])
  const reservation = declarations.find(node => ts.isIdentifier(node.name)
    && node.name.text === 'reserveMulliganDetailSpace')
  assert.ok(reservation?.initializer, 'mulligan must reserve detail space before the first hover')
  const compiled = ts.transpileModule(`globalThis.__result = ${reservation.initializer.getText(scriptAst)};`, {
    compilerOptions: { target: ts.ScriptTarget.ES2020, module: ts.ModuleKind.None },
  }).outputText
  for (const [mobileLayout, mulligan, expected] of [
    [false, true, true], [false, false, false], [true, true, false], [true, false, false],
  ]) {
    const scope = {}
    const props = { mobileLayout }
    const phase = { value: mulligan }
    new Function('globalThis', 'computed', 'props', 'isMulliganPhase', compiled)(
      scope, getter => ({ get value() { return getter() } }), props, phase)
    assert.equal(scope.__result.value, expected, 'reserve only the non-mobile mulligan reading lane')
    props.inspectorVisible = true
    assert.equal(scope.__result.value, expected, 'inspector visibility cannot move the reserved lane')
  }
  assert.match(template, /'inspector-active': inspectorVisible \|\| reservePlacementDetailSpace \|\| reserveMulliganDetailSpace/,
    'mulligan and placement must share the existing inspector lane rather than create another overlay')
  assert.match(template, /@click="emit\('mulliganConfirm'\)"/,
    'layout reservation must preserve the authoritative mulligan confirmation event')
}

{
  let queried = false
  const offsets = { value: { 0: { x: 1, y: 1, scale: 1 } } }
  const syncTargets = runtimeFunction('syncMasterTargets', {
    nextTick(callback) { callback() },
    openingStage: { value: { getBoundingClientRect: () => ({ left: 0, top: 0, width: 100, height: 100 }), querySelector() { queried = true; throw new Error('deployed master must not query a landing card') } } },
    initiativePlayers: { value: [{ playerIndex: 0, master: { deployedAsLegion: true } }] },
    document: { querySelector() { queried = true; throw new Error('deployed master must not query a zone anchor') } },
    masterTargetOffsets: offsets,
  })
  syncTargets()
  assert.equal(queried, false, 'a master already deployed as a legion must not use the persistent master placeholder as a landing target')
  assert.deepEqual(offsets.value, {}, 'the previous match landing target must be cleared for a deployed master')
}

function executeDiceStart(animation, reduced = false, elapsed = 0, skipped = false) {
  let timeoutDelay = null
  let intervalStarts = 0
  let settles = 0
  const start = runtimeFunction('startInitiativeDice', {
    diceTimer: null,
    diceSettleTimer: null,
    diceSettled: { value: true },
    diceAnimationReadyToSettle: { value: false },
    openingIntroSkipped: { value: false },
    animatedRolls: { value: [1, 1] },
    openingIntroDurationMs: 6230,
    clearInterval() {},
    clearTimeout() {},
    setInterval() { intervalStarts += 1; return 11 },
    setTimeout(callback, delay) { timeoutDelay = delay; return 12 },
    window: { matchMedia: () => ({ matches: reduced }) },
    l12AnimationDuration: standard => animation === 'off' ? 0 : animation === 'fast' ? Math.round(standard * .55) : standard,
    syncMasterTargets() {},
    settleInitiativeDice() { settles += 1; return true },
  })
  start(elapsed, skipped)
  return { delay: timeoutDelay ?? 0, intervalStarts, settles }
}

assert.deepEqual(executeDiceStart('standard', false, 1800), { delay: 4430, intervalStarts: 1, settles: 0 })
assert.deepEqual(executeDiceStart('fast', false, 990), { delay: 2437, intervalStarts: 1, settles: 0 })
assert.deepEqual(executeDiceStart('standard', false, 100, true), { delay: 0, intervalStarts: 0, settles: 1 })
assert.deepEqual(executeDiceStart('standard'), { delay: 6230, intervalStarts: 1, settles: 0 })
assert.deepEqual(executeDiceStart('fast'), { delay: 3427, intervalStarts: 1, settles: 0 })
assert.deepEqual(executeDiceStart('off'), { delay: 0, intervalStarts: 0, settles: 1 })
assert.deepEqual(executeDiceStart('standard', true), { delay: 6230, intervalStarts: 1, settles: 0 })
assert.deepEqual(executeDiceStart('fast', true), { delay: 3427, intervalStarts: 1, settles: 0 })
assert.deepEqual(executeDiceStart('off', true), { delay: 0, intervalStarts: 0, settles: 1 })

function controlledTimers() {
  let nextId = 1
  const pending = new Map()
  return {
    api: {
      set(callback, delay) { const id = nextId++; pending.set(id, { callback, delay }); return id },
      clear(id) { pending.delete(id) },
    },
    pending,
    runOnly() {
      assert.equal(pending.size, 1, 'exactly one result timer must be pending')
      const [id, item] = pending.entries().next().value
      pending.delete(id)
      item.callback()
      return item.delay
    },
  }
}

function controlledLifecycle() {
  const events = []
  const state = { message: '', dice: 'idle', starts: 0 }
  const timers = controlledTimers()
  const create = runtimeFunction('createInitiativeLifecycle')
  const lifecycle = create({
    clearResult() { events.push('clear-result'); state.message = '' },
    showResult() { events.push('show-result'); state.message = '选择先攻' },
    stopDice() { events.push('stop-dice'); state.dice = 'stopped' },
    startEntry() { events.push('start-entry'); state.dice = 'running'; state.starts += 1 },
  }, timers.api)
  return { lifecycle, timers, events, state }
}

const sameMatch = controlledLifecycle()
sameMatch.lifecycle.transition({ matchId: 'A', phase: 'Initiative' })
assert.deepEqual(sameMatch.events, ['clear-result', 'stop-dice', 'start-entry'],
  'initial entry must clear old state before starting the current match')
sameMatch.lifecycle.transition({ matchId: 'A', phase: 'DisasterPreparation' }, { matchId: 'A', phase: 'Initiative' })
assert.equal(sameMatch.state.message, '选择先攻')
assert.equal(sameMatch.state.dice, 'stopped')
assert.equal(sameMatch.timers.runOnly(), 650, 'same-match initiative exit must clear its result after 650ms')
assert.equal(sameMatch.state.message, '')

const nextInitiative = controlledLifecycle()
nextInitiative.lifecycle.transition({ matchId: 'A', phase: 'Initiative' })
nextInitiative.lifecycle.transition({ matchId: 'A', phase: 'DisasterPreparation' }, { matchId: 'A', phase: 'Initiative' })
nextInitiative.lifecycle.transition({ matchId: 'B', phase: 'Initiative' }, { matchId: 'A', phase: 'DisasterPreparation' })
assert.equal(nextInitiative.timers.pending.size, 0, 'a new match must cancel the previous result timer')
assert.equal(nextInitiative.state.message, '', 'a new match must clear the previous result')
assert.equal(nextInitiative.state.dice, 'running', 'A Initiative to B Initiative must leave the B entry running')
assert.deepEqual(nextInitiative.events.slice(-3), ['clear-result', 'stop-dice', 'start-entry'],
  'new-match cleanup must happen before its entry starts')

const nextLaterPhase = controlledLifecycle()
nextLaterPhase.lifecycle.transition({ matchId: 'A', phase: 'Initiative' })
nextLaterPhase.lifecycle.transition({ matchId: 'B', phase: 'DisasterPreparation' }, { matchId: 'A', phase: 'Initiative' })
assert.equal(nextLaterPhase.state.message, '', 'A Initiative to a later B phase must not fabricate a B result')
assert.equal(nextLaterPhase.state.dice, 'stopped')
assert.equal(nextLaterPhase.state.starts, 1, 'a later B phase must not replay the opening')
assert.equal(nextLaterPhase.timers.pending.size, 0)

const initialLaterPhase = controlledLifecycle()
initialLaterPhase.lifecycle.transition({ matchId: 'B', phase: 'Mulligan' })
assert.equal(initialLaterPhase.state.message, '', 'opening a match in a later phase must not backfill a result')
assert.equal(initialLaterPhase.state.starts, 0)

assert.equal((template.match(/data-ui-contract="match-opening-stage"/g) || []).length, 1,
  'the initiative owner and waiting player must share one non-modal opening stage')
assert.match(template, /waiting: !isInitiative && \(waitingPrompt \|\| \(isMulliganPhase && !isMulligan\)\)/,
  'the waiting initiative viewer must not inherit ordinary waiting blur or tile styling')
const masterFaceSourcePattern = /class="opening-master-card"[\s\S]*<CardImage :card-id="player\.master\.masterId" :legacy-url="player\.master\.masterImageUrl"/
assert.match(template, masterFaceSourcePattern,
  'the opening must fly the real master card face into the current match')
assert.doesNotMatch(template.replace(':card-id="player.master.masterId"', ':card-id="game.players[0].master.masterId"'), masterFaceSourcePattern,
  'a hardcoded side cannot lend the current player master identity')
assert.doesNotMatch(template.replace(':legacy-url="player.master.masterImageUrl"', ':legacy-url="fakeCardFace"'), masterFaceSourcePattern,
  'an unrelated image cannot lend the authority master fallback')
assert.match(script, /data-tutorial-anchor="master"\]\[data-tutorial-player-index="\$\{player\.playerIndex\}"\]/,
  'the card landing must measure the existing player master-zone anchor')
assert.match(script, /'--master-target-scale': String\(target\?\.scale \?\? 0\)/,
  'a missing master-zone anchor must retract the presentation card instead of fabricating a landing target')
assert.match(template, /class="initiative-skip" @click="skipOpeningIntro">跳过演出<\/button>/,
  'the pure entrance must remain locally skippable')
assert.match(template, /class="initiative-resolution-message" role="status" aria-live="polite"/,
  'the selected side must use a brief accessible center result')
assert.match(template, /<Teleport :to="landscapeTeleportTarget\(\)">[\s\S]*initiative-resolution-message[\s\S]*<\/Teleport>\s*<Teleport :to="mobileLayout && minimized/,
  'the result must own an independent landscape teleport outside the conditional modal overlay')
assert.doesNotMatch(template, /先攻[^<]{0,12}(?:标记|飞向)|后攻[^<]{0,12}(?:标记|飞向)/,
  'no first/second marker may fly into or persist in either player area')
assert.match(template, /:data-tutorial-choice="choice"/,
  'the existing authoritative initiative choice remains the actual interaction')
assert.match(template, /<template v-if="!readOnly && prompt && diceSettled">/,
  'a read-only spectator must never inherit the initiative choice controls')
assert.match(gameBoardSource, /const promptOverlayMounted = computed\(\(\) => !props\.readOnly[\s\S]*props\.game\.phase === 'DisasterPreparation' \|\| props\.game\.phase === 'Initiative'\)/,
  'read-only spectators must mount the shared opening during Initiative without broadening other prompt phases')
assert.match(gameBoardSource, /const replayPromptOverlayMounted = computed\(\(\) => Boolean\([\s\S]*promptOverlayMounted\.value\s*&&\s*!\(props\.readOnly && props\.replayPlaybackSpeed\)/,
  'read-only replay must suppress interactive preparation prompts while preserving the live spectator opening')
assert.match(gameBoardSource, /<PromptOverlay v-if="replayPromptOverlayMounted"/,
  'replay prompt suppression must be enforced at the actual overlay mount')
assert.doesNotMatch(template, /opening-initiative-panel|initiative-opening-stage/,
  'the accepted opening must not return to the framed two-banner panel')
assert.match(template, /class="opening-versus"[^>]*>对阵<\/strong>/,
  'the centered versus beat must remain plain settlement-style text')
assert.match(template, /battleScene\(player\.faction\)/, 'Both public factions select the blended landscape')

assert.match(script, /function openingPlayerIdentity\([\s\S]*props\.readOnly[\s\S]*player\.name[\s\S]*player\.playerIndex === props\.game\.you \? '你' : player\.name \|\| '对方'/,
  'live opening must show self as you and the opponent public player id while replay shows both ids')
assert.match(template, /class="opening-versus-player"[\s\S]*player\.playerIndex !== game\.you[\s\S]*player\.master\.masterName[\s\S]*openingPlayerIdentity\(player\)[\s\S]*<template v-else>[\s\S]*openingPlayerIdentity\(player\)[\s\S]*player\.master\.masterName/,
  'opponent identity/master must sit above versus while self identity/master sits below it')
assert.match(template, /class="opening-die"[\s\S]*:aria-label="`\$\{openingPlayerIdentity\(player\)\}掷出\$\{animatedRolls\[player\.playerIndex\] \?\? 1\}点`"/,
  'each die must keep an accessible player mapping without painting a second visible player id')
assert.doesNotMatch(template, /class="opening-die"[\s\S]{0,240}<small>\{\{ openingPlayerIdentity\(player\) \}\}<\/small>/,
  'dice must not replace the persistent matchup identity with a second visible player id')
assert.doesNotMatch(template, /class="opening-versus-player"[^>]*:style=/,
  'central player ids must not inherit a faction-colored inline style')
assert.doesNotMatch(script, /--opening-perspective|--opening-depth-origin/,
  'opening masters must not receive per-side depth projection variables')
assert.match(script, /masterTargetOffsets\.value\[player.playerIndex\]/, 'Land by player index')

assert.doesNotMatch(template, /opening-master-card[\s\S]{0,420}opening-master-name/,
  'player identity must not remain attached below either flying master card')
assert.ok(template.includes("sideOf(game, game.firstPlayer) === sideOf(game, me.playerIndex) ? '我方先手' : '我方后手'"),
  '同队另一位主宰的先后手必须与队伍一致')
assert.match(template, /class="mulligan-stage"[\s\S]*我方先手[\s\S]*我方后手[\s\S]*选择要换掉的手牌/,
  'mulligan must explain the player role above the real hand without a modal panel')
assert.match(template, /class="mulligan-card"[\s\S]*:name="card\.name"/,
  'mulligan cards need a dedicated local presentation hook')
assert.doesNotMatch(template, /data-tutorial-mulligan-card[\s\S]{0,260}meta="手牌"/,
  'mulligan cards must not repeat the obvious hand-zone label')
assert.match(template, /class="mulligan-stage"[\s\S]*?class="prompt-minimize"[^>]*@click="minimizePrompt"[\s\S]*?<SetupDecisionClock mulligan /,
  'the real hand must support minimizing without losing the setup clock')
assert.match(template, /:badge="mulliganSelectedIds\.includes\(card\.instanceId\) \? '换掉' : ''"/,
  'only cards queued for replacement show the swap marker')
assert.match(template, /data-tutorial-action="keep-all-mulligan"[^>]*@click="keepAllMulligan">全部保留<\/button>\s*<button[^>]*data-tutorial-action="confirm-mulligan"[^>]*:disabled="[^"]*!mulliganSelectedIds\.length"[^>]*@click="emit\('mulliganConfirm'\)"/,
  'players must explicitly keep all cards when none are selected')
assert.match(template, /mulliganSelectedIds\.length \? '换掉 ' \+ mulliganSelectedIds\.length \+ ' 张' : '换掉所选'/,
  'the swap button must show the exact selection count')
assert.match(gameBoardSource, /function keepAllMulligan\(\) \{\s*mulliganIds\.value = \[\]\s*freeCommand\('mulligan'\)/,
  'keep all must atomically submit an explicit empty selection through the existing command')
assert.match(gameBoardSource, /@mulligan-keep-all="keepAllMulligan"/,
  'the real board must bind the approved keep-all action')

for (const contract of [
  '.opening-presentation', '.opening-master-card', '.opening-versus',
  '.opening-die', '.opening-action', '.mulligan-stage', '.initiative-resolution-message',
]) assert.ok(style.includes(contract), `opening style missing: ${contract}`)
assert.match(style, /\.initiative-skip\{[^}]*min-height:44px/,
  'the skip control must remain a real mobile touch target')
assert.match(style, /\.initiative-resolution-message\{[^}]*pointer-events:none/,
  'the brief result may not block the following disaster preparation interaction')
assert.match(style, /\.l12-prompt-overlay\.mobile-safe-overlay \.mulligan-stage \.mulligan-card-row\s*\{[^}]*max-height:100%/,
  'the mulligan hand must override the generic mobile strip cap so the selection marks are not clipped')
assert.match(style, /\.l12-prompt-overlay\.mobile-safe-overlay \.prompt-card-strip\{[^}]*max-height:54vh/,
  'other mobile prompt strips must retain their bounded scrolling height')
assert.match(style, /\.opening-landscape i:first-child\{mask-image:linear-gradient/)
assert.match(style, /\.opening-landscape i:nth-child\(2\)\{mask-image:linear-gradient/)
assert.match(style, /\.opening-versus-player\.opponent\{top:23%\}/)
assert.match(style, /\.opening-versus-player\.mine\{top:67%\}/)
assert.doesNotMatch(style, /drop-shadow\(0 0 24px var\(--opening-faction-color/)

assert.match(style, /\.opening-master-card :deep\(\.l12-card-image\)\{[^}]*width:100%[^}]*height:auto[^}]*aspect-ratio:5\/7/,
  'opening masters must retain a normal face-on card ratio')
assert.match(style, /@keyframes opening-master-sequence\{[\s\S]*rotateY\(calc\(var\(--s\)/, 'Master cards turn into view')
assert.match(style, /\.opening-master-card\.mine\{[^}]*210ms/, 'Stagger entry and landing')
assert.match(style, /68\.2%,100%\{[^}]*var\(--master-target-x\)[^}]*var\(--master-target-y\)[^}]*var\(--master-target-scale\)/)
assert.match(style, /68\.4%,100%\{opacity:0\}/, 'Hand off to the real board')
assert.match(style, /@keyframes opening-dice-enter\{0%,79%\{opacity:0/, 'Dice follow both landings')
assert.ok(.684 * 6230 + 210 < .79 * 6230)
assert.match(style, /\.opening-faceoff\.settled,\.opening-faceoff\.skipped\{visibility:hidden/)
assert.match(style, /@keyframes opening-master-sequence-hold/, 'Slow transfers can hold on both faces')
assert.match(script, /audioPreferences\.sfxEnabled[\s\S]*audioPreferences\.sfxVolume/)
assert.match(script, /onBeforeUnmount\(releaseStem\)/)
assert.match(style, /\.opening-die b\{[^}]*font-size:clamp\(88px,12vw,156px\)/,
  'desktop dice must occupy the central opening composition')
assert.match(style, /\.mulligan-card-row :deep\(\.mulligan-card\.prompt-card-candidate\)\s*\{[^}]*width:var\(--face\)[^}]*height:calc\(var\(--face\) \* 1\.4\)[^}]*border:0[^}]*background:transparent/,
  'mulligan art must use a responsive frameless 5:7 card')
assert.match(style, /\.mulligan-card-row :deep\(\.mulligan-card \.l12-card-image\)\s*\{[^}]*width:100%!important;height:100%!important[^}]*object-fit:contain/,
  'short rows must scale the full card face without cropping it')
assert.match(style, /\.mulligan-card-row :deep\(\.mulligan-card \.prompt-card-candidate__name\),\s*\.mulligan-card-row :deep\(\.mulligan-card \.prompt-card-candidate__meta\),\s*\.mulligan-card-row :deep\(\.mulligan-card \.prompt-card-candidate__state\)\s*\{display:none!important\}/,
  'only the printed face and swap marker should reserve visual space')
assert.match(style, /\.mulligan-card-row :deep\(\.mulligan-card\.selected\)\s*\{[^}]*transform:translateY\(calc\(-1 \* var\(--lift\)\)\)[^}]*outline:2px solid #f4ce79/,
  'selected mulligan cards must lift with a gold outline')
assert.match(style, /\.mulligan-card-row :deep\(\.mulligan-card\.selected\)::before\s*\{[^}]*content:"✓"/,
  'selected cards need a checkmark independent of their color')
assert.match(style, /\.mulligan-stage\s*\{[^}]*--headroom:calc\(var\(--lift\) \+ var\(--check\)[^}]*\}[\s\S]*\.mulligan-card-row\s*\{[^}]*padding:var\(--headroom\) [^;]*var\(--footroom\)[^}]*overflow-x:auto;overflow-y:hidden/,
  'reserve room for the raised check and bottom badge even in a horizontally scrolling hand')
for (const selector of ['.mulligan-stage', '.mobile-safe-overlay .mulligan-stage']) {
  const rules = style.split('\n' + selector + ' {').slice(1).map(block => block.split('}')[0])
  assert.ok(rules.some(block => /--face:clamp\([^;]*cqh[^;]*cqw[^;]*var\(--deal-count\)/.test(block)),
    selector + ' must bound card width by both canvas dimensions and hand size')
}
assert.doesNotMatch(style, /data-l12-rotated="true"[^}]*\.mulligan-card\.prompt-card-candidate\)[^{]*\{[^}]*height:184px!important/,
  'a more specific rotated rule must not override the actual-row height constraint')
assert.doesNotMatch(style, /data-l12-rotated="true"[^}]*\.mulligan-card \.l12-card-image\)[^{]*\{[^}]*height:148px!important/,
  'rotated images must share the same bounded height owner as normal short landscape')
assert.match(style, /@media\(max-width:900px\) and \(max-height:500px\)/,
  'short landscape battle canvases need a bounded opening layout')
assert.match(style, /html\[data-l12-animation="off"\] \.opening-faceoff\)\{display:none\}/)
assert.match(style, /\.opening-faceoff:is\(\.settled,\.skipped\) \*\{animation:none\}/)
assert.doesNotMatch(style, /prefers-reduced-motion/, 'opening CSS cannot override standard/fast with the OS hint')
assert.match(style, /var\(--l12-animation-scale,1\)/,
  'new opening CSS must consume the existing fast/off animation scale')

console.log('Match opening presentation passed: controlled match lifecycle, authoritative dice, motion preferences and independent result.')
