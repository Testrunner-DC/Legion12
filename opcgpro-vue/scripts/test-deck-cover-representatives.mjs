import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import ts from 'typescript'

const root = path.resolve(import.meta.dirname, '..')
const read = relative => fs.readFileSync(path.join(root, relative), 'utf8')
const decks = read('src/l12/decks.ts')
const platform = read('src/l12/platform.ts')

// Exercise both read-after-write and normal cached-directory reads. A
// character window could miss the split paths or match a neighbouring API.
const tree = ts.createSourceFile('decks.ts', decks, ts.ScriptTarget.Latest, true)
for (const name of ['loadPrivateDeckSummaryPage', 'refreshPrivateDeckSummary']) {
  const fn = tree.statements.find(node => ts.isFunctionDeclaration(node) && node.name?.text === name)
  assert.ok(fn?.body, name)
  const calls = []
  function visit(node) {
    if (ts.isCallExpression(node) && node.expression.getText(tree) === 'platformRequest'
      && node.arguments[0]?.getText(tree) === 'privateDeckSummaryRequestPath(query)') calls.push(node)
    ts.forEachChild(node, visit)
  }
  visit(fn.body)
  assert.equal(calls.length, 1, name)
  const options = calls[0].arguments[1]
  assert.ok(options && ts.isObjectLiteralExpression(options))
  const headers = options.properties.find(prop => ts.isPropertyAssignment(prop) && prop.name.getText(tree) === 'headers')
  assert.equal(headers?.initializer.getText(tree), 'getRepresentativeDeckRequestHeaders()', name)
}
assert.match(platform, /deckLibraryApi[\s\S]{0,500}getRepresentativeDeckRequestHeaders\(\)/)
for (const file of [
  'src/l12/SavedDeckSelector.vue',
  'src/l12/site/BattleHubPage.vue',
  'src/l12/site/SandboxPage.vue',
]) {
  const source = read(file)
  assert.match(source, /cover-card-ids="[^"]*representativeCardIds/, `${file} must pass representative IDs to DeckCover`)
}
assert.match(read('src/l12/L12DeckEditor.vue'), /savedDeckCoverIds[\s\S]*representativeCardIds/)
assert.match(read('src/l12/site/DeckLibraryPage.vue'), /:cover-card-ids="deck\.coverCardIds"/)
assert.match(read('src/l12/site/PublicDeckPicker.vue'), /:cover-card-ids="deck\.coverCardIds"/)
console.log('Deck representative cover paths passed: private summaries negotiate v2 and ranked/friendly/sandbox/library selectors pass selected IDs.')
