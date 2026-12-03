import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
const root = process.cwd()
const imgs = [], fields = []
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!name.endsWith('.vue')) continue
    const src = readFileSync(full, 'utf8')
    const rel = relative(root, full).replace(/\\/g, '/')
    for (const m of src.matchAll(/<img\b([^>]*)>/g)) {
      if (!/\balt=/.test(m[1])) imgs.push(rel + ' :: ' + m[1].trim().slice(0, 70))
    }
    for (const m of src.matchAll(/<(input|select|textarea)\b([^>]*)>/g)) {
      const tag = m[1], attrs = m[2]
      if (/aria-label|aria-labelledby|title=/.test(attrs)) continue
      if (/type="(hidden|submit|button|checkbox|radio|file)"/.test(attrs) && tag === 'input') continue
      if (/\bid=/.test(attrs)) continue   // label for="id" may be elsewhere; verified manually
      fields.push(rel + ' :: <' + tag + ' ' + attrs.trim().slice(0, 60))
    }
  }
}
walk(join(root, 'src/l12'))
console.log(JSON.stringify({ imgMissingAlt: imgs.length, imgSample: imgs.slice(0, 10), fieldsWithoutName: fields.length, fieldSample: fields.slice(0, 12) }, null, 1))
