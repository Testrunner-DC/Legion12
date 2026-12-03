import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
const root = process.cwd()
const rows = []
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!/\.(vue|css)$/.test(name)) continue
    const src = readFileSync(full, 'utf8')
    const rel = relative(root, full).replace(/\\/g, '/')
    for (const m of src.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
      const sel = m[1].trim().replace(/\s+/g, ' ')
      if (!/mask|backdrop|overlay|scrim/i.test(sel)) continue
      const body = m[2]
      const bg = body.match(/background(?:-color)?\s*:\s*([^;}]+)/)
      const blur = body.match(/backdrop-filter\s*:\s*([^;}]+)/)
      if (!bg && !blur) continue
      const alpha = bg && /rgba\(([^)]+)\)/.test(bg[1]) ? (bg[1].match(/rgba\([^,]+,[^,]+,[^,]+,\s*([\d.]+)\)/) || [])[1] : null
      rows.push({ file: rel.split('/').pop(), sel: sel.split(',')[0].slice(0, 46), alpha, blur: blur ? blur[1].trim().slice(0, 22) : null })
    }
  }
}
walk(join(root, 'src/l12'))
const alphas = {}
for (const r of rows) if (r.alpha) alphas[r.alpha] = (alphas[r.alpha] || 0) + 1
const blurs = {}
for (const r of rows) if (r.blur) blurs[r.blur] = (blurs[r.blur] || 0) + 1
console.log(JSON.stringify({ total: rows.length, alphaValues: alphas, blurValues: blurs, sample: rows.slice(0, 10) }, null, 1))
