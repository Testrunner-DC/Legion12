// Run the actual Vue movement/lease helpers against a real DOM. No remote assets,
// private snapshots or server required. Only the synthetic stage is instrumented.
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import { parse } from '@vue/compiler-sfc'
import { chromium } from 'playwright'
import ts from 'typescript'

const root = path.resolve(import.meta.dirname, '..')
const profile = process.env.L12_BROWSER_PROFILE
assert.ok(profile && process.env.TEMP)
execFileSync(process.env.L12_PWSH || 'pwsh.exe', ['-NoProfile', '-Command',
  '. $env:L12_STORAGE_GUARD; @($env:L12_BROWSER_PROFILE,$env:TEMP) | ForEach-Object { Assert-L12GeneratedPath -Path $_ -Purpose "Movement observer QA" }'],
{ env: { ...process.env, L12_STORAGE_GUARD: path.resolve(root, '../ops/windows/L12GeneratedStorage.ps1') } })

const read = name => readFileSync(path.join(root, 'src/l12/game', name), 'utf8')
const setup = parse(read('ZoneMovementPresentationLayer.vue')).descriptor.scriptSetup.content
const tree = ts.createSourceFile('movement.ts', setup, ts.ScriptTarget.Latest, true, ts.ScriptKind.TS)
const helpers = ['cardElementInZone', 'attachmentElement', 'disasterDestinationElement', 'destinationElement',
  'authorityVisibilityElement', 'revealTarget', 'observeDestination', 'createDestinationObserver', 'coverTarget']
const declarations = tree.statements.filter(node =>
  ts.isFunctionDeclaration(node) ? helpers.includes(node.name?.text)
    : ts.isVariableStatement(node) && node.declarationList.declarations.some(d => d.name.getText(tree) === 'destinationObservers'))
assert.equal(declarations.filter(ts.isFunctionDeclaration).length, helpers.length)
const source = [read('authoritativeCardVisibility.ts'), ...declarations.map(node => node.getText(tree)),
  'Object.assign(window, {observeDestination, revealTarget, authorityVisibilityElement, coverTarget, authoritativeCardVisibilityLeaseCount})']
const js = ts.transpileModule(source.join('\n'), { compilerOptions: {
  target: ts.ScriptTarget.ES2022, module: ts.ModuleKind.CommonJS,
} }).outputText
const context = await chromium.launchPersistentContext(profile, { channel:'msedge', headless:true,
  args:['--disable-background-networking'] })
