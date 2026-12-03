import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
const root = process.cwd()
const hits = {}
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!/\.(vue|css)$/.test(name)) continue
    const src = readFileSync(full, 'utf8')
    const rel = relative(root, full).replace(/\\/g, '/')
    for (const decl of src.matchAll(/font-size\s*:\s*([^;}]+)/g)) {
      const value = decl[1].trim()
      // Only bare px literals count: a clamp()/min()/max() floor is not a rendered size.
      if (/clamp\(|min\(|max\(|var\(/.test(value)) continue
      const m = value.match(/^(\d+(?:\.\d+)?)px$/)
      if (!m) continue
      const v = Number(m[1])
      if (v > 0 && v < 11) (hits[rel] ||= []).push(v)
    }
  }
}
walk(join(root, 'src/l12'))
const summary = Object.entries(hits).map(([f, v]) => [f, v.length, Math.min(...v)]).sort((a, b) => b[1] - a[1])
console.log(JSON.stringify({ files: summary.length, total: summary.reduce((n, r) => n + r[1], 0), list: summary.map(([f, c, min]) => f + '  x' + c + '  min=' + min + 'px') }, null, 1))
