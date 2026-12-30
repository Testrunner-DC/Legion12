import * as selection from '../src/l12/game/board/promptSelection.ts'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { parse } from '@vue/compiler-sfc'
import ts from 'typescript'
import * as decisions from '../src/l12/game/board/inlineDecision.ts'

// Execute actual SFC handlers up to the transport boundary. No network, timers or mounted UI.
// Keep the packet oracle independent from the production mapper.
const fields = { activationId: 'act', sourceInstanceId: 'instance', sourceCardId: 'card',
  step: 4, createdRevision: 31, controller: 0 }
const prompt = { ...fields, promptId: 'decision', playerIndex: 1, kind: 'choice',
  validChoices: ['a', 'b'], minChoose: 2, maxChoose: 2, data: { placementMode: 'all-top-bottom' } }
const expected = extra => ({ type: 'resolvePrompt', promptId: 'decision', ...fields, ...extra })

function handlers(component, entryPoints) {
  const text = readFileSync(new URL('../src/l12/game/' + component + '.vue', import.meta.url), 'utf8')
  const { descriptor, errors } = parse(text)
  assert.deepEqual(errors, [])
  const tree = ts.createSourceFile(component + '.ts', descriptor.scriptSetup.content, ts.ScriptTarget.Latest, true)
  const body = tree.statements.filter(ts.isFunctionDeclaration).map(node => node.getText(tree)).join('\n')
  const deps = {}
  const imports = new Map([['./board/inlineDecision', decisions], ['./board/promptSelection', selection]])
  for (const node of tree.statements) {
    if (!ts.isImportDeclaration(node)) continue
    const module = imports.get(node.moduleSpecifier.text)
    if (!module) continue
    for (const entry of node.importClause.namedBindings.elements)
      deps[entry.name.text] = module[entry.propertyName?.text ?? entry.name.text]
  }
  const js = ts.transpileModule(body, { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  return state => {
    const scope = { ...deps, ...state }
    return Function(...Object.keys(scope), js + '\nreturn {' + entryPoints.join(',') + '}')(...Object.values(scope))
  }
}
const board = handlers('GameBoard', ['continuePrompt'])
const overlay = handlers('PromptOverlay', ['resolveChoice', 'confirm', 'resolveSinglePlacement',
  'confirmSplitPlacement', 'confirmAllPlacement'])
let checks = 0
const box = value => ({ value })
function fixture(gmEnabled = false) {
  const sent = []
  const state = {
    props: { game: { prompts: [prompt] }, readOnly: false, busy: false },
    l12State: { pendingAction: false, gmEnabled },
    gameAction: command => sent.push({ command }),
    sandboxAction: (seat, command) => sent.push({ seat, command }),
    variantSandbox: box(false), controlledPlayerIndex: box(2), variantWide: box(true),
    teammateActing: box(false), boardInteractionSuspended: box(false), presentationPrompts: box([prompt]),
    prompt: box(prompt), selected: box(['b','a']), activeSelected: box(['b']),
    unassignedChoices: box([]), placementTop: box(['b']), placementBottom: box(['a']),
    placementOrder: box(['b','a']), declineChoices: new Set(['skip','cancel','pass']),
  }
  return { state, sent, inline: board(state), modal: overlay(state) }
}
for (const gm of [false, true]) {
  const { sent, inline, modal } = fixture(gm)
  function once(run, extra, seat = 1) {
    run()
    const command = expected(extra)
    assert.deepEqual(sent.splice(0), [gm ? { seat, command } : { command }])
    checks++
  }
  once(() => inline.continuePrompt(prompt, { cardInstanceIds: ['b'], step: 999, controller: 2 }),
    { cardInstanceIds: ['b'] }, 2)
  once(() => modal.resolveChoice('a'), { cardInstanceIds: ['a'] })
  once(() => modal.confirm(), { cardInstanceIds: ['b','a'] })
  once(() => modal.resolveSinglePlacement('bottom'), { cardInstanceIds: ['b'], destination: 'bottom' })
  once(() => modal.confirmSplitPlacement(), { topCardInstanceIds: ['b'], bottomCardInstanceIds: ['a'] })
  once(() => modal.confirmAllPlacement('top'), { topCardInstanceIds: ['b','a'], bottomCardInstanceIds: [] })
  once(() => modal.confirmAllPlacement('bottom'), { topCardInstanceIds: [], bottomCardInstanceIds: ['b','a'] })
}

for (const [label, change] of Object.entries({
  readonly: s => { s.props.readOnly = true },
  pending: s => { s.l12State.pendingAction = true },
  missing: s => { s.props.game.prompts = [] },
  wrongPrompt: s => { s.props.game.prompts = [{ ...prompt, promptId: 'different' }] },
  changedDuringRender: s => { s.props.game.prompts = [{ ...prompt, step: 5 }] },
  suspended: s => { s.boardInteractionSuspended.value = true },
  staleStep: s => { s.presentationPrompts.value = [{ ...prompt, step: 5 }] },
  staleRevision: s => { s.presentationPrompts.value = [{ ...prompt, createdRevision: 32 }] },
  narrowVariant: s => { s.props.game.variant = {}; s.variantWide.value = false },
  changedSource: s => { s.props.game.prompts = [{ ...prompt, sourceInstanceId: 'different' }] },
  changedController: s => { s.props.game.prompts = [{ ...prompt, controller: 1 }] },
})) {
  const { state, sent, inline } = fixture()
  change(state)
  inline.continuePrompt(prompt)
  assert.deepEqual(sent, [], label)
  checks++
}
{
  const { state, sent, inline } = fixture()
  const response = { ...prompt, kind: 'response' }
  state.props.game.variant = {}
  state.props.game.prompts = state.presentationPrompts.value = [response]
  state.teammateActing.value = true
  inline.continuePrompt(response)
  assert.deepEqual(sent, [], 'teammate cannot answer response')
  state.teammateActing.value = false
  inline.continuePrompt(response)
  assert.deepEqual(sent, [{ command: expected({}) }])
  checks += 2
}
{
  const { state, sent, modal } = fixture()
  state.props.readOnly = true
  modal.resolveChoice('a')
  state.props.readOnly = false
  state.l12State.pendingAction = true
  modal.resolveChoice('a')
  state.l12State.pendingAction = false
  assert.deepEqual(sent, [])
  checks += 2
  modal.resolveChoice('foreign')
  state.selected.value = ['a','a']
  modal.confirm()
  state.placementOrder.value = ['b','b']
  modal.confirmAllPlacement('bottom')
  state.unassignedChoices.value = ['a']
  modal.confirmSplitPlacement()
  state.props.busy = true
  modal.resolveChoice('a')
  assert.deepEqual(sent, [])
  checks += 5
}
console.log('Prompt command behavior passed: ' + checks + ' cases across board and overlay')
