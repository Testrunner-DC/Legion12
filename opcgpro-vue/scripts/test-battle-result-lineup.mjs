// Mount the public end-of-battle roster with the same template and side mapping as the game.
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { compileScript, parse } from '@vue/compiler-sfc'
import * as vue from 'vue'
import { renderToString } from 'vue/server-renderer'
import ts from 'typescript'

const read = relative => readFileSync(new URL('../src/l12/' + relative, import.meta.url), 'utf8')
const compile = source => ts.transpileModule(source, {
  compilerOptions: { target: ts.ScriptTarget.ES2020, module: ts.ModuleKind.CommonJS },
}).outputText
const sides = {}
new Function('exports', compile(read('variantAccess.ts')))(sides)
const { descriptor } = parse(read('game/ResultLineup.vue'), { filename: 'ResultLineup.vue' })
const script = compileScript(descriptor, { id: 'result-lineup', inlineTemplate: true })
const modules = {
  vue,
  '../variantAccess': sides,
  '../CardImage.vue': { __esModule:true, default: { props: ['cardId'], render() { return vue.h('i', this.cardId) } } },
}
const result = {}
new Function('require', 'exports', compile(script.content))(id => {
  assert.ok(Object.hasOwn(modules, id), id)
  return modules[id]
}, result)

let checked = 0
for (const [variantId, seats] of [['doubleDragon', [0, 1, 0, 1]], ['deity', [0, 1, 1]]]) {
  for (const you of seats.keys()) {
    const players = seats.map((side, playerIndex) => ({
      playerIndex, name: '选手' + playerIndex,
      master: { masterId: 'S01-01M1', masterName: '杨戬', hp: 0 },
      get hand() { throw Error('Private hand accessed') },
    }))
    const variant = { variantId, seats, armor: [[{}, {}]] }
    const html = await renderToString(vue.h(result.default, { game: { you, players, variant } }))
    assert.equal(html.match(/class="roster-card"/g)?.length, players.length)
    assert.equal(html.match(/S01-01M1/g)?.length, players.length)
    assert.equal(html.match(/我方/g)?.length, 1)
    assert.equal(html.match(/对方/g)?.length, 1)
    assert.equal(html.match(/本人/g)?.length, 1)
    assert.equal(html.match(/队友/g)?.length ?? 0, variantId === 'deity' && you === 0 ? 0 : 1)
    assert.equal(html.match(/城甲 2/g)?.length ?? 0, variantId === 'deity' ? 1 : 0)
    if (variantId === 'deity') assert.match(html, you === 0 ? /我方主神.*对方挑战者/ : /我方挑战者.*对方主神/s)
    assert.equal(html.match(/选手\d/g)?.[0], '选手' + you)
    for (const { playerIndex } of players) {
      assert.equal(html.split('data-seat="' + playerIndex + '"').length, 2)
    }
    checked++
  }
}
console.log('Battle result: ' + checked + ' actual team roster renders, duplicate masters, roles, armor and private hand guard passed.')
