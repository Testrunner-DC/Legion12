import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

// The battle Teleport host carries every full-screen battle overlay.  Page-level
// chrome rendered at z-index 30/40 was therefore painted underneath an open
// prompt: the connection-lost toast was invisible and the result screen could be
// covered.  This guard keeps the three page-level layers on one documented scale.
const root = resolve(import.meta.dirname, '..')
const read = path => readFileSync(resolve(root, path), 'utf8')
const style = read('src/style.css')
const viewportCss = read('src/l12/mobileViewport.css')

const failures = []
const check = (condition, message) => { if (!condition) failures.push(message) }
const token = name => Number(style.match(new RegExp('--l12-z-' + name + ':\\s*(\\d+)'))?.[1] ?? NaN)

const host = token('battle-host')
const toast = token('toast')
const result = token('result')
check(Number.isFinite(host) && Number.isFinite(toast) && Number.isFinite(result),
  'style.css must define --l12-z-battle-host, --l12-z-toast and --l12-z-result')
check(toast > host, `the toast layer must sit above the battle host (toast=${toast}, host=${host})`)
check(result > toast, `the result screen must sit above the toast (result=${result}, toast=${toast})`)

const toastRule = style.match(/\.toast\{[^}]*\}/)?.[0] ?? ''
const resultRule = style.match(/\.game-over\{[^}]*\}/)?.[0] ?? ''
assert.ok(toastRule && resultRule, 'the .toast and .game-over rules must exist')
check(toastRule.includes('z-index:var(--l12-z-toast'), 'the toast must use the shared toast token')
check(resultRule.includes('z-index:var(--l12-z-result'), 'the result screen must use the shared result token')
check(!/(?:^|[;{])z-index:\s*30(?:[;}])/.test(toastRule), 'the toast must not fall back to z-index 30')
check(!/(?:^|[;{])z-index:\s*40(?:[;}])/.test(resultRule), 'the result screen must not fall back to z-index 40')

const hostRule = viewportCss.match(/#l12-landscape-teleports\s*\{[^}]*\}/)?.[0] ?? ''
check(hostRule.includes('z-index:var(--l12-z-battle-host'), 'the battle Teleport host must use the shared host token')

if (failures.length) {
  console.error('Battle page-chrome layer failures:')
  for (const failure of failures) console.error(' - ' + failure)
  process.exit(1)
}
console.log(`Battle page-chrome layers passed: host=${host} < toast=${toast} < result=${result}, all via tokens.`)
