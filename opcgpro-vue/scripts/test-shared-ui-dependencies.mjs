import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
import { references } from './module-graph.mjs'

// Shared helpers receive decisions, network access and page state from their callers.
// Inspect runtime import syntax so type-only contracts do not become runtime dependencies.
const modules = new Map([
  ['game/board/matInteraction', []],
  ['game/board/promptSelection', []],
  ['game/board/inlineDecision', []],
  ['game/board/trialAbility', ['vue']],
  ['game/board/combatSelection', ['./inlineDecision']],
  ['game/board/paymentSelection', ['vue', './inlineDecision']],
  ['game/board/moraleDecision', ['./inlineDecision']],
  ['game/board/placementDraft', ['vue']],
  ['visibleResourceRead', []],
  ['game/authoritativeCardVisibility', []],
  ['dialogFocus', ['vue']],
  ['site/deckImagePreview', []],
  ['platformReadQuery', []],
  ['platformPlayerReads', []],
  ['publicArtProjection', []],
  ['gameReentry', []],
  ['platformSiteContentReads', ['./platformReadQuery.ts']],
  ['platformPublicTournamentReads', ['./platformReadQuery.ts']],
])

function runtimeImports(source) {
  // TypeScript may keep an empty import for side effects under verbatimModuleSyntax.
  const { outputText } = ts.transpileModule(source, {
    compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext, verbatimModuleSyntax: true },
  })
  return references('module.ts', outputText).map(([, id]) => id)
}
assert.deepEqual(runtimeImports("import type { T } from './state'; export type { T }"), [])
assert.deepEqual(runtimeImports("import { type T } from './sideEffect'"), ['./sideEffect'])
assert.deepEqual(runtimeImports("export * from './store'; import('../app'); require('./socket'); import(path)"),
  ['./store', '../app', './socket', null])
for (const [name, allowed] of modules) {
  const source = readFileSync(new URL('../src/l12/' + name + '.ts', import.meta.url), 'utf8')
  const unexpected = runtimeImports(source).filter(id => !allowed.includes(id))
  assert.deepEqual(unexpected, [], name + ' must not import application state or its callers')
}
console.log('Shared UI module dependency checks passed for ' + modules.size + ' modules')
