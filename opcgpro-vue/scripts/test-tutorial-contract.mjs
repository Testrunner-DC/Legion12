import assert from 'node:assert/strict'
import crypto from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { execFileSync } from 'node:child_process'
import ts from 'typescript'
import { parse, compileScript } from '@vue/compiler-sfc'
import { createServer } from 'vite'
import { computed, nextTick, reactive, ref, watch } from 'vue'

const front = path.resolve(import.meta.dirname, '..')
const runId = new Date().toISOString().replace(/[:.]/g, '-') + '-' + crypto.randomUUID().slice(0, 8)
const ciRoot = process.env.GITHUB_ACTIONS === 'true' && process.env.RUNNER_TEMP
  ? path.resolve(process.env.RUNNER_TEMP, 'l12-tutorial-contracts') : null
const output = process.env.L12_TUTORIAL_OUTPUT
  || (process.env.L12_ARTIFACT_ROOT && path.join(process.env.L12_ARTIFACT_ROOT, 'tutorial-build-20261018/frontend/contracts-' + runId))
  || (ciRoot && path.join(ciRoot, 'evidence', runId))
const cache = process.env.L12_TUTORIAL_VITE_CACHE
  || (process.env.L12_WORK_CACHE && path.join(process.env.L12_WORK_CACHE, 'tutorial-build-20261018/frontend/contracts-current'))
  || (ciRoot && path.join(ciRoot, 'cache'))
assert.ok(output && cache, 'Initialize L12 generated storage, or select explicit tutorial output and cache roots')
execFileSync(process.env.L12_PWSH || (process.platform === 'win32' ? 'pwsh.exe' : 'pwsh'), ['-NoProfile', '-NonInteractive', '-Command',
  '. $env:L12_INITIALIZER -CacheRoot $env:L12_TUTORIAL_VITE_CACHE | Out-Null; . $env:L12_GUARD; '
    + '@($env:L12_TUTORIAL_OUTPUT,$env:L12_TUTORIAL_VITE_CACHE,$env:TEMP) | ForEach-Object { '
    + '$null=Assert-L12GeneratedPath -Path $_ -Purpose "tutorial focused UI contract" }'], {
  stdio: 'pipe',
  env: { ...process.env,
    L12_TUTORIAL_OUTPUT: output,
    L12_TUTORIAL_VITE_CACHE: cache,
    L12_INITIALIZER: path.join(front, '../ops/windows/Initialize-L12BuildEnvironment.ps1'),
    L12_GUARD: path.join(front, '../ops/windows/L12GeneratedStorage.ps1') },
})
fs.mkdirSync(output, { recursive: true })

const files = {
  types: 'src/l12/types.ts', net: 'src/l12/net.ts', game: 'src/l12/GamePage.vue',
  board: 'src/l12/game/GameBoard.vue', combatMotion: 'src/l12/game/CombatMotionPresentationLayer.vue',
  hub: 'src/l12/site/BattleHubPage.vue', page: 'src/l12/site/TutorialPage.vue',
  overlay: 'src/l12/tutorial/TutorialGuidanceOverlay.vue', progress: 'src/l12/tutorial/tutorialProgress.ts',
  course: 'src/l12/tutorial/tutorialCourse.ts', guide: 'src/l12/tutorial/tutorialGuidance.ts',
  router: 'src/router/index.ts', admin: 'src/l12/site/adminSections.ts', sandbox: 'src/l12/site/SandboxPage.vue',
  preview:'src/l12/site/TutorialPreviewPage.vue', home:'src/l12/site/OfficialHomePage.vue',
  script:'scripts/test-tutorial-contract.mjs', command:'src/l12/tutorial/TutorialCommand.vue', trial:'src/l12/tutorial/TutorialTrial.vue',
  finalChapter: 'src/l12/tutorial/tutorialFinalChapter.ts', finalChapterTests: 'scripts/test-tutorial-final-chapter.mjs',
}
const source = Object.fromEntries(Object.entries(files).map(([key, relative]) =>
  [key, fs.readFileSync(path.join(front, relative), 'utf8')]))
const cases = []
function check(name, work) { work(); cases.push(name); console.log(`PASS ${name}`) }

