import assert from 'node:assert/strict'
import { inventory, projectInventory } from './module-graph.mjs'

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

const graph = projectInventory()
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
