import assert from 'node:assert/strict'
import fs from 'node:fs'
import { parse } from '@vue/compiler-sfc'
import ts from 'typescript'

const source = fs.readFileSync(new URL('../src/l12/game/ZoneMovementPresentationLayer.vue', import.meta.url), 'utf8')
const sfc = parse(source)
assert.deepEqual(sfc.errors, [])
const tree = ts.createSourceFile('movement.ts', sfc.descriptor.scriptSetup.content, ts.ScriptTarget.Latest, true)
function actual(name, bindings = {}) {
  const node = tree.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === name)
  assert.ok(node, name)
  const js = ts.transpileModule(node.getText(tree), { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  return new Function(...Object.keys(bindings), `${js};return ${name}`)(...Object.values(bindings))
}
const flightCardRect = actual('flightCardRect')
const geometry = {
  entryTransform: actual('entryTransform'), fitScale: actual('fitScale'),
  legionEntryFocusRect: () => ({ x: 400, y: 300, width: 140, height: 196 }),
  disasterRevealFocusRect: () => ({ x: 400, y: 300, width: 320, height: 200 }),
}
const framesFor = actual('legionEntryFrames', geometry)
const played = actual('playedCardFrames', geometry)
const disaster = actual('disasterRevealFrames', geometry)
const movement = {
  legionEntry: true, entrySimplified: false, entryImpactTier: 'heavy', entryImpactStrength: 1,
  fromRect: { x: 100, y: 600, width: 72, height: 101 },
  toRect: { x: 650, y: 250, width: 72, height: 101 }, toRotation: 0,
  playerIndex: 1, key: 'entry:heavy', card: { instanceId: 'heavy' },
}
const frames = framesFor(movement)
const raised = frames.find(frame => frame.offset === .65)
const contact = frames.find(frame => frame.offset === .82)
assert.match(raised.transform, /translate3d\(550px,-470px,0\) scale\(1.08\) rotate\(0deg\)/)
assert.equal(raised.easing, 'cubic-bezier(.55,0,.9,.45)', 'descent must accelerate instead of linearly sliding')
assert.match(contact.transform, /translate3d\(550px,-350px,0\) scale\(0.965\)/)
assert.match(raised.filter, /34px 22px/, 'elevated card needs a separated soft shadow')
assert.match(contact.filter, /2px 3px/, 'contact shadow must tighten')
assert.match(frames.at(-1).transform, /scale\(1\) rotate\(0deg\)/)
assert.equal(frames.at(-1).offset, 1)
assert.ok(frames.every((frame, index) => index === 0 || frame.offset > frames[index - 1].offset))
assert.ok(frames.filter(frame => frame.offset >= .82).every(frame =>
  Number(frame.transform.match(/scale\(([\d.]+)\)/)[1]) <= 1), 'no rebound above the settled scale')

for (const [width,height] of [[54,76],[40,56],[444,76],[0,0],[45,130]]) {
  const rect = flightCardRect({ x:100, y:600, width, height })
  assert.ok(rect.width > 0 && Math.abs(rect.width/rect.height - 5/7) < 1e-6)
  assert.deepEqual([rect.x,rect.y],[100,600])
  const sample = { ...movement, fromRect:rect, toRect:{x:200,y:90,width:444,height:76}, toRotation:90 }
  for (const build of [framesFor, played, disaster]) {
    for (const frame of build(sample)) {
      assert.match(frame.transform, /^translate3d\([^)]+,0\) scale\([\d.]+\) rotate\(\d+deg\)$/,
        'all poses must be uniform, without perspective or skew')
    }
  }
  const landing = framesFor(sample).at(-1).transform
  assert.match(landing, /rotate\(90deg\)$/)
  const scale = Number(landing.match(/scale\(([\d.]+)\)/)[1])
  assert.ok(rect.height * scale <= 76.01, 'a hand row must never stretch the card')
}
assert.equal(geometry.fitScale({ width:100, height:35 }, { width:320, height:200 }, .12, 1.2), .175)
assert.equal(disaster({ ...movement, disasterSimplified:true }).length,2)

const calls = []
let cancelled = 0
const board = { offsetWidth:800 }
const target = { name:'destination-card' }
const root = { value: { closest(selector) {
  assert.equal(selector, '[data-l12-game-board]')
  return board
} } }
const battlefieldImpactStrengthFromTroops = value => typeof value !== 'number' || !Number.isFinite(value) || value <= 0
  ? 0 : value < 3000 ? .35 : value < 6000 ? .65 : 1
const impactFor = actual('legionEntryImpact', { battlefieldImpactStrengthFromTroops })
assert.deepEqual(impactFor({ troops:1000, baseTroops:9000 }), { tier:'light', strength:.35 })
assert.deepEqual(impactFor({ troops:4000 }), { tier:'medium', strength:.65 })
assert.deepEqual(impactFor({ troops:6000 }), { tier:'heavy', strength:1 })
const startBattlefieldImpact = input => {
  calls.push(input)
  let retired = false
  return {
    scopes:input.strength < .5 ? ['slot'] : input.strength < .85 ? ['slot','half'] : ['slot','half','board'],
    animations:[],
    cancel() { if (!retired) { retired = true; cancelled++ } },
  }
}
let reads = 0
const readEntryBoard = actual('readEntryBoard', {
  viewportLayoutRect: () => { reads++; return { top:0, height:800, width:400 } },
})
const prepare = actual('prepareEntryBoard', { presentationRoot:root, readEntryBoard })
const shake = actual('startEntryBoardImpact', { presentationRoot:root, readEntryBoard,
  cardElementInZone: () => target, startBattlefieldImpact })
