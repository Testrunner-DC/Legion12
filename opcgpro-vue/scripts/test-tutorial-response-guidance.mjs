import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import ts from 'typescript'

const front = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const repo = path.dirname(front)
const output = process.env.L12_TUTORIAL_RESPONSE_OUTPUT
  || (process.env.L12_ARTIFACT_ROOT ? path.join(process.env.L12_ARTIFACT_ROOT, 'tutorial-response-guidance-20261019') : '')
assert.ok(output, 'explicit governed D/E output or initialized L12_ARTIFACT_ROOT is required')
execFileSync(process.env.L12_PWSH || (process.platform === 'win32' ? 'pwsh.exe' : 'pwsh'), ['-NoProfile', '-Command',
  `. '${path.join(repo, 'ops/windows/L12GeneratedStorage.ps1').replaceAll("'", "''")}'; `
  + '$null=Assert-L12GeneratedPath -Path $env:L12_TUTORIAL_RESPONSE_OUTPUT -Purpose "response teaching focused evidence"'], {
  env: { ...process.env, L12_TUTORIAL_RESPONSE_OUTPUT: output }, stdio: 'pipe',
})
fs.mkdirSync(output, { recursive: true })
const guidanceFile = path.join(front, 'src/l12/tutorial/tutorialGuidance.ts')
const responseFile = path.join(front, 'src/l12/tutorial/tutorialResponseGuidance.ts')
const progressFile = path.join(front, 'src/l12/tutorial/tutorialProgress.ts')
const toModule = (file, replacements = []) => {
  let source = fs.readFileSync(file, 'utf8')
  const emitted = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.ES2022, target: ts.ScriptTarget.ES2022 }, reportDiagnostics: true })
  assert.equal(emitted.diagnostics.length, 0)
  source = emitted.outputText
  for (const [from, to] of replacements) source = source.replace(from, to)
  return `data:text/javascript;base64,${Buffer.from(source).toString('base64')}`
}
const helpers = await import(toModule(responseFile, [["'./tutorialGuidance'", JSON.stringify(toModule(guidanceFile))]]))
const sharedHelpers = await import(toModule(guidanceFile))
const checks = []
function check(name, fn) { fn(); checks.push({ name, passed: true }) }
check('response teaching exposes no optional explanation branch', () => {
  assert.equal('responseTutorialHelp' in helpers, false)
})
check('duplicate board and mobile nodes represent only one selected payment resource', () => {
  assert.equal(sharedHelpers.tutorialPaymentSelectionCount(['morale-a', 'morale-a']), 1)
  assert.equal(sharedHelpers.tutorialPaymentSelectionCount(['morale-a', 'morale-b', 'morale-a', 'morale-b']), 2)
  assert.equal(sharedHelpers.tutorialPaymentSelectionCount([null, '', null]), 0)
})
const card = (instanceId, cardId, name, extra = {}) => ({ instanceId, cardId, name,
  cardType: cardId === 'S01-0016' ? 'tactic' : 'legion', cost: cardId === 'S01-0016' ? 2 : 1,
  troops: 1000, tapped: false, summonRound: 1, ...extra })
const xi = card('nie-first', 'ST01-08', '聂隐娘')
const counter = card('counter-first', 'ST01-10', '暗度陈仓', { cardType: 'tactic' })
const artifact = card('artifact-first', 'S01-0117', '山河社稷图', { cardType: 'relic' })
const discarded = card('discard-a', 'S01-0108', '韩信', { cost: 5 })
const player = (index, extra = {}) => ({ playerIndex: index, name: `actor-${index}`,
  hand: [], handCount: 0, morale: [{ instanceId: 'm0', tapped: false }, { instanceId: 'm1', tapped: true }],
  field: [[null, null, null], [null, null, null]], graveyard: [], ...extra })
const game = (self = player(0, { hand: [xi, counter, discarded], handCount: 3 }), extra = {}) => ({
  you: 0, players: [self, player(1)], prompts: [], ...extra,
})
const focus = { artifactInstanceId: artifact.instanceId, counterInstanceId: counter.instanceId,
  legionInstanceId: xi.instanceId, costCardInstanceId: discarded.instanceId }
