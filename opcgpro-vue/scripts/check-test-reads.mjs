import assert from 'node:assert/strict'
import fs from 'node:fs'
import ts from 'typescript'
import { fileURLToPath } from 'node:url'

// A floor for test migration, not proof of behavior. Classify literal paths
// only. Computed paths and helper-mediated reads need separate review.
function classify(source) {
  const ast = ts.createSourceFile('test.mjs', source, ts.ScriptTarget.Latest, true)
  const counts = { direct:0, data:0, other:0 }
  function visit(node) {
    if (ts.isCallExpression(node)) {
      const callee = node.expression
      if (['readFile','readFileSync'].includes(callee.name?.text ?? callee.text)) {
        const tokens = []
        function collect(child) {
          if (ts.isStringLiteralLike(child)) tokens.push(child.text)
          ts.forEachChild(child, collect)
        }
        if (node.arguments[0]) collect(node.arguments[0])
        const path = tokens.join('/').replaceAll('\\','/')
        if (/(^|\/)src\/.*\.(vue|[cm]?[jt]sx?)$/.test(path)) counts.direct++
        else if (/\.(json|png|webp|csv|svg|jpe?g)$/.test(path)) counts.data++
        else counts.other++
      }
    }
    ts.forEachChild(node, visit)
  }
  visit(ast)
  return counts
}
assert.deepEqual(classify("fs.readFileSync(new URL('../src/Panel.vue', import.meta.url));readFile(join(root,'src','action.ts'));readFile('src/data.json');readFile(path)"), {direct:2, data:1, other:1})
const root = new URL('./', import.meta.url)
const budget = new URL('test-source-reads.json', root)
const tests = fs.readdirSync(root).filter(name => /^test-.*\.mjs$/.test(name)).sort()
const direct = {}
let data = 0, other = 0
for (const name of tests) {
  const counts = classify(fs.readFileSync(new URL(name, root),'utf8'))
  if (counts.direct) direct[name] = counts.direct
  data += counts.data
  other += counts.other
}
if (process.argv[1] === fileURLToPath(import.meta.url) && process.argv.includes('--report')) {
  console.log(JSON.stringify(direct, null, 2))
} else {
  const baseline = JSON.parse(fs.readFileSync(budget,'utf8'))
  assert.deepEqual(direct, baseline, 'Replace added implementation reads with behavior tests. Lower the per-test budget after migration.')
  console.log('Test reads:', tests.length, 'tests,', Object.keys(direct).length,'direct readers,',data,'data reads,',other,'other or computed')
}