const launch = source.slice(source.indexOf('void decodedFace.then(decoded =>'), source.indexOf('try { startEntryImpact(movement, duration, measured) }'))
assert.match(launch, /!decoded \|\| !coverDestination\(\)[\s\S]*?prepareEntryBoard\(movement\)[\s\S]*?wrapper\.style\.setProperty\('--move-duration'[\s\S]*?wrapper\.animate\(/,
  'geometry must be read after decode and cover, before flight style and animation writes')
assert.doesNotMatch(launch.slice(launch.indexOf('prepareEntryBoard(movement)')), /\bawait\b/,
  'measurements must not cross an asynchronous wait')
for (const [troops, expectedScopes] of [[1000,['slot']], [4000,['slot','half']], [6000,['slot','half','board']]]) {
  const impact = impactFor({ troops })
  const sample = { ...movement, card:{ instanceId:`troops-${troops}` }, key:`entry:${troops}`,
    entryImpactTier:impact.tier, entryImpactStrength:impact.strength }
  shake(sample, 820)
  const call = calls.at(-1)
  assert.deepEqual(sample.entrySceneImpact.scopes, expectedScopes)
  assert.equal(call.duration, 820)
  assert.equal(call.contactOffset, .82)
  assert.equal(call.direction, -1)
  assert.equal(call.anchor, target)
}
const beforeExcluded = calls.length
for (const change of [
  { entrySimplified: true }, { legionEntry: false }, { entryImpactTier: undefined },
]) shake({ ...movement, ...change }, 820)
assert.equal(calls.length, beforeExcluded, 'off, ordinary moves and missing public impact facts stay inert')
movement.holderWrapper = { name:'landing-ghost' }
const startReads = reads
for (const change of [{ entrySimplified:true }, { legionEntry:false }, { entryImpactTier:undefined }])
  assert.equal(prepare({ ...movement, ...change }), undefined)
assert.equal(reads, startReads)
const measured = prepare(movement)
shake(movement, 320, measured)
assert.equal(reads, startReads + 1, 'launch reads the current board only once')
assert.equal(prepare(movement), undefined, 'an old impact must be cancelled before remeasurement')
assert.equal(calls.at(-1).duration, 320, 'fast motion must retain its short duration')
assert.deepEqual(calls.at(-1).followers, [{ element:movement.holderWrapper, scale:.5 }],
  'the landed face must share the scaled scene displacement')
shake(movement, 320)
assert.equal(cancelled, 1, 'same movement reentry retires its prior scene feedback')
assert.equal(reads, startReads + 2, 'a reentry must measure again after cancellation')
const cleanup = actual('cleanupEntryImpact')
cleanup(movement)
assert.equal(cancelled, 2)
assert.equal(movement.entrySceneImpact, undefined)
cleanup(movement)
assert.equal(cancelled, 2, 'cleanup is idempotent')
root.value = null
shake(movement, 820)
assert.equal(calls.length, beforeExcluded + 2, 'unmounted component cannot shake another board')
assert.equal(prepare(movement), undefined)
const replacement = { offsetWidth:1600 }
root.value = { closest:() => replacement }
const newTarget = { name:'replacement' }
shake({ ...movement, coveredTarget:newTarget, toRect:{ ...movement.toRect, y:500 } }, 320, measured)
assert.equal(reads, startReads + 3, 'a replacement board must be measured again')
assert.equal(calls.at(-1).root, replacement)
assert.equal(calls.at(-1).anchor, newTarget, 'resolve the live destination at impact start')
assert.equal(calls.at(-1).direction, 1)
assert.equal(calls.at(-1).followers[0].scale, .25)
assert.match(sfc.descriptor.template.content, /ref="presentationRoot"/)
assert.match(source, /activeEventFaceReady\.value = true[\s\S]*startEntryImpact\(active\.value, duration\)/,
  'decoded template fallback must share the same field impact')
assert.match(source, /65%\{[^}]*--move-drop-lift[^}]*scale\(var\(--move-raised-scale\)\)/,
  'the fallback must retain the lift and shadow without tilting the face')
assert.match(source, /82%\{[^}]*scale\(var\(--move-impact-scale\)\) rotate/)
assert.doesNotMatch(source, /rotateX\(|scale\([^()]+,[^()]+\)|--move-impact-squash/,
  'movement poses must not squash or shear the face')
assert.match(source, /function observeDestination\(movement: Movement\)[\s\S]*new MutationObserver\(coverCurrent\)[\s\S]*childList:true, subtree:true/,
  'entry owner must cover a same-instance destination mounted after the holder is shown')
assert.match(source, /function revealTarget\(movement: Movement \| null = active\.value\)[\s\S]*destinationObserver\?\.disconnect\(\)/,
  'hide, dispose, cancel and match reset share observer cleanup through revealTarget')
assert.doesNotMatch(source, /move-impact-settle-scale/,
  'landing may not retain the old rebound scale token')
console.log('Entry drop/whole-board impact: actual frame physics, scoped ownership, preferences and lifecycle passed')
