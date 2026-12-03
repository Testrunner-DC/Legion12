import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'

// Icon-only buttons must carry an accessible name (aria-label or title).  A button
// whose only content is a glyph is silent to screen readers and ambiguous for voice
// control, and there are enough of them that this needs a standing guard.
const root = process.cwd()
const offenders = []
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!name.endsWith('.vue')) continue
    const src = readFileSync(full, 'utf8')
    const rel = relative(root, full).replace(/\\/g, '/')
    for (const m of src.matchAll(/<button\b([^>]*)>([\s\S]*?)<\/button>/g)) {
      const attrs = m[1]
      const inner = m[2].replace(/<[^>]*>/g, '').trim()
      if (!inner || inner.length > 3) continue
      if (!/^[\u00d7\u2013\u2014+\-\u2039\u203a\u2190\u2192\u25c6\u25b2\u25bc\u00b7\u2026]+$/.test(inner)) continue
      if (/aria-label|title=/.test(attrs)) continue
      offenders.push(rel + ' :: ' + inner)
    }
  }
}
walk(join(root, 'src/l12'))
if (offenders.length) {
  console.error('Icon-only buttons without an accessible name:')
  for (const o of offenders.slice(0, 20)) console.error(' - ' + o)
  process.exit(1)
}
console.log('Icon button contract passed: every glyph-only button has an accessible name.')