const logFile = path.join(front, 'src/l12/tutorial/g03Log.ts')
const { SampleLog, limit } = await import(toModule(logFile))
check('G03 defaults off, stops immediately and clears on request', () => {
  const log = new SampleLog()
  const tap = () => log.input('response-defend', '防御决定', 390, 844, true, true)
  tap()
  assert.equal(log.rows.length, 0)
  log.start()
  tap()
  log.submitted()
  assert.equal(log.rows[0].outcome, '待确认')
  log.settled('response-choose')
  assert.equal(log.rows[0].outcome, '已推进')
  assert.equal(log.rows[0].layout, '旋转画布')
  const before = log.serialize('json')
  log.stop()
  tap()
  assert.equal(log.serialize('json'), before)
  log.start()
  tap()
  log.submitted()
  log.settled('response-defend')
  assert.equal(log.rows[1].outcome, '未推进')
  assert.notEqual(log.rows[0].session, log.rows[1].session)
  log.clear()
  assert.equal(log.enabled, false)
  assert.equal(log.serialize('json'), '[]')
})
check('G03 export accepts only known values and fixed columns', () => {
  const log = new SampleLog()
  log.start()
  const secret = '=private,account\nsecret'
  log.input(secret, '滑动', 390, 844, false, true)
  log.input('response-return', secret, 390, 844, false, true)
  log.input('response-return', '滑动', NaN, 844, false, true)
  log.input('response-return', '取消选择', 1440, 900, false, false)
  const data = JSON.parse(log.serialize('json'))
  assert.equal(data.length, 1)
  assert.match(data[0].session, /^r[a-f0-9]{16}$/)
  assert.ok(Number.isInteger(data[0].intervalMs) && data[0].intervalMs >= 0)
  assert.equal(data[0].cancelReason, '取消选择')
  const header = 'session,viewport,layout,mode,stage,intervalMs,action,outcome,cancelReason'
  assert.equal(Object.keys(data[0]).join(','), header)
  assert.equal(log.serialize('csv'), '\uFEFF' + header + '\r\n' + Object.values(data[0]).join(','))
  assert.doesNotMatch(log.serialize('csv'), /private|account|secret/)
})
check('G03 stops at the memory limit until cleared', () => {
  const log = new SampleLog()
  log.start()
  for (let i = 0; i <= limit; i++) log.input('response-return', '滑动', 390, 844, false, true)
  assert.equal(log.rows.length, limit)
  log.start()
  assert.equal(log.enabled, false)
  log.clear()
  log.start()
  assert.equal(log.enabled, true)
})

const planFile = path.join(front, 'src/l12/tutorial/g01Plan.ts')
const { checkpoints, nextCommand } = await import(toModule(planFile, [
  ["'../game/board/inlineDecision'", JSON.stringify(toModule(path.join(front, 'src/l12/game/board/inlineDecision.ts')))],
]))
check('G01 follows only the bound recipe and never guesses a choice or reuses tapped morale', () => {
  const plan = (stepId, state, extra = {}) => nextCommand({ stepId, lessonId: 'response',
    version: 2, recipeId: 'public-response-v1', status: 'active', focus, ...extra }, state)
  const choices = (...validChoices) => game(undefined, {
    prompts: [{ promptId: 'prompt', activationId: 'activation', playerIndex: 0, validChoices }],
  })
  assert.equal(new Set(checkpoints.map(([id]) => id)).size, 8)
  assert.equal(plan('response-pass', choices('pass', 'use')), null)
  assert.equal(plan('response-search-pick', choices('other')), null)
  assert.equal(plan('response-search-pick', choices(xi.instanceId), { recipeId: 'other' }), null)
  assert.equal(plan('response-position', choices('0:0'), { status: 'completed' }), null)
  assert.equal(plan('response-retry', game()), null)
  assert.equal(plan('response-defend', game()), null)
  assert.equal(plan('response-return', choices('m1')), null)
  const refund = plan('response-return', choices('m1', 'm0'))
  assert.deepEqual(refund.cardInstanceIds, ['m0'])
  assert.equal(refund.activationId, 'activation')
  const cover = cost => plan('response-cover', game(player(0, { hand: [{ ...counter, currentCost: cost }] })))
  assert.equal(cover(2), null)
  assert.deepEqual(cover(1).cardInstanceIds, ['m0'])
})
const factsFor = (state, binding = focus) => helpers.responseTutorialFacts(state, binding)
const initial = factsFor(game(player(0, { hand: [xi, counter, discarded], handCount: 3, relic: artifact,
  master: { hp: 4 } })))
const actualOrderPrompt = { promptId: 'order-"-id', playerIndex: 0, kind: 'order', sourceInstanceId: null,
  validChoices: ['remainder-a', 'remainder-b'], data: { sourceInstanceId: artifact.instanceId,
    action: 'reorder-order', placementMode: 'all-top-bottom' } }
const actualSummonPrompt = { promptId: 'summon-"-id', playerIndex: 0, kind: 'hand-card',
  sourceInstanceId: counter.instanceId, validChoices: [xi.instanceId], data: {} }
