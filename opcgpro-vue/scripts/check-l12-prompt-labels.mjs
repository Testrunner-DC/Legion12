import { readFileSync, readdirSync, existsSync } from 'node:fs'
import { resolve } from 'node:path'

// Every prompt kind the server can emit needs a player-facing Chinese label.
// The battle UI used to print the raw kind ("active-target", "hand-card") above
// the prompt title, so this cross-repository guard keeps the two lists in sync.
const root = resolve(import.meta.dirname, '..')
const vocab = readFileSync(resolve(root, 'src/l12/game/promptVocabulary.ts'), 'utf8')
const kindBlock = vocab.slice(vocab.indexOf('PROMPT_KIND_LABELS'), vocab.indexOf('export function promptKindLabel'))
const labels = new Set([...kindBlock.matchAll(/^\s*'?([a-z][a-z0-9-]*)'?:/gm)].map(m => m[1]))

const serverRoot = resolve(root, '../服务端WebSocket')
if (!existsSync(serverRoot)) {
  console.warn('Prompt label check skipped: 服务端WebSocket not present in this checkout')
  process.exit(0)
}

const serverKinds = new Set()
const walk = (dir) => {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const full = resolve(dir, entry.name)
    if (entry.isDirectory()) { walk(full); continue }
    if (!entry.name.endsWith('.cs')) continue
    const text = readFileSync(full, 'utf8')
    for (const match of text.matchAll(/Kind\s*=\s*"([a-z][a-z0-9-]+)"/g)) serverKinds.add(match[1])
  }
}
walk(serverRoot)

const missing = [...serverKinds].filter(kind => !labels.has(kind)).sort()
if (missing.length) {
  console.error('Prompt kinds without a player-facing label: ' + missing.join(', '))
  process.exit(1)
}
// One decline word for the rule-level skip choice, everywhere it is rendered.
const board = readFileSync(resolve(root, 'src/l12/game/GameBoard.vue'), 'utf8')
const prompt = readFileSync(resolve(root, 'src/l12/game/PromptOverlay.vue'), 'utf8')
const decline = []
if (!/cardInstanceIds: \['skip'\] \}\)">不发动<\/button>/.test(board)) decline.push('GameBoard slot prompt skip label')
if (!/resolveChoice\('skip'\)">不发动<\/button>/.test(prompt)) decline.push('PromptOverlay skip label')
if (/resolveChoice\('skip'\)">不加入手牌/.test(prompt)) decline.push('PromptOverlay still shows 不加入手牌')
if (decline.length) {
  console.error('Decline wording drift: ' + decline.join(', '))
  process.exit(1)
}

console.log(`Prompt label coverage passed: ${serverKinds.size} server kinds all have Chinese labels; decline wording unified.`)
