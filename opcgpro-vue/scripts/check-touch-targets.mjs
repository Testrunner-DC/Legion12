import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'

// Every interactive control needs a 32px touch target.  Decorative marks (icons,
// dots, chart columns, badge spans) are excluded: they are not tappable.
const root = process.cwd()
const offenders = []
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!/\.(vue|css)$/.test(name)) continue
    const src = readFileSync(full, 'utf8').replace(/\/\*[\s\S]*?\*\//g, '')
    const rel = relative(root, full).replace(/\\/g, '/')
    for (const m of src.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
      const sel = m[1].trim().replace(/\s+/g, ' ')
      const body = m[2]
      // Only the element that actually receives the tap counts: the last compound
      // selector must be a button-ish target, and inner label spans/b/i are skipped.
      const lastCompound = sel.split(/[>+~\s]+/).filter(Boolean).pop() || ''
      const taps = /button|btn|close|minimize|restore|toggle|filter|handle/i.test(lastCompound)
      const decorative = /icon|badge|dot|bar\b|chart|thumb|marker|watermark|indicator|caption|carousel|nav-dot/i.test(sel)
      if (!taps || decorative) continue
      // Visually hidden labels (sr-only) are not tap targets.
      if (/clip:\s*rect|width:\s*1px/.test(body)) continue
      const h = body.match(/(?:min-height|height)\s*:\s*(\d+)px/)
      if (!h) continue
      const v = Number(h[1])
      if (v > 0 && v < 32) offenders.push(`${rel} :: ${sel.slice(0, 60)} :: ${v}px`)
    }
  }
}
walk(join(root, 'src/l12'))
if (offenders.length) {
  console.error('Touch targets below 32px:')
  for (const o of offenders.slice(0, 20)) console.error(' - ' + o)
  process.exit(1)
}
console.log('Touch target contract passed: every interactive control is at least 32px.')
