import { readFileSync } from 'node:fs'
const files = ['src/l12/game/GameBoard.mobile.css', 'src/l12/game/MobileBattleDock.css']
const out = []
for (const f of files) {
  const src = readFileSync(f, 'utf8')
  for (const m of src.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
    const body = m[2]
    for (const d of body.matchAll(/font-size\s*:\s*([^;}]+)/g)) {
      const v = d[1].trim()
      if (!/^\d+(?:\.\d+)?px$/.test(v)) continue
      if (Number(parseFloat(v)) >= 11) continue
      const sel = m[1].trim().replace(/\s+/g, ' ').split(',')[0].trim()
      if (!sel || sel.startsWith('@') || sel.includes(':deep(')) continue
      out.push({ sel, size: v, file: f.split('/').pop() })
    }
  }
}
const uniq = [...new Map(out.map(o => [o.sel, o])).values()]
console.log(JSON.stringify(uniq.slice(0, 24)))
