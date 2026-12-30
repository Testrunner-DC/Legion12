// Inline the real catalog corrections in tests which import decks.ts from a data URL.
import { readFileSync } from 'node:fs'
import ts from 'typescript'

const read = file => readFileSync(new URL('../src/l12/data/' + file, import.meta.url), 'utf8')
const source = read('currentCardEffects.ts').replace(/^import amendments .*$/m,
  () => 'const amendments = ' + read('currentCardEffects.json'))
const code = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText
export const effectsUrl = 'data:text/javascript;base64,' + Buffer.from(code).toString('base64')
