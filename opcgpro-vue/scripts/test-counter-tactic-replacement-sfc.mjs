import assert from 'node:assert/strict'
import fs from 'node:fs'
import { compileMemorySfc, createMemoryHost, importTs } from './memory-sfc.mjs'
import * as vue from 'vue'

const fixture = compileMemorySfc(new URL('../src/l12/game/PlayerMat.vue', import.meta.url), 'counter-placement-runtime')
const { renderer, element, body } = createMemoryHost({ allowStatic: true })
const leaf = vue.defineComponent({ render() { return vue.h('span') } })
const portal = vue.defineComponent({ props: { lane: String }, inheritAttrs: false, setup(_props, { slots }) { return () => slots.default?.() } })
const deps = {
  './battleAnimationScale': importTs('game/battleAnimationScale.ts'),
  './nezhaTokens.json': { __esModule: true, default: JSON.parse(fs.readFileSync(
    new URL('../src/l12/game/nezhaTokens.json', import.meta.url), 'utf8')) },
  vue,
  './mobileBattleDock': { useMobileBattleDock: () => null },
  './board/trialAbility': importTs('game/board/trialAbility.ts', { vue }),
  './board/moraleDecision': importTs('game/board/moraleDecision.ts', {
    './inlineDecision': importTs('game/board/inlineDecision.ts'),
  }),
  './targetPress': importTs('game/targetPress.ts'),
  './battlefieldTargetPresentation': importTs('game/battlefieldTargetPresentation.ts'),
  './canopicRelicPresentation': importTs('game/canopicRelicPresentation.ts'),
  '../cardPresentation': importTs('cardPresentation.ts'),
  '../factionPresentation': importTs('factionPresentation.ts'),
  './moraleTokens.css': {}, // Renderer has no DOM. Browser coverage lives in verify-morale-resource-icons.
  '../specialAssets': new Proxy({}, { get: () => '' }),
  '../mobileViewport': { landscapeTeleportTarget: () => 'body' },
  // The component now shares the dialog keyboard/focus lifecycle with the rest of the board.
  '../dialogFocus': {
    captureDialogOpener: () => null,
    restoreDialogOpener: async () => {},
    focusDialog: () => {},
    handleDialogKeydown: () => {},
    visibleFocusTarget: () => null,
  },
}
const PlayerMat = fixture.load(id => {
  if (id in deps) return deps[id]
  if (id.endsWith('BattleDockPortal.vue')) return { __esModule: true, default: portal }
  if (id.endsWith('.vue')) return { __esModule: true, default: leaf }
  throw new Error('Unexpected component dependency ' + id)
})
const walk = node => [node, ...node.children.flatMap(walk)]
const classes = node => String(node.props.class ?? '').split(/\s+/)
let scenarios = 0, assertions = 0
function equal(actual, expected, message) { assert.deepEqual(actual, expected, message); assertions++ }
const errors = [], warnings = []
for (const actor of [0, 1]) for (const side of ['my', 'opponent']) for (const mobile of [false, true]) {
  const target = { instanceId: 'counter-target', cardId: 'S01-0016', name: '绝对防御',
    cardType: 'tactic', isCounterTactic: true, hidden: true, ownerIndex: actor,
    cost: 2, troops: 0, baseTroops: 0, faction: 'universal', tapped: false, summonRound: 1, disasterLevel: 0 }
  const player = { playerIndex: actor, name: '合成玩家', faction: 'taiyangcheng', hand: [], handCount: 0,
    field: [[null, null, null], [null, target, null]], morale: [], temporaryMorale: 0,
    master: { masterId: 'S01-02M1', masterName: '合成主宰', hp: 8, maxHp: 8, abilities: [] },
    graveyard: [], graveyardCount: 0, libraryCount: 40, libraryTop: null, relic: null, extraRelics: [],
    specialZones: { trials: [], canopicTrack: [], canopicProgress: [] }, factionEffect: null }
  const events = []
  const props = vue.reactive({ player, side, mobileLayout: mobile, controllable: true, viewerPlayerIndex: actor,
    placementMode: true, placementRow: 1, placementCanReplaceCounter: true, actionsEnabled: false,
    onSlot: (...args) => events.push(args) })
  const root = element('root')
  const app = renderer.createApp({ render: () => vue.h(PlayerMat, props) })
  app.config.errorHandler = error => { errors.push(error.stack ?? error.message) }
  app.config.warnHandler = message => { warnings.push(message) }
  app.mount(root)
  await vue.nextTick()
  const slot = () => walk(root).find(node => node.props['data-tutorial-row'] === 1 && node.props['data-tutorial-slot'] === 1)
  assert.ok(slot(), 'real compiled PlayerMat renders the exact rear slot')
  equal(classes(slot()).includes('available'), true, 'own hidden counter has a real rendered available class')
  slot().props.onClick({})
  equal(events.length, 1, 'actual click binding emits one slot action')
  equal(events[0].slice(0, 2), [1, 1], 'actual click emits the exact selected row/slot')
  equal(events[0][2].instanceId, target.instanceId, 'actual click emits the real target card')
  const press = (key, repeat = false, target = slot()) => {
    for (const handler of [slot().props.onKeydown].flat())
      handler({ key, repeat, target, currentTarget: slot(), preventDefault() {} })
  }
  press('Enter')
  equal(events.length, 2, 'keyboard Enter emits one additional action')
  press('Escape')
  press('Enter', true)
  press('Enter', false, element('button'))
  equal(events.length, 2, 'unrelated, repeated and nested button keys do not emit placement')
  press(' ')
  press(' ', true)
  equal(events.length, 3, 'Space including repeat emits exactly one placement')
  const gesture = (type, x) => slot().dispatchEvent(Object.assign(new Event(type, { cancelable: true }),
    { pointerId: 1, isPrimary: true, button: 0, clientX: x, clientY: 0, detail: 1 }))
  gesture('pointerdown', 0)
  gesture('pointermove', 24)
  gesture('pointerup', 0)
  equal(gesture('click', 0), false, 'returning drag consumes the compatibility click')
  gesture('pointerdown', 0)
  gesture('pointerup', 2)
  equal(gesture('click', 2), true, 'subsequent tap is available')

  props.player.field[1][1].hidden = false; await vue.nextTick()
  equal(classes(slot()).includes('available'), false, 'same mounted component removes availability after reveal')
  props.player.field[1][1].hidden = true; props.player.field[1][1].ownerIndex = 1 - actor; await vue.nextTick()
  equal(classes(slot()).includes('available'), false, 'foreign owner cannot gain rendered availability')
  props.player.field[1][1].ownerIndex = undefined; await vue.nextTick()
  equal(classes(slot()).includes('available'), true, 'old snapshots without owner keep existing controller fallback')
  props.controllable = false; await vue.nextTick()
  equal(classes(slot()).includes('available'), false, 'uncontrolled opponent covered card cannot gain availability')
  props.controllable = true; props.placementCanReplaceCounter = false; await vue.nextTick()
  equal(classes(slot()).includes('available'), false, 'active tactic cannot replace occupied slot')
  props.player.field[1][1] = null; await vue.nextTick()
  equal(classes(slot()).includes('available'), true, 'empty destination retains existing placement behavior')
  props.placementRow = 0; await vue.nextTick()
  equal(classes(slot()).includes('available'), false, 'row-limited placement does not highlight other row')
  props.placementMode = false; await vue.nextTick()
  equal(walk(root).filter(node => classes(node).includes('available')).length, 0, 'leaving placement clears all highlights')
  app.unmount()
  scenarios++
}
// Open a real trial dialog in the teleported DOM, then change the projection.
for (const mode of ['replace','splice','disabled','hidden','prompt','permission','switch','reopen','reorder']) {
  const trial = id => ({ cardType:'trial', cardId:'trial-' + id, instanceId:id, name:id, hidden:false,
    abilities:[{ id:'completeTrial', enabled:true, label:'完成试炼' }] })
  const trials = [trial('A'), trial('B')]
  const player = { playerIndex:0, name:'玩家', faction:'taiyangcheng', hand:[], handCount:0,
    field:[[null,null,null],[null,null,null]], morale:[], temporaryMorale:0,
    master:{ masterId:'S01-02M1', masterName:'主宰', hp:8, maxHp:8, abilities:[] },
    graveyard:[], graveyardCount:0, libraryCount:40, libraryTop:null, relic:null, extraRelics:[],
    specialZones:{ trials, canopicTrack:[], canopicProgress:[] }, factionEffect:null }
  const sent = []
  const props = vue.reactive({ player, side:'my', controllable:true, viewerPlayerIndex:0, actionsEnabled:true,
    onAbility: (card,id) => sent.push([card.instanceId,id]) })
  const root = element('root')
  const app = renderer.createApp({ render: () => vue.h(PlayerMat,props) })
  app.config.errorHandler = e => errors.push(e.stack ?? e.message)
  app.config.warnHandler = message => warnings.push(message)
  const open = id => walk(root).find(n => classes(n).includes('trial-card') && n.props.title === id)
    .props.onClick({ stopPropagation() {} })
  const action = () => walk(body).find(n => n.props['data-tutorial-ability'] === 'completeTrial')
  app.mount(root)
  try {
    open('A')
    await vue.nextTick()
    const old = action().props.onClick
    const zone = props.player.specialZones
    if (mode === 'replace') zone.trials = zone.trials.slice(1)
    if (mode === 'splice') zone.trials.splice(0,1)
    if (mode === 'disabled') zone.trials[0].abilities[0].enabled = false
    if (mode === 'hidden') zone.trials[0].hidden = true
    if (mode === 'prompt') props.interactionPromptActive = true
    if (mode === 'permission') props.controllable = false
    if (mode === 'switch' || mode === 'reopen') open('B')
    if (mode === 'reopen') { await vue.nextTick(); open('A') }
    if (mode === 'reorder') zone.trials = [trial('B'),trial('A')]
    await vue.nextTick()
    if (mode !== 'reorder') {
      old({})
      equal(sent,[], mode + ' drops the stale action')
    }
    if (mode === 'switch' || mode === 'reopen' || mode === 'reorder') {
      action().props.onClick({})
      equal(sent,[[mode === 'switch' ? 'B' : 'A','completeTrial']],mode + ' activates live source once')
    } else equal(!action() || action().props.disabled, true,mode + ' leaves no enabled action')
  } finally { app.unmount() }
  scenarios++
}
assert.deepEqual(errors, [], 'actual SFC runtime must have zero component errors')
assert.deepEqual(warnings, [], 'actual SFC runtime must have zero warnings')
console.log(JSON.stringify({ passed: true, scenarios, assertions,
  scope: 'actual complete PlayerMat SFC compiled/rendered in Vue memory host; real template click/Enter handlers; leaf art/portal stubs; not browser geometry/server' }))