try {
  const page = context.pages()[0] ?? await context.newPage()
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.addScriptTag({ content:'const exports = {};\n' + js })
  const result = await page.evaluate(async () => {
    const check = (condition, reason) => { if (!condition) throw Error(reason) }
    const make = (parent, attribute, value = '') => {
      const node = document.createElement('div')
      if (attribute) node.setAttribute(attribute, value)
      parent.appendChild(node)
      return node
    }
    const stage = make(document.body, 'data-l12-game-stage')
    const field = make(stage, 'data-l12-zone', 'field')
    const outside = make(document.body, 'data-card-instance-id', 'u0')
    const deck = make(stage, 'data-l12-zone', 'library')
    const status = make(stage)
    for (let i = 0; i < 32; i++) {
      const row = make(stage)
      for (let child = 0; child < 5; child++) make(row)
    }
    // Place the animated slots after a long status/log subtree
    // to make the repeated board traversal measurable without a full match.
    for (let i = 0; i < 80; i++) {
      const entry = make(stage)
      for (let child = 0; child < 8; child++) make(entry)
    }
    stage.append(field, deck)
    const targets = Array.from({length: 24}, (_, i) => make(field, 'data-card-instance-id', 'u' + i))
    const NativeObserver = window.MutationObserver
    let attached = 0
    window.MutationObserver = class extends NativeObserver {
      observe(...args) { attached++; return super.observe(...args) }
      disconnect() { attached--; return super.disconnect() }
    }
    const flights = targets.slice(0, 6).map((_, i) => ({card:{instanceId:'u' + i},to:'field'}))
    const query = document.querySelector.bind(document)
    const all = document.querySelectorAll.bind(document)
    let scans = 0
    for (const [name, original] of [['querySelector',query],['querySelectorAll',all]]) {
      document[name] = selector => {
        if (selector.includes('[data-l12-game-stage] [data-card-instance-id')) scans++
        return original(selector)
      }
    }
    const show = movement => {
      const target = window.authorityVisibilityElement(movement)
      if (target instanceof HTMLElement) window.coverTarget(movement, target)
      window.observeDestination(movement)
    }
    const hidden = target => target.style.visibility === 'hidden'
    flights.forEach(show)
    const initial = scans
    flights.forEach(show)
    check(flights.every((_, i) => window.authoritativeCardVisibilityLeaseCount(targets[i]) === 1), 'duplicate ownership')
    check(!hidden(outside), 'outside board')
    check(attached === 1, 'one observer per stage')
    const turns = 120
    const times = []
    let total = 0
    for (let round = 0; round < 6; round++) {
      scans = 0
      const start = performance.now()
      for (let i = 0; i < turns; i++) {
        status.textContent = String(i)
        await Promise.resolve()
      }
      if (round > 0) times.push(performance.now() - start)
      total = scans
    }
    scans = 0
    const patchTimes = []
    for (let round = 0; round < 6; round++) {
      scans = 0
      const start = performance.now()
      for (let i = 0; i < turns; i++) {
        targets[15].setAttribute('data-card-instance-id', 'patch-' + i)
        await Promise.resolve()
      }
      if (round > 0) patchTimes.push(performance.now() - start)
    }
    const patchScans = scans
    const first = targets[0]
    const replacement = make(deck, 'data-card-instance-id', 'u0')
    first.setAttribute('data-card-instance-id', 'other')
    await Promise.resolve()
    check(hidden(replacement) && !hidden(first), 'same instance changed zone')
    first.setAttribute('data-card-instance-id', 'u0')
    await Promise.resolve()
    check(!hidden(replacement) && hidden(first), 'first physical match wins')
    const face = make(first, 'data-l12-authoritative-card-visibility-surface')
    await Promise.resolve()
    check(hidden(face) && !hidden(first), 'persistent face replaced')
    const special = {card:{instanceId:'missing'},to:'master',masterAnchorInstanceId:'anchor'}
    show(special)
    const master = make(make(stage, 'data-l12-zone', 'master'), 'data-card-instance-id','anchor')
    await Promise.resolve()
    check(hidden(master), 'late master anchor')
    window.revealTarget(special)
    check(!hidden(master), 'master release')
    flights.slice(1).forEach(window.revealTarget)
    check(targets.slice(1).every(node => !hidden(node)) && hidden(face), 'partial cancellation')
    const nextFace = make(first,'data-l12-authoritative-card-visibility-surface')
    face.remove()
    await Promise.resolve()
    check(!hidden(face) && hidden(nextFace), 'sole survivor still observes')
    window.revealTarget(flights[0])
    scans = 0
    status.textContent = 'done'
    await Promise.resolve()
    check(!hidden(nextFace) && !scans && attached === 0, 'last release did not disconnect')
    show(flights[0])
    const nextStage = make(document.body, 'data-l12-game-stage')
    const nextCard = make(nextStage, 'data-card-instance-id', 'u0')
    stage.remove()
    show(flights[0])
    check(hidden(nextCard) && !hidden(nextFace) && attached === 1, 'replace stage without stale lease')
    window.revealTarget(flights[0])
    window.revealTarget(flights[0])
    check(!hidden(nextCard) && attached === 0, 'idempotent cleanup after remount')
    return { flights:flights.length, initial, turns, scans:total, times, patchScans, patchTimes }
  })
  assert.deepEqual(errors, [])
  console.log(JSON.stringify(result))
  assert.equal(result.initial, result.flights)
  assert.equal(result.scans, 0)
  assert.equal(result.patchScans, result.turns)
} finally { await context.close() }
