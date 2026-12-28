import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'

// Shared helpers receive decisions, network access and page state from their callers.
// Inspect emitted imports so type-only contracts do not become runtime dependencies.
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
  ['gameReentry', []],
  ['platformSiteContentReads', ['./platformReadQuery.ts']],
  ['platformPublicTournamentReads', ['./platformReadQuery.ts']],
])

function runtimeImports(source) {
  const { outputText } = ts.transpileModule(source, {
    compilerOptions: { target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.ESNext, verbatimModuleSyntax: true },
  })
  return ts.preProcessFile(outputText, true, true).importedFiles.map(file => file.fileName)
}
for (const [name, allowed] of modules) {
  const source = readFileSync(new URL('../src/l12/' + name + '.ts', import.meta.url), 'utf8')
  const unexpected = runtimeImports(source).filter(id => !allowed.includes(id))
  assert.deepEqual(unexpected, [], name + ' must not import application state or its callers')
}
console.log('Shared UI module dependency checks passed for ' + modules.size + ' modules')