const orderFacts = { ...initial, prompt: actualOrderPrompt }
const summonFacts = { ...initial, prompt: actualSummonPrompt }
check('a reveal waiting for our real prompt cannot deadlock reading its instructions', () => {
  const own = game(undefined, { prompts: [{ playerIndex: 0, kind: 'response' }] })
  assert.equal(sharedHelpers.tutorialInstructionBlocked(own, false, true), false)
  assert.equal(sharedHelpers.tutorialInstructionBlocked(own, true, true), true)
  assert.equal(sharedHelpers.tutorialInstructionBlocked(game(undefined, { prompts: [{ playerIndex: 1 }] }), false, true), true)
})
check('only our real defense choice releases a presentation wait, not an unrelated phase', () => {
  assert.equal(sharedHelpers.tutorialInstructionBlocked(game(), false, true), true)
  assert.equal(sharedHelpers.tutorialInstructionBlocked(game(), false, false), false)
  const defense = { stage: 'DefenseChoice', attackerPlayer: 1 }
  assert.equal(sharedHelpers.tutorialInstructionBlocked(game(undefined, { pendingDefense: defense }), false, true), false)
  assert.equal(sharedHelpers.tutorialInstructionBlocked(game(undefined, { pendingDefense: { ...defense, attackerPlayer: 0 } }), false, true), true)
})
check('detail focus resolves the exact owned card, including owner-known covered cards', () => {
  assert.equal(typeof sharedHelpers.tutorialOwnedDetailCard, 'function')
  const covered = { ...counter, hidden: true, identityKnown: true, currentCost: 0 }
  const state = game(player(0, { hand: [{ ...xi, instanceId: 'same-name-other' }],
    field: [[xi, null, null], [covered, null, null]] }))
  const before = JSON.stringify(state)
  assert.equal(sharedHelpers.tutorialOwnedDetailCard(state, xi.instanceId), xi)
  assert.equal(sharedHelpers.tutorialOwnedDetailCard(state, counter.instanceId), covered)
  assert.equal(sharedHelpers.tutorialOwnedDetailCard(state, 'missing'), null)
  assert.equal(sharedHelpers.tutorialOwnedDetailCard(state, null), null)
  assert.equal(JSON.stringify(state), before)
})
check('detail focus never resolves an unknown covered card or reads the opponent', () => {
  const enemy = player(1)
  for (const key of ['hand', 'field', 'relic', 'graveyard'])
    Object.defineProperty(enemy, key, { get() { throw new Error('opponent detail access') } })
  const unknown = { ...counter, hidden: true, identityKnown: false }
  const state = game(undefined, { players: [player(0, { hand: [unknown] }), enemy] })
  assert.equal(sharedHelpers.tutorialOwnedDetailCard(state, counter.instanceId), null)
})
check('response card introductions highlight actual owned hand or relic, never an automatic detail dialog', () => {
  const legion = helpers.responseTutorialDialogue('response-summon', summonFacts)[0].anchor
  const counterPage = helpers.responseTutorialDialogue('response-cover', initial).find(page => page.id === 'response-cover-card')
  assert.equal(legion.selector, '[data-tutorial-prompt-id="summon-\\"-id"] [data-tutorial-choice="nie-first"]')
  assert.equal(counterPage.anchor.selector, '.hand-card-wrap[data-tutorial-card-instance="counter-first"]')
  assert.equal(helpers.responseTutorialDialogue('response-artifact', initial)[0].anchor.selector,
    '[data-tutorial-player-index="0"] [data-l12-zone="relic"]')
  for (const step of ['response-artifact', 'response-search-order', 'response-cover', 'response-summon']) {
    const anchor = helpers.responseTutorialDialogue(step, step === 'response-search-order' ? orderFacts : step === 'response-summon' ? summonFacts : initial)[0].anchor
    assert.doesNotMatch(anchor.selector, /catalog-detail/)
    assert.equal(anchor.detailFields, undefined)
  }
})
check('search order points into its actual ordering layer while the committed entry result points to the field', () => {
  const afterSearch = helpers.responseTutorialDialogue('response-search-order', orderFacts)[0]
  assert.equal(afterSearch.anchor.selector, '[data-tutorial-prompt-id="order-\\"-id"] [data-tutorial-action="place-all-top"]')
  assert.match(afterSearch.body, /聂隐娘已加入手牌/)
  const entered = factsFor(game(player(0, { hand: [{ ...xi, instanceId: 'nie-other' }], master: { hp: 3 },
    field: [[xi, null, null], [null, null, null]] })))
  assert.equal(helpers.responseTutorialDialogue('completed', entered)[0].anchor.selector,
    '[data-tutorial-player-index="0"] [data-tutorial-anchor="field-slot"][data-tutorial-card-instance="nie-first"]')
  const missing = { ...initial, legion: null, legionId: 'not-revealed' }
  assert.equal(helpers.responseTutorialDialogue('response-search-order', missing)[0].anchor, null)
  assert.equal(helpers.responseTutorialDialogue('response-summon', missing)[0].anchor, null)
})
for (const [name, change] of Object.entries({
  'missing prompt': () => null,
  'wrong owner': p => ({ ...p, playerIndex: 1 }),
  'wrong kind': p => ({ ...p, kind: 'unknown' }),
  'missing source': p => ({ ...p, sourceInstanceId: null, data: { ...p.data, sourceInstanceId: undefined } }),
  'wrong source': p => ({ ...p, sourceInstanceId: 'unrelated-source', data: {} }),
  'conflicting source fields': p => ({ ...p, sourceInstanceId: p === actualOrderPrompt ? artifact.instanceId : counter.instanceId,
    data: { ...p.data, sourceInstanceId: 'conflicting-source' } }),
})) check(`current interaction layer refuses ${name} without falling back to background cards`, () => {
  for (const [step, original] of [['response-search-order', actualOrderPrompt], ['response-summon', actualSummonPrompt]]) {
    const facts = { ...initial, prompt: change(original) }
    assert.equal(helpers.responseTutorialDialogue(step, facts)[0].anchor, null)
    assert.equal(helpers.responseTutorialAction(step, facts, { selectedChoiceId: undefined }).anchor, null)
  }
})
check('order placement and summon legal choice remain exact, with no guessed alternative target', () => {
  const wrongOrder = { ...initial, prompt: { ...actualOrderPrompt, data: { ...actualOrderPrompt.data, placementMode: 'all-bottom' } } }
  const wrongChoice = { ...initial, prompt: { ...actualSummonPrompt, validChoices: ['nie-other'] } }
  for (const [step, facts] of [['response-search-order', wrongOrder], ['response-summon', wrongChoice]]) {
    assert.equal(helpers.responseTutorialDialogue(step, facts)[0].anchor, null)
    assert.equal(helpers.responseTutorialAction(step, facts, {}).anchor, null)
  }
})
check('missing, same-name, hidden and departed identities never create a guessed scene highlight', () => {
  for (const self of [
    player(0, { hand: [{ ...xi, instanceId: 'nie-other' }], master: { hp: 3 } }),
    player(0, { field: [[{ ...xi, hidden: true, identityKnown: true }, null, null], [null, null, null]], master: { hp: 3 } }),
    player(0, { graveyard: [xi], master: { hp: 3 } }),
  ]) {
    const facts = factsFor(game(self))
    assert.equal(helpers.responseTutorialDialogue('response-search-order', facts)[0].anchor, null)
    assert.equal(helpers.responseTutorialDialogue('response-summon', facts)[0].anchor, null)
    assert.equal(helpers.responseTutorialDialogue('completed', facts)[0].anchor, null)
  }
})
check('learns exact own recipe instances from real ordered cards', () => {
  assert.equal(initial.legionId, xi.instanceId); assert.equal(initial.counterId, counter.instanceId)
  assert.equal(initial.activeMorale, 1); assert.equal(initial.handCount, 3)
})
check('reads actual current cost and troops, never replaces them by printed defaults', () => {
  const facts = factsFor(game(player(0, { hand: [xi, { ...counter, currentCost: 0 }], master: { hp: 4 } })))
  const text = helpers.responseTutorialDialogue('response-cover', facts).map(page => page.body).join(' ')
  assert.match(text, /费用 0/)
})
check('retains owner-known covered counter on reconnect', () => {
  const facts = factsFor(game(player(0, { field: [[xi, null, null], [counter, null, null]].map(row => row.map(c => c?.instanceId === counter.instanceId ? { ...c, hidden: true, identityKnown: true } : c)) })))
  assert.equal(facts.counterId, counter.instanceId)
})
check('unknown covered identity is not guessed', () => {
  const facts = factsFor(game(player(0, { field: [[null, null, null], [{ ...counter, hidden: true, identityKnown: false }, null, null]] })))
  assert.equal(facts.counter, null)
  assert.equal(factsFor(game(), { ...focus, counterInstanceId: null }).counterId, null)
})
check('bound instance does not switch to another same-name card', () => {
  const facts = factsFor(game(player(0, { hand: [{ ...xi, instanceId: 'nie-second' }, counter] })))
  assert.equal(facts.legion, null); assert.equal(facts.legionId, xi.instanceId)
})
check('does not access opponent hidden hand', () => {
  const enemy = player(1)
  Object.defineProperty(enemy, 'hand', { get() { throw new Error('private opponent hand accessed') } })
  assert.equal(factsFor(game(undefined, { players: [player(0, { hand: [xi, counter] }), enemy] })).counterId, counter.instanceId)
})
check('no metadata cannot guess same-name cards or future searched identity', () => {
  const unknown = helpers.responseTutorialFacts(game())
  assert.equal(unknown.legion, null); assert.equal(unknown.counter, null)
  assert.equal(factsFor(game(), { ...focus, legionInstanceId: null }).legionId, null)
})
const phases = ['response-artifact', 'response-search-cost', 'response-search-pick', 'response-search-order',
  'response-cover', 'response-end-turn', 'response-defend', 'response-choose', 'response-return',
  'response-summon', 'response-position', 'completed', 'response-retry']
