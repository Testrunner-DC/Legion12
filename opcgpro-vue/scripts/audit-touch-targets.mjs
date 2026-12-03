import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
const root = process.cwd()
const hits = []
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!/\.(vue|css)$/.test(name)) continue
    const src = readFileSync(full, 'utf8')
    const rel = relative(root, full).replace(/\\/g, '/')
    for (const m of src.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
      const sel = m[1].trim().replace(/\s+/g, ' ')
      const body = m[2]
      const control = /button|btn|tap|close|minimize|restore|tab|filter|toggle|arrow|handle/i.test(sel)
      const decorative = /icon|badge|dot|bar\b|chart|thumb|marker|watermark|indicator/i.test(sel)
      if (!control || decorative) continue
      const h = body.match(/(?:min-height|height)\s*:\s*(\d+)px/)
      if (!h) continue
      const v = Number(h[1])
      if (v > 0 && v < 32) hits.push({ file: rel, sel: sel.slice(0, 70), value: v })
    }
  }
}
walk(join(root, 'src/l12'))
const byFile = {}
for (const h of hits) (byFile[h.file] ||= []).push(h.value + 'px ' + h.sel)
console.log(JSON.stringify({ total: hits.length, files: Object.fromEntries(Object.entries(byFile).slice(0, 12)) }, null, 1))
