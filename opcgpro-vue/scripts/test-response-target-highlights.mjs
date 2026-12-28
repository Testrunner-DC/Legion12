import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
import { decisionKey } from '../src/l12/game/board/inlineDecision.ts'
import { computed, ref, reactive, watch, nextTick, effectScope } from 'vue'

// Execute the actual component's reactive selection/reset/presentation code, not a duplicate implementation.
const source = readFileSync(new URL('../src/l12/game/PromptOverlay.vue', import.meta.url), 'utf8')
const start = source.indexOf('watch(() => JSON.stringify([')
const end = source.indexOf('\nfunction sendAction', start)
assert.ok(start > 0 && end > start)
const code = ts.transpile(source.slice(start, end), { target: ts.ScriptTarget.ES2022 })
const targetProjectionSource = readFileSync(new URL('../src/l12/game/battlefieldTargetPresentation.ts', import.meta.url), 'utf8')
const targetProjectionJavascript = ts.transpileModule(targetProjectionSource, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText
const { battlefieldTargetIds } = await import(`data:text/javascript;base64,${Buffer.from(targetProjectionJavascript).toString('base64')}`)
const prompt = ref(null), selected = ref([]), minimized = ref(false)
const props = reactive({ game: { phase: 'Main', players: [{ field: [[
  { instanceId: 'same-a', name: '同名军团', hidden: false },
  { instanceId: 'same-b', name: '同名军团', hidden: false },
  { instanceId: 'secret', name: '不可泄露', hidden: true },
]], hand: [{ instanceId: 'hand', hidden: false }], morale: [
  { instanceId: 'morale-a', tapped: false }, { instanceId: 'morale-b', tapped: false },
] }, { field: [[], []], hand: [], morale: [{ instanceId: 'enemy-morale', tapped: true }] }] } })
const events = [], unmount = []
const scope = effectScope()
const activeSelected = computed(() => {
  const valid = new Set(prompt.value?.validChoices ?? [])
  return selected.value.filter((choice, index) => valid.has(choice) && selected.value.indexOf(choice) === index)
})
scope.run(() => new Function('decisionKey', 'computed', 'watch', 'onBeforeUnmount', 'prompt', 'props', 'me', 'selected', 'activeSelected', 'minimized', 'visible', 'emit', 'battlefieldTargetIds',
  'hoveredChoice', 'placementTop', 'placementBottom', 'placementSelected', 'draggedChoice', 'placementOrder', code)(
  decisionKey, computed, watch, fn => unmount.push(fn), prompt, props, ref({ mulliganDone: true }), selected, activeSelected, minimized, computed(() => !!prompt.value),
  (event, value) => events.push([event, value]), battlefieldTargetIds, ...Array.from({ length: 6 }, () => ref(null))))
const highlights = () => events.filter(([event]) => event === 'responseTargetsChange').at(-1)?.[1]
const next = async () => { await nextTick(); await nextTick() }
const targetPrompt = (id = 'p1') => ({ promptId: id, kind: 'response-target', validChoices: ['stack-a', 'stack-b'], data: {
  'stack-a:responseTargetIds': JSON.stringify(['same-a', 'secret', 'hand']),
  'stack-b:responseTargetIds': JSON.stringify(['same-b']),
} })
prompt.value = targetPrompt(); await next()
assert.deepEqual(highlights(), ['same-a', 'same-b', 'secret'], 'expanded response prompt keeps all declared battlefield targets highlighted')
minimized.value = true; await next()
assert.deepEqual(highlights(), ['same-a', 'same-b', 'secret'], 'minimizing does not change the authoritative targets')
selected.value = ['stack-b']; await next()
assert.deepEqual(highlights(), ['same-b'], 'same-name cards must be distinguished by instance')
selected.value = []; await next()
assert.deepEqual(highlights(), ['same-a', 'same-b', 'secret'], 'deselect restores the current response union')
minimized.value = false; await next()
assert.deepEqual(highlights(), ['same-a', 'same-b', 'secret'], 'restoring the prompt must not clear target highlights')
minimized.value = true; selected.value = ['stack-b']; await next()
prompt.value = targetPrompt('p2'); await next()
assert.equal(minimized.value, false); assert.deepEqual(selected.value, []); assert.deepEqual(highlights(), ['same-a', 'same-b', 'secret'])
prompt.value = { promptId: 'fee', kind: 'effect-decision', data: { responseTargetIds: '["same-a"]' } }; await next()
assert.deepEqual(highlights(), ['same-a'], 'follow-up response payment keeps the bound target while expanded')
minimized.value = true; await next(); assert.deepEqual(highlights(), ['same-a'])
props.game.players[0].field[0][0] = null; await next(); assert.deepEqual(highlights(), [], 'a target leaving the battlefield stops highlighting without replacement')
prompt.value.data.responseTargetIds = '{broken'; await next(); assert.deepEqual(highlights(), [])
prompt.value = { promptId: 'ordinary-target', kind: 'field-target', validChoices: ['same-a', 'same-b'], data: {} }; await next()
selected.value = ['same-b', 'hand', 'secret']; await next()
assert.deepEqual(highlights(), ['same-b'], 'ordinary selected targets only retain valid choices that are still on the battlefield')
prompt.value = { promptId: 'morale-response', kind: 'response', validChoices: ['pass'], data: {
  responseTargetIds: JSON.stringify(['morale-b', 'hand']),
} }; await next()
assert.deepEqual(highlights(), ['morale-b'], 'only the selected public morale instance is highlighted among identical resources')
minimized.value = true; await next(); assert.deepEqual(highlights(), ['morale-b'])
minimized.value = false; await next(); assert.deepEqual(highlights(), ['morale-b'])
props.game.players[0].morale.splice(1, 1); await next()
assert.deepEqual(highlights(), [], 'a morale target leaving its public zone clears the highlight')
prompt.value.data.responseTargetIds = JSON.stringify(['enemy-morale']); await next()
assert.deepEqual(highlights(), ['enemy-morale'], 'the opponent resource uses the same public-instance projection')
prompt.value = null; await next(); assert.deepEqual(highlights(), [])
unmount.forEach(fn => fn()); scope.stop(); assert.deepEqual(highlights(), [])

const mat = readFileSync(new URL('../src/l12/game/PlayerMat.vue', import.meta.url), 'utf8')
const board = readFileSync(new URL('../src/l12/game/GameBoard.vue', import.meta.url), 'utf8')
const guidance = mat.match(/const actionGuidanceActive = computed\(\(\) => Boolean\([\s\S]*?\n\)\)/)?.[0]
assert.ok(guidance, 'E2 presentation-only guidance block must be identifiable')
assert.match(guidance, /\|\| props\.responseTargetIds\?\.length,/, 'response targets may activate the visual guidance only')
assert.equal((mat.replace(guidance, '').match(/responseTargetIds/g) ?? []).length, 3,
  'outside presentation-only guidance, highlight prop binds battlefield and morale visuals without granting permission')
assert.match(mat, /return Boolean\(card\?\.instanceId && props\.responseTargetIds\?\.includes\(card\.instanceId\)\)/,
  'response highlight must require a real instance while allowing a covered battlefield target')
assert.match(mat, /'response-target': responseTargetIds\?\.includes\(morale\.instanceId\)/,
  'morale response highlight must require the exact selected public instance')
assert.equal((board.match(/:response-target-ids="responseTargetIds"/g) ?? []).length, 2,
  'both battlefield halves must keep response targets while the prompt is expanded or minimized')
assert.equal((board.match(/@graveyard="graveyardInspectionAllowed && \(graveyardPlayer = \$event\)"/g) ?? []).length, 2,
  'both public graveyards must share the read-only inspection gate')
assert.match(board, /graveyardInspectionAllowed = computed\(\(\) => !\(props\.game\.prompts\?\.length \?\? 0\) \|\| inspectionLayerMinimized\.value\)/,
  'passive opponent waiting must not block inspection; an owned prompt still requires minimization')
assert.match(board, /:inspection-only="hasBlockingPrompt"/,
  'graveyard opened during a prompt must expose information without enabling grave abilities')
// User decision 2026-12-03: the inspector only blocks presentations while a real modal
// is open (graveyard / master / prompt modal), not merely because a card is focused.
{
  const start = board.indexOf('const modalInspectorVisible = computed(')
  const end = board.indexOf('const modalPresentationPaused = computed(', start)
  assert(start > 0 && end > start)
  const state = {
    computed, mobileLandscapeViewport: ref(false), inspectorFocusCard: ref({}), activeCounter: ref(null),
    graveyardPlayer: ref(null), masterPlayerIndex: ref(null), graveyardFolded: ref(false), masterFolded: ref(false), visiblePromptModal: ref(false), presentationPrompts: ref([]), promptOverlayRef: ref(null),
  }
  const inspect = new Function(...Object.keys(state),
    ts.transpile(board.slice(board.indexOf('const viewingMaster ='),board.indexOf('const boardTargetIds =')) + board.slice(start,end),{target:ts.ScriptTarget.ES2022}) + '\nreturn modalInspectorVisible')(...Object.values(state))
  assert.equal(inspect.value, false, 'a focused card alone must never block animations')
  state.visiblePromptModal.value = true
  for(const kind of ['response','search','library-search']) {
    state.presentationPrompts.value = [{kind}]
    assert.equal(inspect.value, kind === 'response', 'keep the library grid clear of the prior hover')
  }
  state.presentationPrompts.value = [{kind:'optional-card'}]
  state.promptOverlayRef.value = {libraryVisible:true}
  assert.equal(inspect.value, false, 'optional library selection owns the full board')
  state.promptOverlayRef.value.libraryVisible = false
  assert.equal(inspect.value, true, 'ordinary optional-card prompts retain the inspector')
  state.promptOverlayRef.value = null
  state.presentationPrompts.value = [{kind:'library-search'}]
  for (const dialog of [state.graveyardPlayer, state.masterPlayerIndex]) {
    dialog.value = 0
    assert.equal(inspect.value, true, 'opening a separate inspection dialog must still show card details')
    const folded = dialog === state.graveyardPlayer ? state.graveyardFolded : state.masterFolded
    folded.value = true
    assert.equal(inspect.value, false, 'a folded inspector no longer pauses the table')
    folded.value = false
    dialog.value = null
  }
}
const graveyard = readFileSync(new URL('../src/l12/game/GraveyardOverlay.vue', import.meta.url), 'utf8')
assert.match(graveyard, /if \(props\.inspectionOnly\) return/)
const playerCopy = readFileSync(new URL('../src/l12/game/promptPlayerCopy.ts', import.meta.url), 'utf8')
assert.match(source, /promptSituationCopy\(prompt.value\)/)
assert.match(playerCopy, /const context = prompt.data\?\.responseContext\?\.trim\(\)/)
console.log('Response-target highlights and minimized-prompt public graveyard inspection passed')