for (const phase of phases) check(`${phase}: explains cause and gain before acting or reviewing`, () => {
  const pages = helpers.responseTutorialDialogue(phase, initial)
  assert.ok(pages.length > 0)
  assert.ok(pages.every(page => page.body && page.reason && page.outcome))
  assert.doesNotMatch(pages.map(page => `${page.title}${page.body}${page.reason}${page.outcome}`).join(' '), /部署|法力|DTO|matchId|权威/)
})
check('explains card activation versus effect activation without Angus exception', () => {
  const text = helpers.responseTutorialDialogue('response-choose', initial).map(page => `${page.body} ${page.reason} ${page.outcome}`).join(' ')
  assert.match(text, /卡的发动与效果的发动/); assert.match(text, /不会抵挡或无效/)
})
const prompt = { promptId: 'cost-"-id', playerIndex: 0, kind: 'active-target', sourceInstanceId: artifact.instanceId,
  presentation: { paymentStatus: 'pending' }, validChoices: [discarded.instanceId], minChoose: 1, maxChoose: 1 }
const costFacts = factsFor(game(undefined, { prompts: [prompt] }))
check('real Dark Passage target-morale cost means return, not rest; source and step remain exact', () => {
  const payment = { ...prompt, kind: 'target-morale', sourceInstanceId: counter.instanceId,
    data: { choiceMode: 'resource-selection' } }
  const actual = factsFor(game(undefined, { prompts: [payment] }))
  assert.equal(helpers.responseTutorialReturnCost('response-return', actual), true)
  assert.equal(helpers.responseTutorialReturnCost('response-cover', actual), false)
  assert.equal(helpers.responseTutorialReturnCost('response-return', { ...actual, counterId: 'other' }), false)
  assert.equal(helpers.responseTutorialReturnCost('response-return', { ...actual, prompt: null }), false)
})
check('discard recommendation is own visible hand and current valid choice only', () => {
  assert.equal(costFacts.discard.instanceId, discarded.instanceId)
  const text = helpers.responseTutorialDialogue('response-search-cost', costFacts)[0].body
  assert.match(text, /韩信/); assert.match(text, /不是在打出/)
  assert.equal(factsFor(game(undefined, { prompts: [{ ...prompt, playerIndex: 1 }] })).discard, null)
  assert.equal(factsFor(game(undefined, { prompts: [prompt] }), { ...focus, costCardInstanceId: 'missing' }).discard, null)
  assert.equal(factsFor(game(undefined, { prompts: [{ ...prompt, sourceInstanceId: 'different-artifact' }] })).discard, null)
  assert.equal(factsFor(game(undefined, { prompts: [{ ...prompt, presentation: { paymentStatus: 'paid' } }] })).discard, null)
})
const dom = { selected: false, playButton: false, availableSlots: false, endTurn: false, selectedChoiceId: undefined }
check('prompt card and confirmation bind exact prompt, escaped safely', () => {
  const action = helpers.responseTutorialAction('response-search-cost', costFacts, dom)
  assert.match(action.anchor.selector, /cost-\\"-id/); assert.match(action.anchor.selector, /discard-a/)
  const confirm = helpers.responseTutorialAction('response-search-cost', costFacts, { ...dom, selectedChoiceId: discarded.instanceId })
  assert.match(confirm.anchor.selector, /confirm-prompt/); assert.doesNotMatch(confirm.anchor.selector, /data-tutorial-choice/)
})
check('inline hand selection follows the exact exposed instance, then its own confirmation', () => {
  const shown = { ...dom, surface: 'hand' }
  const hint = state => helpers.responseTutorialAction('response-summon', summonFacts, state)
  assert.equal(hint(shown).anchor.selector, '.hand-card-wrap[data-tutorial-card-instance="nie-first"].choosing')
  assert.equal(hint({ ...shown, selectedChoiceId: 'nie-second' }).id, 'response-change')
  assert.equal(hint({ ...shown, selectedChoiceId: xi.instanceId }).anchor.selector,
    '[data-tutorial-prompt-id="summon-\\"-id"] [data-tutorial-action="confirm-prompt"]')
  assert.equal(helpers.responseTutorialAction('response-summon', { ...summonFacts, counterId: 'wrong' }, shown).anchor, null)
})
check('only a real folded surface points at its own restore control, even after selection', () => {
  for (const [step, facts, surface, restore] of [
    ['response-search-cost', costFacts, 'folded-panel', '.prompt-minimized-bar button'],
    ['response-search-order', orderFacts, 'folded-panel', '.prompt-minimized-bar button'],
    ['response-search-pick', { ...initial, prompt: { ...prompt, kind: 'search', validChoices: [xi.instanceId] } },
      'folded-panel', '.prompt-minimized-bar button'],
    ['response-summon', summonFacts, 'folded-inline', '[data-tutorial-action="restore-prompt"]'],
    ['response-pass', { ...initial, prompt: { ...prompt, kind: 'response', validChoices: ['pass'] } },
      'folded-counter', '.counter-restore'],
  ]) {
    const selectedChoiceId = facts.prompt.validChoices[0]
    const folded = helpers.responseTutorialAction(step, facts, { ...dom, selectedChoiceId, surface })
    assert.equal(folded.id, 'response-restore')
    assert.ok(folded.anchor.selector.startsWith('[data-tutorial-prompt-id=') && folded.anchor.selector.endsWith(restore))
    const expanded = helpers.responseTutorialAction(step, facts, { ...dom, selectedChoiceId })
    assert.doesNotMatch(expanded.anchor.unavailable, /恢复当前选择面板/)
    assert.notEqual(expanded.id, 'response-restore')
  }
})
check('a legal alternative offers correction, not premature confirmation', () => {
  const alternate = { ...costFacts, prompt: { ...prompt, validChoices: [discarded.instanceId, counter.instanceId] } }
  const guide = helpers.responseTutorialAction('response-search-cost', alternate, { ...dom, selectedChoiceId: counter.instanceId })
  assert.match(guide.body, /保留暗度陈仓/)
  assert.match(guide.anchor.selector, /discard-a/)
  assert.doesNotMatch(guide.anchor.selector, /confirm-prompt/)
  const instant = helpers.responseTutorialAction('response-pass', { ...initial,
    prompt: { ...prompt, kind: 'response', validChoices: ['pass'], data: { choiceMode: 'instant' } } }, dom)
  assert.match(instant.body, /不响应/)
  assert.doesNotMatch(instant.body, /确认/)
  assert.equal(helpers.responseTutorialAction('response-position', { ...initial,
    prompt: { ...prompt, kind: 'option', validChoices: ['mode:none'] } }, dom).anchor, null)
})
check('placement points to front legion and back covered counter only', () => {
  assert.match(helpers.responseTutorialAction('response-position', initial, { ...dom, availableSlots: true }).anchor.selector, /data-tutorial-row="0"/)
  assert.match(helpers.responseTutorialAction('response-cover', initial, { ...dom, availableSlots: true }).anchor.selector, /data-tutorial-row="1"/)
})
check('result explains retained damage before the next scene', () => {
  const page = helpers.responseTutorialDialogue('completed', initial)[0]
  assert.match(page.body, /聂隐娘已活跃登场/); assert.match(page.body, /伤害仍然生效，主宰还剩 4 点血/); assert.doesNotMatch(page.body, /费用都保留/); assert.match(page.outcome, /战场回顾/)
  assert.doesNotMatch(page.outcome, /确认结果.*才记录|继续主线/)
})
check('unknown step waits without providing an action or completion', () => {
  const page = helpers.responseTutorialDialogue('unknown-future', initial)[0]
  assert.equal(page.anchor, null); assert.match(page.outcome, /不会/)
})
const progress = await import(toModule(progressFile))
check('five chapters retain seven progress positions, including mid-chapter returns', () => {
  assert.deepEqual(progress.tutorialSceneSequence, ['breach', 'deploy', 'move', 'ambush', 'last-stand', 'response', 'command'])
  const course = path.join(front, 'src/l12/tutorial/tutorialCourse.ts')
  assert.deepEqual([...fs.readFileSync(course, 'utf8').matchAll(/first: '([^']+)'/g)].map(m => m[1]),
    ['breach', 'deploy', 'ambush', 'response', 'command'])
})
function storage() {
  const values = new Map()
  return { getItem: key => values.get(key) ?? null, setItem: (key, value) => values.set(key, value) }
}
function completion(account, lessonId, extra = {}) {
  return { accountId: account, roomCode: 'room', sessionId: 'session', connectionGeneration: 1,
    matchId: `match-${lessonId}`, lessonId, version: lessonId === 'response' ? 2 : 1,
    ...(lessonId === 'response' ? { recipeId: 'public-response-v1' } : {}),
    stepId: 'completed', status: 'completed', ...extra }
}
function review(account, lessonId, store, extra = {}) {
  return progress.recordGuidedSceneReview(completion(account, lessonId, extra), {
    accountId: account, sessionId: 'session', connectionGeneration: 1, matchId: `match-${lessonId}`,
  }, store)
}
function beforeResponse(account, store) {
  for (const id of ['breach', 'deploy', 'move', 'ambush', 'last-stand']) assert.equal(review(account, id, store), true)
}
check('response review cannot skip first chapter', () => {
  const store = storage()
  assert.equal(review('chapter-required', 'response', store), false)
  assert.equal(review('chapter-required','breach',store),true)
  assert.equal(review('chapter-required', 'response', store), false)
})
check('first three acts cannot imply fourth act completion', () => {
  const store = storage(); beforeResponse('first-not-response', store)
  assert.deepEqual(progress.loadGuidedTutorialProgress('first-not-response', store), {
    version: 3, done: 5,
  })
})
check('response adds one scene after the third act', () => {
  const store = storage(); beforeResponse('response-review', store)
  assert.equal(review('response-review', 'response', store), true)
  assert.deepEqual(progress.loadGuidedTutorialProgress('response-review', store), {
    version: 3, done: 6,
  })
})
check('old progress and malformed response flag cannot promote an unfinished course', () => {
  const store = storage(); const account = 'malformed-response'
  store.setItem(progress.guidedTutorialStorageKey(account), JSON.stringify({ version: 2, introductionRead: true,
    reviewedScenes: ['deploy', 'response', 'combat'], responseReviewed: true }))
  assert.deepEqual(progress.loadGuidedTutorialProgress(account, store), { version: 3, done: 0 })
})
check('legacy response review cannot promote the public recipe or restore a retired course', () => {
  const store = storage(), account = 'legacy-response-full'
  store.setItem(progress.guidedTutorialStorageKey(account), JSON.stringify({ version: 2, introductionRead: true,
    reviewedScenes: ['deploy', 'move', 'combat'], responseReviewed: true }))
  assert.equal(progress.loadGuidedTutorialProgress(account,store).done,0)
  beforeResponse(account,store)
  assert.equal(review(account, 'response', store, { version: 1, recipeId: undefined }), false)
  assert.equal(review(account, 'response', store, { recipeId: 'unknown' }), false)
  assert.equal(review(account, 'response', store), true)
})
check('response progress keeps full account connection and result binding', () => {
  const store = storage(); beforeResponse('bound-response', store)
  for (const extra of [{ accountId: 'other' }, { sessionId: 'other' }, { connectionGeneration: 2 },
    { matchId: 'other' }, { status: 'active' }, { stepId: 'response-retry' }])
    assert.equal(review('bound-response', 'response', store, extra), false)
  assert.equal(progress.loadGuidedTutorialProgress('bound-response', store).done,5)
})
check('relearning clears response completion together with first chapter', () => {
  const store = storage(); beforeResponse('reset-response', store); review('reset-response', 'response', store)
  assert.equal(progress.restartGuidedTutorial('reset-response', store), true)
  assert.equal(progress.loadGuidedTutorialProgress('reset-response', store).done,0)
})
check('unsaved response review stays account-local and survives later readable merge', () => {
  const store = storage(); beforeResponse('unsaved-response', store)
  const denied = { getItem: store.getItem, setItem() { throw new Error('synthetic denied write') } }
  assert.equal(review('unsaved-response', 'response', denied), false)
  assert.equal(progress.loadGuidedTutorialProgress('unsaved-response', store).done,6)
  assert.equal(progress.loadGuidedTutorialProgress('other-response', store).done,0)
})
const practiceFile = path.join(front, 'src/l12/tutorial/tutorialPractice.ts')
const soloFile = path.join(front, 'src/l12/tutorial/soloChallenges.ts')
const soloModule = toModule(soloFile)
const { soloObjectives, findObjectives } = await import(soloModule)
const practiceModule = toModule(practiceFile, [["'../browserStorage'", JSON.stringify(toModule(path.join(front, 'src/l12/browserStorage.ts')))],
  ["'./soloChallenges'", JSON.stringify(soloModule)]])
const { ruleExercise, practiceFrom, practiceCreated, currentPractice, tutorialRepeated } = await import(practiceModule)
check('rule entries lead to existing scenes and return to a fixed section with its filter', () => {
  for (const [entry, lesson] of [['quick-overview','breach'],['quick-battle','ambush'],['quick-turn','command'],
    ['term-legion','move'],['term-enter','deploy'],['term-stack','response']]) {
    const launch = practiceFrom({ from: 'rules', entry, q: '反击', tab: 'faq', next: '//other' })
    assert.equal(launch.lesson, lesson)
    assert.equal(launch.title, ruleExercise(entry))
    assert.deepEqual(launch.destination, { path: '/rules',
      query: { entry, q: '反击', tab: entry.startsWith('quick-') ? 'quick-start' : 'terms' } })
  }
})
check('ordinary courses and unrecognized or ambiguous sources never acquire a practice route', () => {
  for (const query of [{}, { from: 'rules', entry: ['term-stack'] }, { from: 'rules', entry: 'constructor' },
    { from: 'rules', entry: 'term-retired' }, { from: 'https://other', entry: 'term-enter' }])
    assert.equal(practiceFrom(query), null)
  assert.equal(practiceFrom({ from: 'home' }), null)
  assert.equal(practiceFrom({ from: 'home', entry: 'quick-overview' }), null)
})
check('practice follows only the acknowledged account, room, match and scene across reconnect or retry', () => {
  const launch = practiceFrom({ from: 'rules', entry: 'term-stack' })
  const state = { accountId: 'a', roomCode: 'r', matchId: 'm', lessonId: 'response' }
  const accept = practiceCreated(launch, 'a', 'response')
  assert.equal(currentPractice(state), null)
  accept(state)
  assert.equal(currentPractice({ ...state, sessionId: 'new' }), launch)
  for (const key of Object.keys(state)) assert.equal(currentPractice({ ...state, [key]: 'other' }), null)
  accept({ ...state, matchId: 'retry' })
  assert.equal(currentPractice(state), null)
  assert.equal(currentPractice({ ...state, matchId: 'retry' }), launch)
  practiceCreated(null, 'a', 'response')(state)
  assert.equal(currentPractice(state), null)
  practiceCreated(launch, 'b', 'response')(state)
  assert.equal(currentPractice(state), null)
})
check('only a new confirmed match of the same lesson and owner counts as a repeat, even immediately', () => {
  const owner = 'repeat-a'
  const begin = practiceCreated(null, owner, 'response')
  const first = { accountId: owner, lessonId: 'response', roomCode: 'r', matchId: 'first', status: 'active', sessionId: 's' }
  assert.equal(tutorialRepeated(owner, 'response'), null)
  for (const invalid of [{accountId:'b'}, {lessonId:'move'}, {status:'completed'}, {matchId:''}, {sessionId:''}, {roomCode:''}])
    begin({ ...first, ...invalid })
  assert.equal(tutorialRepeated(owner, 'response'), null)
  assert.equal(tutorialRepeated(owner, 'move'), null)
  begin(first)
  begin({ ...first, sessionId: 'new' })
  assert.equal(tutorialRepeated(owner, 'response'), false)
  const replay = practiceCreated(practiceFrom({ from: 'rules', entry: 'term-stack' }), owner, 'response')
  assert.equal(tutorialRepeated(owner, 'response'), false)
  replay({ ...first, matchId:'again' })
  begin(first)
  assert.equal(tutorialRepeated(owner, 'response'), true)
  assert.equal(tutorialRepeated('repeat-b', 'response'), null)
})
check('six distinct objectives stay in free practice, independent of official challenge scores', () => {
  assert.deepEqual(soloObjectives.map(x => x.id), ['A1','A2','A3','B1','B2','B3'])
  assert.deepEqual(soloObjectives.map(x => x.lesson), ['deploy','move','breach','ambush','response','response'])
  for (const item of soloObjectives) {
    assert.ok(item.goal && item.start && item.retry && item.evidence)
    const practice = practiceFrom({ from:'solo', entry:item.id, q:item.title, mode:'ranked', next:'//external' })
    assert.equal(practice.lesson, item.lesson)
    assert.deepEqual(practice.destination, { path:'/battle/challenges', query:{ entry:item.id, q:item.title } })
    assert.equal(practiceFrom({ from:'rules', entry:item.id }), null)
  }
  assert.equal(practiceFrom({ from:'solo', entry:'unknown' }), null)
  assert.equal(practiceFrom({ from:'solo', entry:'term-stack' }), null)
  assert.deepEqual(findObjectives('b2 返还').map(x => x.id), ['B2'])
  assert.deepEqual(findObjectives('试炼'), [])
})
const previousLocal = globalThis.localStorage
const repeatStore = new Map()
try {
  globalThis.localStorage = { getItem: k => repeatStore.get(k), setItem: (k,v) => repeatStore.set(k,v) }
  const state = { accountId:'learner', lessonId:'move', roomCode:'r', matchId:'a', sessionId:'s', status:'active' }
  practiceCreated(null, state.accountId, 'move')(state)
  const again = await import(practiceModule + '#repeat')
  check('refresh and reconnect preserve the first start, a second start stores no date or match history', () => {
    assert.equal(again.tutorialRepeated('learner','move'), false)
    const begin = again.practiceCreated(null, 'learner', 'move')
    begin(state)
    assert.equal(again.tutorialRepeated('learner','move'), false)
    begin({ ...state, matchId:'b' })
    assert.deepEqual([...repeatStore.values()], ['yes'])
    assert.equal(tutorialRepeated('learner','move'), true)
  })
} finally {
  if (previousLocal === undefined) delete globalThis.localStorage
  else globalThis.localStorage = previousLocal
}
const hints = new Map()
const oldSession = globalThis.sessionStorage
try {
  globalThis.sessionStorage = { getItem: k => hints.get(k), setItem: (k,v) => hints.set(k,v), removeItem: k => hints.delete(k) }
  const source = practiceFrom({ from: 'rules', entry: 'term-stack', q: '响应' })
  const state = { accountId: 'a', roomCode: 'r', matchId: 'm', lessonId: 'response', sessionId: 'private' }
  practiceCreated(source, 'a', 'response')(state)
  const reload = await import(practiceModule + '#reload')
  check('refresh keeps the rule filter on the same room only and never stores a completion or session', () => {
    assert.equal(hints.size, 1)
    assert.doesNotMatch([...hints.values()][0], /private|token|done|status|destination/)
    assert.equal(reload.currentPractice({ ...state, accountId: 'b' }), null)
    assert.equal(reload.currentPractice({ ...state, matchId: 'other' }), null)
    assert.deepEqual(reload.currentPractice({ ...state, sessionId: 'replacement' }), source)
    reload.practiceCreated(null, 'a', 'response')(state)
    assert.equal(hints.size, 0)
  })
  const solo = practiceFrom({ from:'solo', entry:'B3', q:'登场' })
  practiceCreated(solo, 'a', 'response')(state)
  const restored = await import(practiceModule + '#solo')
  check('single-player entry and filter survive refresh without inheriting another room', () => {
    assert.deepEqual(restored.currentPractice(state), solo)
    assert.equal(restored.currentPractice({ ...state, accountId:'other' }), null)
    assert.equal(restored.currentPractice({ ...state, roomCode:'other' }), null)
  })
  check('the authoritative projection determines scored mode even after losing the tab binding', () => {
    const formal = practiceFrom({from:'solo', mode:'challenge', entry:'B3', q:'登场'})
    assert.equal(formal.soloId, 'B3.v1')
    assert.equal(solo.soloId, undefined)
    assert.equal(practiceFrom({from:'solo', entry:'B3', mode:'ranked'}).soloId, undefined)
    practiceCreated(formal, 'a', 'response')(state)
    assert.equal(currentPractice(state).soloId, undefined)
    assert.equal(currentPractice({...state, solo:{goal:'B3'}}).soloId, 'B3.v1')
    const other = currentPractice({...state, matchId:'other', solo:{goal:'B2'}})
    assert.equal(other.soloId, 'B2.v1')
    assert.equal(other.destination.query.q, undefined)
  })
  const stale = await import(practiceModule + '#stale')
  check('removed homepage and malformed tab hints never restore an exercise', () => {
    hints.set('l12-tutorial-practice:v1', '{broken')
    assert.equal(stale.currentPractice(state), null)
    hints.set('l12-tutorial-practice:v1', JSON.stringify({ owner:'a', room:'r', match:'m', entry:'home' }))
    assert.equal(stale.currentPractice(state), null)
  })
} finally {
  if (oldSession === undefined) delete globalThis.sessionStorage
  else globalThis.sessionStorage = oldSession
}
const hash = file => crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex')
fs.writeFileSync(path.join(output, 'report.json'), JSON.stringify({ status: 'passed', checks,
  sources: [guidanceFile, responseFile, progressFile, planFile, logFile, practiceFile, soloFile].map(file => ({ file, sha256: hash(file) })),
  scope: 'pure teaching guidance, practice routes and G01 planner only; no backend lesson, real UI or deployment claim' }, null, 2))
console.log(`Response teaching guidance: ${checks.length} checks passed`)
