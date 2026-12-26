import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import crypto from 'node:crypto'
import path from 'node:path'
import ts from 'typescript'

const front = path.resolve(import.meta.dirname, '..'), repo = path.dirname(front)
const output = process.env.L12_TUTORIAL_FINAL_OUTPUT
  || (process.env.L12_ARTIFACT_ROOT && path.join(process.env.L12_ARTIFACT_ROOT, 'tutorial-final-chapter-current'))
assert(output, 'Explicit governed evidence root is required')
execFileSync(process.env.L12_PWSH || 'pwsh', ['-NoProfile', '-Command',
  `. '${repo}/ops/windows/L12GeneratedStorage.ps1'; $null=Assert-L12GeneratedPath -Path $env:L12_TUTORIAL_FINAL_OUTPUT -Purpose 'final chapter focused evidence'`],
{ env: { ...process.env, L12_TUTORIAL_FINAL_OUTPUT: output }, stdio: 'pipe' })
fs.mkdirSync(output, { recursive: true })
const files = ['src/l12/tutorial/tutorialFinalChapter.ts', 'src/l12/tutorial/tutorialProgress.ts', 'src/l12/tutorial/tutorialCourse.ts',
  'src/l12/tutorial/tutorialGuidance.ts']
const moduleUrl = (file, replacements = []) => {
  const result = ts.transpileModule(fs.readFileSync(path.join(front, file), 'utf8'), {
    compilerOptions: { module: ts.ModuleKind.ES2022, target: ts.ScriptTarget.ES2022 }, reportDiagnostics: true,
  })
  assert.equal(result.diagnostics.length, 0)
  let js = result.outputText
  for (const [from, to] of replacements) js = js.replace(from, to)
  return 'data:text/javascript;base64,' + Buffer.from(js).toString('base64')
}
const h = await import(moduleUrl(files[0], [["'./tutorialGuidance'", JSON.stringify(moduleUrl(files[3]))]]))
const p = await import(moduleUrl(files[1])), c = await import(moduleUrl(files[2]))
const cases = []
const check = (name, run) => { run(); cases.push({ name, passed: true }) }
const storage = () => { const data = new Map(); return { getItem: key => data.get(key) ?? null, setItem: (key, value) => data.set(key, value) } }
const owner = { accountId: 'new-final', sessionId: 'session', connectionGeneration: 3, matchId: 'match' }
const review = (lessonId, store, extra = {}) => p.recordGuidedSceneReview({ ...owner, roomCode: 'room', lessonId,
  version: lessonId === 'response' ? 2 : 1, ...(lessonId === 'response' ? { recipeId: 'public-response-v1' } : {}),
  stepId: 'completed', status: 'completed', ...extra }, owner, store)
