import { readFileSync } from 'node:fs'
import { readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
const root = process.cwd()
const missing = []
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!name.endsWith('.vue')) continue
    const src = readFileSync(full, 'utf8')
    if (!src.includes('role="dialog"')) continue
    const rel = relative(root, full).replace(/\\/g, '/')
    const helper = /from '[^']*bugFeedbackEntry'/.test(src) && src.includes('handleDialogKeydown')
    const local = /addEventListener\('keydown'/.test(src) && /event\.key (?:===|!==) 'Escape'/.test(src)
    // Vue's .esc key modifier is an equivalent keyboard exit.
    const modifier = /@keydown(?:\.[a-z]+\.)*\.esc|@keydown\.esc/.test(src)
    if (!helper && !local && !modifier) missing.push(rel)
  }
}
walk(join(root, 'src/l12'))
console.log(JSON.stringify({ missing, count: missing.length }, null, 1))
