import assert from 'node:assert/strict'
import fs from 'node:fs'
import ts from 'typescript'

const source = fs.readFileSync(new URL('../src/l12/L12DeckEditor.vue', import.meta.url), 'utf8').replaceAll('\r\n', '\n')
const handler = source.match(/function setMobilePane\(next: 'pool' \| 'deck' \| 'insights'\) \{([\s\S]*?)\n\}/)?.[1]
assert.ok(handler, 'Test the actual editor handler, not a second navigation implementation')
const run = new Function('next', 'workspace', 'mobilePane', 'setWorkspace', handler)
let checks = 0
for (const current of ['gallery', 'stats', 'hand', 'content']) {
  for (const next of ['pool', 'deck', 'insights']) {
    const workspace = { value: current }, mobilePane = { value: 'pool' }, calls = []
    run(next, workspace, mobilePane, value => { calls.push(value); workspace.value = value; mobilePane.value = value === 'gallery' ? 'pool' : 'insights' })
    const expected = next === 'pool' ? 'gallery' : next === 'deck' ? current : ['stats', 'hand'].includes(current) ? current : 'stats'
    assert.equal(workspace.value, expected, `${current} -> ${next} selects the correct workspace`)
    assert.equal(mobilePane.value, next, `${current} -> ${next} selects the correct pane`)
    if (next === 'insights' && !['stats', 'hand'].includes(current)) assert.deepEqual(calls, ['stats'], 'Use the shared workspace setter for entry normalization')
    checks++
  }
}
console.log(`Deck editor workspace transitions passed: ${checks} actual-handler cases; public content cannot retain the insights entry, selected statistics/hand are preserved.`)

// Exercise the component's real scroll handler. Browser geometry and hit tests
// are covered by the paired portrait and landscape acceptance runs.
const scrollSource = source.match(/function clearFilterRecall\(\)[\s\S]*?\n}\n(?=watch\(\[catalogTab)/)?.[0]
assert.ok(scrollSource)
const handlerJs = ts.transpileModule(scrollSource, { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
const makeScroll = new Function('root', 'state', `
  let previousPoolTop = 0, poolScrollDistance = 0
  const { mobilePane, workspace, poolSelectorOpen, editorModalOpen, recallFilters } = state
  const poolFilters = { value: { querySelector: () => state.focused } }
  const window = { innerWidth: 390, innerHeight: 844 }
  const shouldOpenDeckEditorCardDetail = () => state.mobile
  const poolScrollRoot = () => root
  ${handlerJs}
  return onPoolScroll
`)
const root = { clientHeight: 400, scrollHeight: 1400, scrollTop: 0 }
const state = { mobile: true, focused: false, mobilePane: {value:'pool'}, workspace: {value:'gallery'},
  poolSelectorOpen: {value:false}, editorModalOpen: {value:false}, recallFilters: {value:false} }
const onScroll = makeScroll(root, state)
function scroll(top, expected, target = root) {
  root.scrollTop = top
  onScroll({ currentTarget: target })
  assert.equal(state.recallFilters.value, expected, 'scroll at ' + top)
}
scroll(1200, false)
scroll(990, false) // rubber band at bottom
scroll(976, false)
scroll(965, true)
scroll(978, true)
state.poolSelectorOpen.value = true
scroll(1000, true)
state.poolSelectorOpen.value = false
scroll(925, true)
state.focused = true
scroll(970, true)
state.focused = false
scroll(995, false)
scroll(870, false, {})
scroll(870, true)
scroll(-5, false)
state.mobile = false
scroll(620, false)
scroll(500, false)
console.log('Deck editor filter recall: gestures, overscroll, focus, chooser and scroll ownership passed.')