const earlier = store => {
  p.restartGuidedTutorial(owner.accountId, store)
  for (const id of ['breach', 'deploy', 'move', 'ambush', 'last-stand', 'response']) assert.equal(review(id, store), true)
}
const count = store => p.loadGuidedTutorialProgress(owner.accountId, store).done
check('five acts and seven ordered real scenes', () => {
  assert.deepEqual(c.tutorialChapters.map(ch => ch.first), ['breach', 'deploy', 'ambush', 'response', 'command'])
  assert.deepEqual([...p.tutorialSceneSequence], ['breach', 'deploy', 'move', 'ambush', 'last-stand', 'response', 'command'])
})
check('old independent victories never advance current progress', () => {
  const store = storage()
  earlier(store)
  for (const id of ['combat', 'preparation', 'finale']) assert.equal(review(id, store), false)
  assert.equal(count(store), 6)
})
check('only command can conclude the last act and only once', () => {
  const store = storage()
  earlier(store)
  assert.equal(review('command', store), true)
  assert.equal(review('command', store), true)
  assert.equal(count(store), 7)
  assert.equal(Buffer.byteLength(store.getItem(p.guidedTutorialStorageKey(owner.accountId))), 22)
})
check('defeat, wrong step, version or identity cannot count as completion', () => {
  const store = storage()
  earlier(store)
  for (const extra of [{ status:'active' },{ stepId:'command-lost' },{ version:2 },{ matchId:'other' },
    { roomCode:'' },{ sessionId:'other' },{ accountId:'someone' },{ connectionGeneration:4 }])
    assert.equal(review('command',store,extra),false)
  assert.equal(count(store),6)
})
check('command cannot skip the public response or inherit old graduation', () => {
  const store = storage()
  store.setItem(p.guidedTutorialStorageKey(owner.accountId), JSON.stringify({version:2,introductionRead:true,
    reviewedScenes:['deploy','move','combat'],responseReviewed:true,responseRecipeId:'public-response-v1',
    preparationReviewed:true,finaleReviewed:true}))
  assert.equal(count(store),0)
  assert.equal(review('command',store),false)
  assert.equal(review('breach',store),true)
  assert.equal(count(store),1)
})
check('unsaved final progress remains account-local and survives safe retry', () => {
  const store = storage()
  earlier(store)
  assert.equal(review('command',{getItem:store.getItem,setItem(){throw Error('denied')}}),false)
  assert.equal(count(store),7)
  assert.equal(p.loadGuidedTutorialProgress('other',store).done,0)
  assert.equal(p.retryGuidedTutorialProgress(owner.accountId,store),true)
  assert.equal(JSON.parse(store.getItem(p.guidedTutorialStorageKey(owner.accountId))).done,7)
  p.restartGuidedTutorial(owner.accountId,store)
  assert.equal(count(store),0)
})
const attacker = { instanceId: 'attacker', name: '食铁兽', cardId: 'ST01-05', cardType: 'legion', hidden: false }
const own = { playerIndex: 0, field: [[attacker, null, null], [null, null, null]], master: { hp: 8 } }
const enemy = { playerIndex: 1, master: { hp: 2 } }
const game = { you: 0, activePlayer: 0, phase: 'Main', players: [own, enemy], prompts: [], legalAttackTargets: { attacker: ['master'] } }
check('final attack hint uses exact authoritative targets, never a local attack rule', () => {
  assert.equal(h.finaleAttacker(game), attacker)
  assert.equal(h.finaleAttacker({ ...game, legalAttackTargets: {} }), null)
  assert.equal(h.finaleAttacker({ ...game, legalAttackTargets: { attacker: ['other-legion'] } }), null)
  assert.equal(h.finaleAttacker({ ...game, players: [{ ...own, field: [[{ ...attacker, hidden: true }]] }, enemy] }), null)
})
check('final hints never inspect opponent hidden cards or mutate state', () => {
  const hiddenEnemy = { ...enemy }
  for (const key of ['hand', 'field', 'library']) Object.defineProperty(hiddenEnemy, key, { get() { throw new Error('opponent hidden read') } })
  const state = { ...game, players: [own, hiddenEnemy] }, before = JSON.stringify(game)
  assert(h.finaleAction(state, { selected: false, attackButton: false, targetMaster: false }).body.includes('2'))
  assert.equal(JSON.stringify(game), before)
})
check('preparation includes real resource exceptions, disaster timing and actual mulligan', () => {
  for (const kind of ['initiative', 'disaster-ban', 'disaster-reveal', 'disaster-pick']) {
    const state = { ...game, prompts: [{ promptId: 'prompt', playerIndex: 0, kind }] }
    assert.equal(h.preparationDialogue(state).length, 1)
    assert(h.preparationAction(state, false).anchor.selector.includes('prompt'))
  }
  assert.match(h.preparationDialogue({ ...game, phase: 'Mulligan' })[0].body, /40张主卡和8张士气/)
  assert.equal(h.preparationAction({ ...game, phase: 'Mulligan' }, false).anchor.selector, '[data-tutorial-action="keep-all-mulligan"]')
})
check('disaster guidance follows a retained choice or history, without submitting while reading', () => {
  for (const kind of ['disaster-ban','disaster-pick','disaster-reveal']) {
    const state = { ...game, prompts: [{ promptId: 'draft-1', playerIndex: 0, kind }] }
    const panel = '[data-tutorial-prompt-id="draft-1"] '
    assert.equal(h.preparationAction(state, true).anchor.selector, panel+'[data-tutorial-action="confirm-prompt"]')
    assert.equal(h.preparationAction(state, true, true).anchor.selector, panel+'[data-tutorial-action="return-draft"]')
    if (kind !== 'disaster-reveal') assert.equal(h.preparationAction(state, false).anchor.selector, panel+'[data-tutorial-choice]')
  }
})
check('final chapter has one introduction and no repeated reading gate for each attack', () => {
  assert.equal(h.finaleDialogue('finale-ready', game).length, 1)
  assert.equal(h.finaleDialogue('attack', game).length, 0)
  assert.equal(h.finaleDialogue('end-turn', game).length, 0)
})
fs.writeFileSync(path.join(output, 'report.json'), JSON.stringify({ status: 'passed', cases,
  sources: files.map(file => ({ file, sha256: crypto.createHash('sha256').update(fs.readFileSync(path.join(front, file))).digest('hex') })),
  boundary: 'focused pure guidance/progress only, not actual room or full-course UI acceptance' }, null, 2))
console.log(`Final chapter: ${cases.length} checks passed`)