check('visitor preview is isolated from room commands and course storage, signed-in route stays protected', () => {
  assert.match(source.router, /path: '\/battle\/tutorial'[^\n]+requiresAccount: true/)
  assert.match(source.router, /to.name === 'tutorial'\) return \{ name: 'tutorial-preview'/)
  assert.doesNotMatch(source.preview, /createTutorial|gameAction|tutorialProgress|localStorage|sessionStorage|l12\/net/)
  assert.doesNotMatch(source.home, /home-practice|from=home|practiceStrip/)
  assert.match(source.page, /roomBusy.value \|\| matchmakingBusy.value\s*\|\| !createTutorial/)
})
check('one five-act entry resumes the exact next scene without an introduction gate', () => {
  assert.match(source.page, /startPracticeScene\(scene\)/)
  assert.match(source.page, /tutorialSceneSequence\[progress.value.done\]/)
  assert.doesNotMatch(source.page, /markGuidedIntroductionRead|introductionOpen|finaleReviewed/)
  assert.match(source.page, /五幕已完成/)
})
check('requests for help only change the current level, never submit game commands', () => {
  assert.match(source.command, /level = \(level \+ 1\) % 3/)
  assert.doesNotMatch(source.command, /sendCommand|emit\(|\.\/net|localStorage/)
  assert.match(source.command, /props\.tutorial\.stepId[\s\S]*command-decide/)
})
check('guide stays on the real board with non-intercepting focus', () => {
  const template = parse(source.overlay, { filename: files.overlay }).descriptor.template.content
  assert.doesNotMatch(template, /\{\{\s*tutorial\.(?:lessonId|stepId)|服务器权威|不会通关|判定说明/)
  assert.doesNotMatch(template, /tutorial-help|tutorial-cause-and-result|为什么|会发生什么/)
  assert.doesNotMatch(template, /tutorial-result-line/)
  assert.match(source.overlay, /pointer-events:\s*none/)
  assert.match(source.overlay, /44px/)
  assert.match(source.overlay, /<BattleOverlayPortal force>/, 'Teaching must share the prompt teleport host even on desktop')
  assert.match(source.overlay, /continueMainline/)
  assert.match(source.game, /@continue-mainline="continueTutorialMainline"/)
  assert.match(source.overlay, /acceptedHandoffIdentity/)
  assert.doesNotMatch(source.overlay, /completedHandoffKey|presentationInFlight/)
  assert.match(source.overlay, /props\.tutorial\.stepId !== 'completed'/)
  assert.match(source.overlay, /props\.connected/)
  assert.ok(source.game.includes(`:connected="l12State.status === 'online' && (tutorial.lessonId !== 'response' || l12State.recoveryPhase === 'snapshot-acknowledged')"`))
  assert.match(source.game, /:busy="Boolean\(tutorialTransition \|\| l12State\.pendingAction\)" :presentation-busy="tutorialPresentationBusy"/)
  assert.match(source.game, /:key="game\.matchId"[\s\S]*@presentation-change="battlePresentationListener"/)
  assert.doesNotMatch(template, /tutorial\.status === 'completed'[\s\S]{0,220}<button[^>]*tutorial-primary/)
  assert.match(source.page + source.overlay, /下一步/)
})
check('live presentation busy is exposed without changing replay speed gating', () => {
  assert.match(source.board, /presentationChange: \[busy: boolean\]/)
  assert.match(source.board, /const cardPresentationBusy = computed/)
  assert.match(source.board, /watch\(cardPresentationBusy, busy => emit\('presentationChange', busy\)/)
  assert.match(source.board, /const replayCardPresentationBusy = computed\(\(\) => Boolean\(props\.replayPlaybackSpeed && \(/)
  assert.match(source.combatMotion, /emit\('presentationChange', Boolean\(preparationCount \|\| animations\.size\)\)/)
  assert.match(source.combatMotion, /emit\('busyChange', Boolean\(props\.playbackSpeed && \(preparationCount \|\| animations\.size\)\)\)/)
})
check('tutorial entry stays independent while personal sandbox requires a valid account', () => {
  assert.ok(source.router.includes("path: '/battle/tutorial'"))
  assert.match(source.router, /path: '\/battle\/tutorial'[\s\S]{0,180}BattleHubPage\.vue'[\s\S]{0,120}props: \{ initialTab: 'tutorial' \}/)
  assert.doesNotMatch(source.router, /path: '\/battle\/tutorial'[\s\S]{0,180}TutorialPage\.vue'/)
  assert.match(source.hub, /initialTab\?: 'match' \| 'friendly' \| 'tutorial'/)
  assert.match(source.hub, /watch\(\(\) => props\.initialTab, next => \{ tab\.value = next \}, \{ immediate: true \}\)/)
  assert.match(source.router, /path: '\/sandbox'[\s\S]{0,180}SandboxPage\.vue'[\s\S]{0,120}requiresAccount: true/)
  assert.match(source.router, /path: '\/admin\/operations\/sandbox'[\s\S]{0,180}redirect: to => \(\{ path: '\/sandbox', query: to\.query, hash: to\.hash \}\)/)
  assert.doesNotMatch(source.admin, /id: 'sandbox'/)
  assert.match(source.sandbox, /authState\.verified && !!platformState\.token && !!platformState\.account\?\.id/)
  assert.match(source.sandbox, /!platformState\.account\.mustChangePassword && !platformState\.account\.mustChangeUsername/)
  assert.doesNotMatch(source.sandbox, /hasPermission\('admin\.operations\.write'\)/)
})
check('wire request is exact and has no client fixture authority', () => {
  assert.match(source.net, /pendingActionEnvelope = \{ type: 'createTutorial', lessonId, requestId \}/)
  const fn = source.net.slice(source.net.indexOf('export function createTutorial('), source.net.indexOf('export const joinRoom'))
  assert.doesNotMatch(fn, /deck|actor|seed|checkpoint|gm|setTimeout/)
  assert.match(fn, /l12State\.matchmaking\?\.queued/)
})
check('all tutorial and sandbox wire failures enter the real pending-action consumer', () => {
  for (const type of ['tutorialRejected', 'tutorialUnavailable', 'tutorialRequestExpired', 'tutorialRestartRequired', 'sandboxForbidden'])
    assert.ok(source.net.includes(`message.type === '${type}'`) || source.net.includes(`message.type === '${type}'`))
})
check('tutorial capability conflicts fail closed without enabling GM or referee controls', () => {
  assert.match(source.net, /tutorialCapabilityConflict = Boolean\(projectedTutorial && \(l12State\.gmEnabled \|\| l12State\.spectating\)\)/)
  assert.match(source.net, /if \(tutorialCapabilityConflict\) \{\s*l12State\.gmEnabled = false\s*l12State\.refereeControlsEnabled = false/)
})
check('completion is bound to authoritative completed tutorial identity only', () => {
  assert.ok(source.page.includes('l12State.accountId === accountId.value'))
  assert.ok(source.page.includes('l12State.accountId === expectedAccountId'))
  assert.match(source.game, /current\?\.status !== 'completed'/)
  assert.match(source.game, /platformState\.account\?\.id === current\.accountId/)
  assert.match(source.game, /l12State\.connectionGeneration === current\.connectionGeneration/)
  assert.doesNotMatch(source.game, /recordTutorialCompletion\(/)
  assert.match(source.game, /recordGuidedSceneReview/)
  assert.match(source.game, /tutorialHandoffDecision/)
  assert.match(source.game, /acceptedTutorialHandoffIdentity/)
  assert.match(source.game, /@play="beginTutorialHandoff"/)
  assert.match(source.game, /acceptedTutorialHandoffIdentity\.value = identity/)
  assert.match(source.overlay, /props\.tutorial\.accountId[\s\S]*props\.tutorial\.sessionId[\s\S]*props\.tutorial\.connectionGeneration/)
  assert.match(source.overlay, /props\.tutorial\.roomCode[\s\S]*props\.tutorial\.matchId[\s\S]*props\.tutorial\.lessonId/)
  assert.match(source.game, /tutorialRoom \? '\/battle\/tutorial'/)
  assert.match(source.game, /sandboxRoom \? '\/sandbox'/)
  assert.match(source.page, /v-if="l12State\.notice"[^>]*role="alert"/)
  assert.match(source.hub, /v-if="l12State\.notice && tab !== 'tutorial'"[^>]*class="battle-notice"/)
  assert.match(source.page, /guidedTutorialPersistenceState/)
  assert.match(source.page, /retryGuidedTutorialProgress/)
  assert.match(source.page, /matchmakingBusy \|\| roomBusy[\s\S]*请先退出匹配或当前房间/)
})
check('new SFC script blocks compile independently', () => {
  for (const name of ['page','overlay','trial','command','preview']) {
    const descriptor = parse(source[name], { filename: files[name] }).descriptor
    assert.ok(compileScript(descriptor, { id: `tutorial-${name}` }).content)
  }
})

const progressCompiled = ts.transpileModule(source.progress, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 }, reportDiagnostics: true,
})
assert.deepEqual((progressCompiled.diagnostics || []).filter(item => item.category === ts.DiagnosticCategory.Error), [])
const progress = await import('data:text/javascript;base64,' + Buffer.from(progressCompiled.outputText).toString('base64'))
class MemoryStorage {
  values = new Map()
  writes = 0
  getItem(key) { return this.values.get(key) ?? null }
  setItem(key, value) { this.writes++; this.values.set(key, String(value)) }
  removeItem(key) { this.values.delete(key) }
}
const projection = (overrides = {}) => ({ lessonId: 'deploy', version: 1, stepId: 'completed', status: 'completed',
  accountId: 'account-a', sessionId: 'session-a1', connectionGeneration: 11,
  roomCode: 'TUTOR1', matchId: 'match-a1', ...overrides })
const binding = (overrides = {}) => ({ accountId: 'account-a', sessionId: 'session-a1',
  connectionGeneration: 11, matchId: 'match-a1', ...overrides })

// Execute the exact setup functions/expressions with bounded dependencies, not
// a second implementation of handoff. DOM rendering is covered separately.
function setupNodes(sfc) {
  const setup = parse(sfc).descriptor.scriptSetup.content
  return ts.createSourceFile('setup.ts', setup, ts.ScriptTarget.Latest, true, ts.ScriptKind.TS)
}
const course = await import('data:text/javascript;base64,' + Buffer.from(ts.transpileModule(source.course, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText).toString('base64'))
check('trial format is separate from the order and the last act has no successor', () => {
  for (const [i,id] of progress.tutorialSceneSequence.entries()) {
    assert.equal(course.isTutorialTrial(id),['breach','ambush','last-stand'].includes(id))
    assert.equal(progress.nextTutorialScene(id),progress.tutorialSceneSequence[i+1] ?? null)
  }
})
function actualFunctions(sfc, names, dependencies) {
  const tree = setupNodes(sfc)
  const selected = names.map(name => {
    const node = tree.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === name)
    assert(node, `Actual setup function missing: ${name}`)
    return node.getText(tree)
  }).join('\n')
  const js = ts.transpileModule(selected, { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  return Function(...Object.keys(dependencies), `${js}\nreturn {${names.join(',')}}`)(...Object.values(dependencies))
}
function actualInitializer(sfc, name, dependencies) {
  const tree = setupNodes(sfc)
  const declaration = tree.statements.filter(ts.isVariableStatement)
    .flatMap(item => [...item.declarationList.declarations]).find(item => item.name.getText(tree) === name)
  assert(declaration?.initializer, `Actual setup initializer missing: ${name}`)
  const js = ts.transpileModule(`const result = ${declaration.initializer.getText(tree)}`, {
    compilerOptions: { target: ts.ScriptTarget.ES2022 },
  }).outputText
  return Function(...Object.keys(dependencies), `${js}\nreturn result`)(...Object.values(dependencies))
}
check('tutorial dismissal is per account, survives progress writes and tolerates denied storage', () => {
  const storage = new MemoryStorage()
  const owner = 'exit-a', key = progress.guidedTutorialStorageKey(owner)
  storage.setItem(key, JSON.stringify({version:3,done:1}))
  progress.setTutorialDismissed(owner, true, storage)
  assert.equal(progress.tutorialDismissed(owner, storage), true)
  assert.equal(progress.tutorialDismissed('exit-b', storage), false)
  assert.equal(progress.loadGuidedTutorialProgress(owner, storage).done, 1)
  assert.equal(progress.recordGuidedSceneReview(projection({accountId:owner}),binding({accountId:owner}),storage), true)
  assert.equal(progress.tutorialDismissed(owner, storage), true)
  progress.setTutorialDismissed(owner, false, storage)
  assert.equal(progress.tutorialDismissed(owner, storage), false)
  assert.deepEqual([...storage.values.keys()], [key])
  assert.equal(progress.loadGuidedTutorialProgress(owner, storage).done, 2)
  const fail = () => { throw Error('denied') }
  const denied = { getItem:fail, setItem:fail, removeItem:fail }
  progress.setTutorialDismissed(owner, true, denied)
  assert.equal(progress.tutorialDismissed(owner, denied), true)
  progress.setTutorialDismissed(owner, false, denied)
  assert.equal(progress.tutorialDismissed(owner, denied), false)
  assert.equal(progress.loadGuidedTutorialProgress(owner, storage).done, 2)
})

// Await every launch before exercising the request-bound callback.
{
  const owner = 'exit-launch', session = 'tutorial-session'
  const storage = new MemoryStorage()
  const setTutorialDismissed = (id, value) => progress.setTutorialDismissed(id, value, storage)
  const state = () => progress.tutorialDismissed(owner, storage)
  const current = projection({accountId:owner,sessionId:session,status:'active',stepId:'start'})
  for (const [launch, resume, overrides, restores] of [
    [null, true, {accountId:'other'}, false], [null, true, {sessionId:'new-session'}, false],
    [null, true, {connectionGeneration:12}, false], [null, true, {lessonId:'move'}, false],
    [null, true, {roomCode:''}, false], [null, true, {status:'completed'}, false],
    [null, true, {solo:{}}, false], [{origin:'solo'}, true, {}, false],
    [{origin:'rules'}, true, {}, false], [null, false, {}, false], [null,true,{},true],
  ]) {
    setTutorialDismissed(owner, true)
    let created, calls = 0
    const page = actualFunctions(source.page, ['startPracticeScene'], {
      accountId:ref(owner), practice:ref(launch), resume:ref(resume), identityEpoch:1, starting:ref(null),
      platformState:{account:{id:owner},token:'test'}, l12State:{connectionGeneration:11,sessionId:session},
      actionBusy:ref(false), locked:ref(false), recovering:ref(false), available:ref(true),
      roomBusy:ref(false), matchmakingBusy:ref(false), ensureConnected:async()=>true, challengeId:()=>undefined,
      practiceCreated:()=>()=>{ calls++ }, setTutorialDismissed,
      createTutorial:(_, accept)=>{ created=accept; return 'pending' },
    })
    await page.startPracticeScene('deploy')
    assert.equal(state(), true, 'submitting a request must not restore reminders')
    created({...current,...overrides})
    assert.equal(calls,1)
    assert.equal(state(), !restores)
  }
  cases.push('manual resume alone clears dismissal after matching active server confirmation')
}

check('ordinary tutorial return and practice stay separate from a deliberate course exit', () => {
  assert.ok(source.game.includes("@exit-tutorial=\"exitTutorialMainline('quit')\""))
  for (const [action, practice, expected] of [['return', null, false], ['quit', {}, false], ['quit', null, true]]) {
    const tutorialTransition = ref(null)
    const owner = 'quit-test'
    let leaves = 0
    const page = actualFunctions(source.game, ['exitTutorialMainline','beginTutorialHandoff'], {
      tutorial:ref(projection({accountId:owner})), tutorialTransition, campaign:ref(true), practice:ref(practice),
      l12State:{status:'online',tutorialAvailable:true,pendingAction:false},platformState:{token:'test'},
      tutorialTransitionTimer:null, tutorialTransitionSlow:ref(false),setTimeout:()=>1,leaveRoom:()=>{leaves++},
    })
    page.exitTutorialMainline(action)
    assert.equal(leaves,1)
    assert.equal(tutorialTransition.value.quitCourse,expected)
    assert.equal(tutorialTransition.value.binding.accountId,owner)
  }
})

check('actual match-bound presentation listener preserves tutorial busy without accepting stale matches', async () => {
  const l12State = reactive({ game: { matchId: 'tutorial-a', phase: 'Main' } })
  const game = computed(() => l12State.game)
  const tutorialMatchId = ref('tutorial-a')
  const tutorial = computed(() => game.value.matchId === tutorialMatchId.value ? { matchId: tutorialMatchId.value } : null)
  const tutorialPresentationBusy = ref(false), gameOverMinimized = ref(false)
  const actual = actualFunctions(source.game, ['createGameOverPresentationHandoff'], {
    computed, game, gameOverMinimized, nextTick, ref, tutorial, tutorialPresentationBusy, watch,
  }).createGameOverPresentationHandoff()
  const firstHandler = actual.presentationListener.value
  firstHandler(true)
  assert.equal(tutorialPresentationBusy.value, true)
  firstHandler(false)
  assert.equal(tutorialPresentationBusy.value, false)

  l12State.game = { matchId: 'tutorial-b', phase: 'Main' }
  tutorialMatchId.value = 'tutorial-b'
  await nextTick()
  const secondHandler = actual.presentationListener.value
  assert.notEqual(secondHandler, firstHandler)
  firstHandler(true)
  assert.equal(tutorialPresentationBusy.value, false, 'old board callback cannot mark the current tutorial busy')
  secondHandler(true)
  assert.equal(tutorialPresentationBusy.value, true, 'current tutorial still consumes the real board busy signal')
  secondHandler(false)
  assert.equal(tutorialPresentationBusy.value, false)
})
check('actual wire parser accepts only the named public response recipe and bounded focus', () => {
  const parser = actualFunctions(`<script setup lang="ts">${source.net}</script>`, ['tutorialProjection'], {
    tutorialLessonIds: new Set(['deploy', 'move', 'combat', 'response']),
  }).tutorialProjection
  const value = { lessonId: 'response', version: 2, recipeId: 'public-response-v1',
    stepId: 'response-artifact', status: 'active', focus: { artifactInstanceId: 'artifact',
      counterInstanceId: 'counter', costCardInstanceId: null, legionInstanceId: null } }
  assert.deepEqual(parser(value), value)
  for (const extra of [{ recipeId: 'other' }, { version: 3 }, { lessonId: 'combat' }, { focus: null },
    { focus: {} }, { focus: { ...value.focus, legionInstanceId: true } },
    { focus: { ...value.focus, legionInstanceId: ' ' } },
    { focus: { ...value.focus, legionInstanceId: 'a'.repeat(129) } }]) assert.equal(parser({ ...value, ...extra }), null)
  assert.equal(parser({ lessonId: 'deploy', version: 1, stepId: 'deploy', status: 'active' }).version, 1)
  assert.equal(parser({ ...value, version: 1 }).version, 1, 'Legacy wire identity is retained but not promoted to the new recipe')
})
check('actual board busy includes preparation without mounted animations and preserves legacy replay projection', () => {
  const inputs = { computed, props: reactive({ replayPlaybackSpeed: null }), hiddenRevealCard: ref(null),
    publicReveal: ref(null), diceReveal: ref(null), dicePresentationPending: ref(false),
    replayZonePresentationBusy: ref(false), replaySequencePresentationBusy: ref(false),
    replayCombatPresentationBusy: ref(false), combatPresentationBusy: ref(false) }
  const live = actualInitializer(source.board, 'cardPresentationBusy', inputs)
  const replay = actualInitializer(source.board, 'replayCardPresentationBusy', inputs)
  assert.equal(live.value, false)
  inputs.replayZonePresentationBusy.value = true
  assert.equal(live.value, true, 'preparing zone images must block before any animation DOM exists')
  assert.equal(replay.value, false, 'live teaching must not enable the replay clock')
  inputs.replayZonePresentationBusy.value = false
  inputs.replaySequencePresentationBusy.value = true
  assert.equal(live.value, true, 'a reserved sequence blocks handoff')
  inputs.replaySequencePresentationBusy.value = false
  inputs.combatPresentationBusy.value = true
  assert.equal(live.value, true)
  inputs.combatPresentationBusy.value = false
  inputs.dicePresentationPending.value = true
  inputs.props.replayPlaybackSpeed = 1
  assert.equal(live.value, true)
  assert.equal(replay.value, false, 'the new signal must not add dice to the legacy replay barrier')
})
check('actual combat notifier reports preparation for live teaching and replay barriers', () => {
  const props = { playbackSpeed: null }, animations = new Set(), events = []
  const run = preparationCount => actualFunctions(source.combatMotion, ['notifyBusy'], {
    props, animations, preparationCount, emit: (name, busy) => events.push([name, busy]),
  }).notifyBusy()
  run(1)
  assert.deepEqual(events.splice(0), [['busyChange', false], ['presentationChange', true]])
  props.playbackSpeed = 2
  run(1)
  assert.deepEqual(events.splice(0), [['busyChange', true], ['presentationChange', true]],
    'replay busy must include a preparation-only combat reservation before animation DOM exists')
  animations.add('synthetic-animation'); props.playbackSpeed = 2; run(0)
  assert.deepEqual(events.splice(0), [['busyChange', true], ['presentationChange', true]])
  animations.clear(); run(0)
  assert.deepEqual(events, [['busyChange', false], ['presentationChange', false]])
})
check('parent retries rejected completion and acknowledges duplicates without forcing exit', () => {
  const current = projection(), tutorial = ref(current), tutorialTransition = ref(null)
  const tutorialPresentationBusy = ref(true), acceptedTutorialHandoffIdentity = ref('')
  const l12State = { pendingAction: false, status: 'online', sessionId: current.sessionId,
    connectionGeneration: current.connectionGeneration, notice: '' }
  let readable = false, leaves = 0, writes = 0
  const lateralMove=ref(false)
  const practice = ref(null)
  const parent = actualFunctions(source.game, ['beginTutorialHandoff', 'tutorialCompletionIdentity', 'continueTutorialMainline'], {
    tutorial, tutorialTransition, tutorialPresentationBusy, acceptedTutorialHandoffIdentity, l12State,
    platformState: { account: { id: current.accountId }, token: 'synthetic' },
    game: ref({ matchId: current.matchId }), tutorialProgressUnsaved: ref(false), tutorialProgressRetryIdentity: ref(''),
    recordGuidedSceneReview: () => { writes++; return readable },
    loadGuidedTutorialProgress: () => ({ done: readable ? 2 : 0 }),
    guidedTutorialPersistenceState: () => ({ unsaved: false }), lateralMove, practice, campaign:ref(true),
    tutorialSceneSequence:progress.tutorialSceneSequence,
    tutorialTransitionTimer: null, tutorialTransitionSlow: ref(false), setTimeout: () => 1,
    leaveRoom: () => { leaves++; l12State.pendingAction = true },
  })
  const key = parent.tutorialCompletionIdentity(current)
  parent.continueTutorialMainline()
  assert.equal(writes,0)
  tutorialPresentationBusy.value=false
  lateralMove.value=true
  parent.continueTutorialMainline()
  assert.equal(writes,0)
  lateralMove.value=false
  practice.value={ lesson: current.lessonId }
  parent.continueTutorialMainline()
  assert.equal(writes,0, 'an isolated practice must not advance the course')
  practice.value=null
  parent.continueTutorialMainline()
  assert.equal(acceptedTutorialHandoffIdentity.value,'')
  readable=true
  parent.continueTutorialMainline()
  parent.continueTutorialMainline()
  assert.equal(writes,2)
  assert.equal(acceptedTutorialHandoffIdentity.value,key)
  assert.equal(leaves,0)
  assert.equal(parent.beginTutorialHandoff('move'),true)
  assert.equal(parent.beginTutorialHandoff('move'),false)
  assert.equal(leaves,1)
  assert.equal(tutorialTransition.value.binding.matchId,current.matchId)
})
check('reading and completion use separate real consumers while presentation release is watched', () => {
  const dialogueIndex = ref(0), dialogueDone = ref(false), instructionBlocked = ref(true)
  const child = actualFunctions(source.overlay, ['advanceDialogue'], { dialogueIndex, dialogueDone, instructionBlocked,
    props: { tutorial: { lessonId: 'deploy' } }, finaleIntroduced: ref(false) })
  child.advanceDialogue(); assert.equal(dialogueIndex.value, 0)
  instructionBlocked.value = false
  child.advanceDialogue(); assert.equal(dialogueIndex.value, 1)
  dialogueDone.value = true
  child.advanceDialogue(); assert.equal(dialogueIndex.value, 1)
  assert.match(source.overlay, /watch\(\(\) => \[completedIdentity\.value[\s\S]*?props\.presentationBusy[\s\S]*?\] as const, queueRefresh/)
  assert.match(source.game, /:busy="Boolean\(tutorialTransition \|\| l12State\.pendingAction\)" :presentation-busy="tutorialPresentationBusy"/)
})
check('front row, not the old move result flag, controls progression', () => {
  const tutorial=ref(projection({lessonId:'move'})), field=[[null],[{cardId:'ST01-05'}]]
  const game=ref({you:0,players:[{field}]})
  const wrong=actualInitializer(source.game,'lateralMove',{computed,tutorial,campaignResult:ref(true),game})
  assert.equal(wrong.value,true)
  game.value.players[0].field.reverse()
  assert.equal(wrong.value,false)
  assert.match(source.game,/tutorial.value !== current[\s\S]*gameOverPresentationReady.value/)
})
check('completed response without a card anchor uses the visible own master instead of deadlocking', () => {
  const selections = [], element = new (class VisibleMaster {})()
  const result = actualFunctions(source.overlay, ['completedResultVisible'], {
    props: { tutorial: { lessonId: 'response' } },
    document: { querySelectorAll: selector => { selections.push(selector); return [element] } },
    HTMLElement: element.constructor, visibleGuide: ref({ anchor: null }),
    facts: ref({ self: { playerIndex: 1 } }), visibleViewport: () => ({ width: 844, height: 390 }),
    tutorialPlayerSelector: index => `[data-tutorial-player-index="${index}"]`, visibleElement: () => true,
  })
  assert.equal(result.completedResultVisible(), true)
  assert.deepEqual(selections, ['[data-tutorial-player-index="1"] [data-tutorial-anchor="master"]'])
})
check('actual action copy names the current practice card instead of a stale recipe card', () => {
  for (const name of ['食铁兽', '西施']) {
    const guide = actualFunctions(source.overlay, ['deployOrMoveGuide'], {
      facts: ref({ practiceInstanceId: 'synthetic-practice', practiceCard: { name }, resourcePrompt: null }),
      practiceHandSelector: () => '[data-synthetic-hand]', practiceSlotSelector: () => '[data-synthetic-slot]',
      domState: ref({ selectedPractice: false, availableSlots: false }),
    })
    for (const kind of ['deploy', 'move']) {
      const result = guide.deployOrMoveGuide(kind)
      assert(result.body.includes(name)); assert.equal(result.anchor.label, name)
      if (name === '食铁兽') assert(!result.body.includes('西施'))
    }
  }
})
check('successful owned chapter retirement clears only its normal closure copy, never an unexpected error', () => {
  const l12State = { notice: '房间已关闭' }
  const actual = actualFunctions(source.game, ['clearExpectedTutorialExitNotice'], { l12State })
  actual.clearExpectedTutorialExitNotice()
  assert.equal(l12State.notice, '')
  l12State.notice = '已离开结算并返回大厅'; actual.clearExpectedTutorialExitNotice()
  assert.equal(l12State.notice, '')
  for (const message of ['下一段练习未能建立', '账号或连接已变化', '未知错误', '']) {
    l12State.notice = message; actual.clearExpectedTutorialExitNotice(); assert.equal(l12State.notice, message)
  }
  assert.match(source.game, /if \(decision !== 'ready'\) return\s+if \(!transition.target\) \{\s+clearExpectedTutorialExitNotice\(\)\s+clearTutorialTransition\(\)\s+if \(transition\.quitCourse\) returnFromCourse\(transition\.binding\.accountId\)/)
})
check('cold read denial cannot falsely skip a scene, then retry can certify it', () => {
  const accountId='cold-handoff', storage=new MemoryStorage()
  const submit=(lessonId,store)=>progress.recordGuidedSceneReview(projection({accountId,lessonId}),binding({accountId}),store)
  storage.setItem(progress.guidedTutorialStorageKey(accountId),JSON.stringify({version:3,done:1}))
  assert.equal(submit('deploy',{getItem(){throw Error('denied')},setItem(){storage.writes++}}),false)
  assert.equal(storage.writes,1)
  assert.equal(submit('deploy',storage),true)
  assert.equal(submit('deploy',storage),true)
  assert.equal(storage.writes,2)
})
check('actual teaching-page retry preserves unsaved learning across roomLeft and stays account-local', () => {
  const owner = 'page-unsaved', other = 'page-other', storage = new MemoryStorage()
  const blocked = { getItem: key => storage.getItem(key), setItem() { throw new Error('synthetic quota') } }
  assert.equal(progress.recordGuidedSceneReview(projection({accountId:owner,lessonId:'breach'}),binding({accountId:owner}),blocked),false)
  assert.equal(progress.recordGuidedSceneReview(projection({ accountId: owner }), binding({ accountId: owner }), blocked), false)
  // roomLeft may clear transport notices; persistence state belongs to the account, not that notice.
  assert.equal(progress.guidedTutorialPersistenceState(owner, storage).unsaved, true)
  const accountId = ref(other), unsaved = ref(true), pageProgress = ref(null)
  const page = actualFunctions(source.page, ['retryProgressSave'], { accountId, unsaved, progress: pageProgress,
    retryGuidedTutorialProgress: id => progress.retryGuidedTutorialProgress(id, storage),
    guidedTutorialPersistenceState: id => progress.guidedTutorialPersistenceState(id, storage),
    loadGuidedTutorialProgress: id => progress.loadGuidedTutorialProgress(id, storage),
  })
  page.retryProgressSave()
  assert.equal(storage.getItem(progress.guidedTutorialStorageKey(owner)), null)
  accountId.value = owner; page.retryProgressSave()
  assert.equal(unsaved.value, false)
  assert.equal(pageProgress.value.done,2)
  const writes = storage.writes; page.retryProgressSave(); assert.equal(storage.writes, writes)
})

check('active, wrong-version, wrong-match and wrong-identity states never record completion', () => {
  const storage = new MemoryStorage()
  assert.equal(progress.recordTutorialCompletion(projection({ status: 'active' }), binding(), storage), false)
  assert.equal(progress.recordTutorialCompletion(projection({ version: 2 }), binding(), storage), false)
  assert.equal(progress.recordTutorialCompletion(projection(), binding({ matchId: 'other' }), storage), false)
  assert.equal(progress.recordTutorialCompletion(projection(), binding({ sessionId: 'other' }), storage), false)
  assert.equal(progress.recordTutorialCompletion(projection(), binding({ connectionGeneration: 12 }), storage), false)
  assert.equal(storage.writes, 0)
})
check('completed lessons persist per account and exact match only', () => {
  const storage = new MemoryStorage()
  assert.equal(progress.recordTutorialCompletion(projection(), binding(), storage, '2026-10-18T00:00:00Z'), true)
  assert.equal(progress.recordTutorialCompletion(projection(), binding(), storage, '2026-10-18T00:00:01Z'), true)
  assert.deepEqual(progress.loadTutorialProgress('account-a', storage), ['deploy'])
  assert.deepEqual(progress.loadTutorialProgress('account-b', storage), [])
  assert.equal(storage.writes, 1)
})
check('unreadable, unwritable, and blocked browser storage never throws or claims completion', () => {
  const unreadable = { getItem() { throw new Error('synthetic read denial') }, setItem() { assert.fail('must not overwrite unreadable progress') } }
  const unwritable = { getItem() { return null }, setItem() { throw new Error('synthetic quota') } }
  assert.deepEqual(progress.loadTutorialProgress('account-a', unreadable), [])
  assert.equal(progress.recordTutorialCompletion(projection(), binding(), unreadable), false)
  assert.equal(progress.recordTutorialCompletion(projection(), binding(), unwritable), false)
  Object.defineProperty(globalThis, 'window', { configurable: true, get() { throw new Error('synthetic security denial') } })
  assert.deepEqual(progress.loadTutorialProgress('account-a'), [])
  assert.equal(progress.recordTutorialCompletion(projection(), binding()), false)
})
check('account ABA cannot apply an old completion and a fresh A binding can persist', () => {
  const storage = new MemoryStorage()
  assert.equal(progress.recordTutorialCompletion(projection(), binding({ accountId: 'account-b' }), storage), false)
  assert.equal(progress.recordTutorialCompletion(projection(), binding({ sessionId: 'session-a2', connectionGeneration: 12 }), storage), false)
  const fresh = projection({ sessionId: 'session-a3', connectionGeneration: 13, matchId: 'match-a3', lessonId: 'move' })
  assert.equal(progress.recordTutorialCompletion(fresh, binding({ sessionId: 'session-a3', connectionGeneration: 13, matchId: 'match-a3' }), storage), true)
  assert.deepEqual(progress.loadTutorialProgress('account-a', storage), ['move'])
})

check('legacy action completions cannot promote the new conversation-led chapter', () => {
  const storage = new MemoryStorage()
  progress.recordTutorialCompletion(projection({ accountId: 'legacy-account' }), binding({ accountId: 'legacy-account' }), storage)
  assert.deepEqual(progress.loadGuidedTutorialProgress('legacy-account',storage),{version:3,done:0})
  assert.equal(progress.recordGuidedSceneReview(projection({ accountId: 'legacy-account' }), binding({ accountId: 'legacy-account' }), storage), false)
})
check('five acts require exact ordered scenes and repeated results cost no writes', () => {
  const storage=new MemoryStorage(), accountId='ordered'
  for (const [i,lessonId] of progress.tutorialSceneSequence.entries()) {
    const state=projection({accountId,lessonId,...(lessonId==='response'?{version:2,recipeId:'public-response-v1'}:{})})
    for (const invalid of [{status:'active'},{stepId:'retry'},{sessionId:'stale'},{roomCode:''}])
      assert.equal(progress.recordGuidedSceneReview({...state,...invalid},binding({accountId}),storage),false)
    for (let n=0;n<2;n++) assert.equal(progress.recordGuidedSceneReview(state,binding({accountId}),storage),true)
    assert.equal(storage.writes,i+1)
    assert.equal(progress.loadGuidedTutorialProgress(accountId,storage).done,i+1)
  }
})
check('malformed, retired and out of bounds records cannot certify graduation', () => {
  const storage=new MemoryStorage(),accountId='malformed'
  for(const value of [{version:2,done:7},...[null,'7',true,-1,8,2.5].map(done=>({version:3,done}))]){
    storage.setItem(progress.guidedTutorialStorageKey(accountId),JSON.stringify(value))
    const result=progress.loadGuidedTutorialProgress(accountId,storage)
    assert.equal(result.done,0)
    result.done=7
    assert.equal(progress.loadGuidedTutorialProgress(accountId,storage).done,0)
  }
})
check('new practice waits for actual roomLeft and fences account, token, generation and unrelated rooms', () => {
  const expected = { accountId: 'a', token: 'token-a', sessionId: 's', connectionGeneration: 9, roomCode: 'old-room', matchId: 'old-match' }
  const cleared = { accountId: 'a', token: 'token-a', connectedAccountId: 'a', sessionId: 's', connectionGeneration: 9,
    online: true, available: true, roomCode: null, matchId: null, leaving: false, pending: false }
  assert.equal(course.tutorialHandoffDecision(expected, cleared), 'ready')
  for (const extra of [{ roomCode: 'old-room' }, { matchId: 'old-match' }, { leaving: true }, { pending: true }])
    assert.equal(course.tutorialHandoffDecision(expected, { ...cleared, ...extra }), 'waiting')
  for (const extra of [{ accountId: 'b' }, { connectedAccountId: 'b' }, { token: 'new-token' }, { sessionId: 'other' },
    { connectionGeneration: 10 }, { online: false }, { available: false }, { roomCode: 'unrelated' }, { matchId: 'unrelated' }])
    assert.equal(course.tutorialHandoffDecision(expected, { ...cleared, ...extra }), 'cancelled')
})
check('every act illustration belongs to the frozen public decks', () => {
  const snapshot = JSON.parse(fs.readFileSync(path.join(front, '../服务端WebSocket/TwelveLegions/Data/tutorial-decks.v1.json'), 'utf8'))
  const available = new Set(snapshot.decks.flatMap(deck => [deck.masterId, ...deck.cardIds, ...deck.moraleIds, ...deck.specialIds]))
  for (const ch of course.tutorialChapters) assert(available.has(ch.card),ch.card)
})

class BrowserStorage extends MemoryStorage {
  removeItem(key) { this.values.delete(key) }
  clear() { this.values.clear() }
}
class FakeWebSocket {
  static CONNECTING = 0; static OPEN = 1; static CLOSING = 2; static CLOSED = 3; static instances = []
  readyState = FakeWebSocket.CONNECTING; sent = []; onopen = null; onmessage = null; onerror = null; onclose = null
  constructor(url) {
    this.url = url
    Object.defineProperty(this, '__v_skip', { value: true })
    FakeWebSocket.instances.push(this)
  }
  open() { this.readyState = FakeWebSocket.OPEN; this.onopen?.({}) }
  receive(payload) { this.onmessage?.({ data: JSON.stringify(payload) }) }
  send(payload) { this.sent.push(String(payload)) }
  close(code = 1000, reason = '') { this.readyState = FakeWebSocket.CLOSED; this.onclose?.({ code, reason }) }
}
const browserStorage = new BrowserStorage()
browserStorage.setItem('l12-auth-token', 'tutorial-focused-token')
globalThis.localStorage = browserStorage
globalThis.location = { protocol: 'https:', host: 'legion-12.com', hostname: 'legion-12.com' }
Object.defineProperty(globalThis, 'window', { configurable: true, writable: true, value:
  { localStorage: browserStorage, setTimeout, clearTimeout, setInterval, clearInterval,
    addEventListener() {}, removeEventListener() {}, dispatchEvent() {} } })
globalThis.CustomEvent = class { constructor(type, options) { this.type = type; this.detail = options?.detail } }
globalThis.WebSocket = FakeWebSocket

console.log('INFO loading actual net consumer through focused Vite SSR')
const vite = await createServer({ root: front, cacheDir: cache, configFile: false, appType: 'custom',
  logLevel: 'silent', server: { middlewareMode: true }, optimizeDeps: { noDiscovery: true } })
try {
  console.log('INFO focused Vite SSR ready')
  const net = await vite.ssrLoadModule('/src/l12/net.ts')
  console.log('INFO actual net module loaded')
  const connected = net.connect()
  const socket = FakeWebSocket.instances[0]
  socket.open()
  socket.receive({ type: 'session', accountId: 'account-a', sessionId: 'tutorial-session', name: '教学玩家',
    tutorialAvailable: true, connectionGeneration: 21, capabilities: { requestIds: true, deltaGameState: true } })
  socket.receive({ type: 'recoveryComplete', connectionGeneration: 21 })
  await connected
  console.log('INFO actual net handshake complete')
  check('actual net consumer sends exact create request and releases every tutorial rejection by matching id', () => {
    for (const type of ['tutorialUnavailable', 'tutorialRequestExpired', 'tutorialRestartRequired', 'tutorialRejected']) {
      const requestId = net.createTutorial('deploy')
      const sent = JSON.parse(socket.sent.at(-1))
      assert.deepEqual(Object.keys(sent).sort(), ['lessonId', 'requestId', 'type'])
      assert.deepEqual(sent, { type: 'createTutorial', lessonId: 'deploy', requestId })
      assert.equal(net.l12State.pendingAction, true)
      socket.receive({ type, requestId: 'stale-request', message: '迟到失败' })
      assert.equal(net.l12State.pendingAction, true, `${type} stale response must not release current request`)
      assert.equal(net.l12State.room, null); assert.equal(net.l12State.game, null)
      socket.receive({ type, requestId, message: `可重试 ${type}` })
      assert.equal(net.l12State.pendingAction, false)
      assert.equal(net.l12State.notice, `可重试 ${type}`)
    }
  })
  check('actual sandboxForbidden consumer releases matching actions without discarding room identity', () => {
    net.l12State.gmEnabled = true
    net.l12State.room = { roomCode: 'SANDBX', sandbox: true }
    net.l12State.game = { matchId: 'sandbox-match', roomCode: 'SANDBX', revision: 1, phase: 'Main', players: [] }
    net.sandboxAction(0, { type: 'endTurn' })
    const request = JSON.parse(socket.sent.at(-1))
    socket.receive({ type: 'sandboxForbidden', requestId: request.requestId, message: '沙盒权限已失效' })
    assert.equal(net.l12State.pendingAction, false)
    assert.equal(net.l12State.room.roomCode, 'SANDBX')
    assert.equal(net.l12State.game.matchId, 'sandbox-match')
  })
  check('actual permission rejection releases response settings without claiming a durable change', () => {
    net.l12State.responsePreference = { confirmedMode: 'valid-only', syncPending: true }
    const requestId = net.setResponsePreference('default')
    socket.receive({ type: 'responsePreferenceRejected', requestId, message: '操作权限已变化' })
    assert.deepEqual(net.l12State.responsePreference, { confirmedMode: 'valid-only', syncPending: true })
    assert.deepEqual(net.l12State.responsePreferenceResult, {
      confirmedMode: 'valid-only', syncPending: true, matchApplied: false, accountSynced: false, requestId,
    })
    assert.equal(net.l12State.notice, '操作权限已变化')
    const dock = fs.readFileSync(path.join(front, 'src/l12/game/BattleUtilityDock.vue'), 'utf8')
    assert.match(dock, /responseRequestId\.value && result\.requestId !== responseRequestId\.value/)
    assert.match(dock, /responseDraft\.value = result\.confirmedMode[\s\S]*busy\.value = false[\s\S]*responseRequestId\.value = ''/)
  })
  check('actual gameState consumer disables GM/referee on tutorial conflict', () => {
    net.l12State.room = { roomCode: 'TUTOR2', started: true, players: [], tutorial: { lessonId: 'move', version: 1, stepId: 'move', status: 'active' } }
    socket.receive({ type: 'gameState', gmEnabled: true, refereeControlsEnabled: true, spectating: false,
      tutorial: { lessonId: 'move', version: 1, stepId: 'move', status: 'active' },
      state: { matchId: 'tutorial-conflict', roomCode: 'TUTOR2', revision: 1, phase: 'Main', players: [] } })
    assert.equal(net.l12State.gmEnabled, false)
    assert.equal(net.l12State.refereeControlsEnabled, false)
    assert.equal(net.l12State.tutorial, null)
  })
  check('replacement session clears tutorial binding without clearing same-account observation fences', () => {
    net.l12State.tutorial = projection({ status: 'active', sessionId: 'tutorial-session', connectionGeneration: 21 })
    socket.receive({ type: 'session', accountId: 'account-a', sessionId: 'replacement-session', name: '教学玩家',
      tutorialAvailable: true, connectionGeneration: 22, capabilities: { requestIds: true, deltaGameState: true } })
    assert.equal(net.l12State.tutorial, null)
    assert.equal(net.l12State.sessionId, 'replacement-session')
    assert.equal(net.l12State.tutorialAvailable, true)
    assert.match(source.net, /if \(l12State\.accountId !== nextAccountId\) retiredObservation = null/)
  })
  net.disconnect()
} finally { await vite.close() }

await import('./test-tutorial-final-chapter.mjs')

const report = { status: 'GREEN', count: cases.length, cases,
  sourceSha256: Object.fromEntries(Object.entries(files).map(([key, relative]) =>
    [key, crypto.createHash('sha256').update(fs.readFileSync(path.join(front, relative))).digest('hex').toUpperCase()])),
  boundaries: ['Focused Node/Vite SSR consumer test; no browser viewport claim.', 'Synthetic socket messages; no server acknowledgement claim.'] }
fs.writeFileSync(path.join(output, 'report.json'), JSON.stringify(report, null, 2) + '\n')
console.log(`Tutorial focused contracts: ${cases.length} passed`)
