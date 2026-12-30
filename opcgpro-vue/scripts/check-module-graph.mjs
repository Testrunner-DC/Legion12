import assert from 'node:assert/strict'
import { transformWithOxc } from 'vite'
import { fileURLToPath } from 'node:url'
import { inventory, projectInventory, references, stagedInventory } from './module-graph.mjs'

const sample = {
  'opcgpro-vue/src/a.ts': "export { b } from '@/b.vue'",
  'opcgpro-vue/src/b.vue': '<script setup lang="ts">import type { A } from "./a"; import("./a")</script>',
  'opcgpro-vue/src/c.ts': 'import { type B } from "./b.vue"; import("./missing"); import(variable)',
  'one/app.csproj': '<ProjectReference Include="../two/lib.csproj" />',
  'two/lib.csproj': '<ProjectReference Include="..\\one\\app.csproj" />',
}
const scan = () => inventory(Object.keys(sample), name => sample[name])
const initial = scan()
assert.equal(initial.eager.length, 2)
assert.ok(initial.eager.every(edge => edge.includes('.csproj')))
assert.equal(initial.includingLazy.length, 4)
assert.deepEqual(initial.unresolved, [['opcgpro-vue/src/c.ts', './missing']])
assert.deepEqual(initial.computed, ['opcgpro-vue/src/c.ts'])
sample['opcgpro-vue/src/b.vue'] = '<script setup>import "./a"</script>'
assert.equal(scan().eager.length, 4)

// Named type imports retain module evaluation in this project's verbatim mode.
const sourcePath = fileURLToPath(new URL('../src/l12/probe.ts', import.meta.url))
for (const keyword of ['import', 'export']) {
  for (const form of ['type { T }', '{ type T }', '{ type U, type V }', '{ type U, V }', '{}', '{ T }']) {
    const input = keyword + ' ' + form + " from './b'"
    const { code } = await transformWithOxc(input, sourcePath, {})
    assert.deepEqual(references('probe.ts', input), references('probe.ts', code), input)
  }
}
const sideEffects = {
  'opcgpro-vue/src/a.ts': "import { type B } from './b'",
  'opcgpro-vue/src/b.ts': "import './a'; export type B = string",
}
const checkCycle = () => inventory(Object.keys(sideEffects), name => sideEffects[name]).eager
assert.equal(checkCycle().length, 2)
sideEffects['opcgpro-vue/src/a.ts'] = "import type { B } from './b'"
assert.equal(checkCycle().length, 0)
sideEffects['opcgpro-vue/src/a.ts'] = "export { type B } from './b'"
assert.equal(checkCycle().length, 0)
sideEffects['opcgpro-vue/src/a.ts'] = "export type { B } from './b'"
assert.equal(checkCycle().length, 0)

// An isolated build has the actual frontend and a commit-bound project list.
const release = 'opcgpro-vue/src/l12/site/generatedPlayerRelease.ts'
const original = { ...sample, [release]: 'export const notes = []' }
const staged = Object.keys(original).filter(file => file.startsWith('opcgpro-vue/src/'))
const stagedGraph = (list, changes = {}) => stagedInventory(Object.keys(original), list,
  name => original[name], name => changes[name] ?? original[name])
assert.deepEqual(stagedGraph(staged), inventory(Object.keys(original), name => original[name]))
assert.throws(() => stagedGraph(staged.slice(1)), /Missing staged/)
assert.throws(() => stagedGraph([...staged, 'opcgpro-vue/src/extra.ts']), /Unexpected staged/)
assert.throws(() => stagedGraph(staged, { [staged[0]]: 'export {}' }), /Changed staged/)
assert.ok(stagedGraph(staged, { [release]: 'import "./absent"' }).unresolved.some(([name]) => name === release))


// Runtime dependencies only. Type-only imports are checked against Vite above.
const feature = 'opcgpro-vue/src/l12/'
const forbidden = [
  [/^i18n\//, /^(game\/|site\/|net\.|platform|decks\.)/],
  [/^game\/board\//, /^(net\.|platform|site\/|game\/(GameBoard|PromptOverlay)\.vue)/],
  [/^game\/(GraveyardSelectionPanel|LibraryOrder|LibrarySearch)\.vue$/, /^(net\.|platform)/],
  [/^platform[^/]*\.ts$/, /^(site\/|game\/|GamePage\.vue$)/],
]
function violations(graph) {
  return graph.edges.filter(([from, to]) => from.startsWith(feature) && to.startsWith(feature)
    && forbidden.some(([a,b]) => a.test(from.slice(feature.length)) && b.test(to.slice(feature.length))))
}
const forbiddenFixture = {
  [feature + 'game/board/choice.ts']: "export * from '../../net'; import('@/l12/platform'); import type { T } from '../../site/T'",
  [feature + 'site/T.ts']: 'export type T = string',
  [feature + 'net.ts']: '', [feature + 'platform.ts']: '',
  [feature + 'game/Bad.vue']: '<script setup>send({type:"resolvePrompt"})</script>',
}
const negative = inventory(Object.keys(forbiddenFixture), file => forbiddenFixture[file])
assert.equal(violations(negative).length, 2)
assert.deepEqual(negative.answers, [feature + 'game/Bad.vue'])
const graph = projectInventory()
assert.deepEqual(violations(graph), [], 'Move the operation to the owner of state or transport')
assert.deepEqual(graph.answers, [feature + 'game/board/inlineDecision.ts'], 'Use withPromptBinding to answer a prompt')
assert.ok(graph.nodes.some(node => node.endsWith('/GameBoard.vue')))
assert.ok(graph.edges.some(([, , kind]) => kind === 'project'))
assert.deepEqual(graph.unresolved, [], 'Check local module resolution or a missing project reference')
assert.deepEqual(graph.eager, [], 'Static imports and project references must remain acyclic')
const lazy = graph.edges.filter(([, , kind]) => kind === 'dynamic')
const cyclic = new Set(graph.includingLazy)
const returning = lazy.filter(([from, to]) => cyclic.has(from + ' -> ' + to))
assert.deepEqual(returning, [], 'Lazy imports must not reconnect modules to their callers')
console.log('Module graph:', graph.nodes.length, 'nodes,', graph.edges.length, 'references, 0 eager cycles,',
  returning.length, 'of', lazy.length, 'lazy references on return paths,', graph.computed.length, 'computed paths')
