import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'

// Icon-only buttons need an accessible name.  Text buttons are fine; a button whose
// only content is a glyph (×, —, +, ‹, ›, ◆ …) and that has neither aria-label nor
// title is unreadable to screen readers and ambiguous for voice control.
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
      if (!/^[\u00d7\u2013\u2014+\-\u2039\u203a\u2190\u2192\u25c6\u25b2\u25bc\u00b7\u2026•·]+$/.test(inner)) continue
      if (/aria-label|title=/.test(attrs)) continue
      offenders.push(rel + ' :: ' + inner + ' :: ' + attrs.trim().slice(0, 60))
    }
  }
}
walk(join(root, 'src/l12'))
console.log(JSON.stringify({ count: offenders.length, offenders: offenders.slice(0, 20) }, null, 1))
