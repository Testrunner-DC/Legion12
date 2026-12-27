// Run against preview-l12-battle-layout.mjs. Hit-test BEFORE locator clicks can
// scroll a clipped control into view. Use the logical canvas even when rotated.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
import { projectResponse } from './fixtures/battle-response.mjs'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__'
const browser = await chromium.launch({ channel:'msedge', headless:true })
const sizes = [
  ['desktop',1280,720], ['desktop',1366,768], ['desktop',1920,1080], ['desktop',2560,1080],
  ['portrait',320,568], ['portrait',360,800], ['auto',390,844], ['portrait',430,932],
  ['landscape',480,270], ['landscape',568,320], ['landscape',844,390], ['landscape',390,844], ['landscape',270,480],
]

async function verify([mode,width,height]) {
  const mobile = mode !== 'desktop'
  const portrait = mode === 'portrait' || mode === 'auto'
  const page = await browser.newPage({ viewport:{width,height}, isMobile:mobile, hasTouch:mobile })
  const label = mode + ' ' + width + '×' + height
  page.setDefaultTimeout(12000)
  await page.addInitScript(value => localStorage.setItem('l12-battle-orientation-v1',value), mobile ? mode : 'auto')
  async function load(query) {
    await page.goto(base+'?field=full&'+(mobile?'canvas=1&mobile=1&':'')+query,{waitUntil:'domcontentloaded'})
    await page.locator('.formation-slot').first().waitFor()
    assert.equal(await page.locator('html[data-l12-battle-portrait]').count(),Number(portrait),label)
  }
  async function reachable(selector) {
    const controls = page.locator(selector)
    await controls.first().waitFor()
    const failed = await controls.evaluateAll(nodes => nodes.flatMap(el => {
      const {left,top,width:w,height:h}=el.getBoundingClientRect()
      const hit=(x,y)=>el.contains(document.elementFromPoint(left+x*w,top+y*h))
      return hit(.5,.5) && hit(.18,.18) && hit(.82,.82) ? [] : [el.innerText || el.className]
    }))
    assert.deepEqual(failed,[],label+' '+selector)
  }
  const act = locator => mobile ? locator.tap() : locator.click()
  const menu = '.field-actions button'
  try {
    await load('action-fixture=1&rankedClock=1')
    await page.evaluate(()=>{
      const game=window.__l12State.game, field=game.players[0].field
      field[1][2]={...field[0][1],instanceId:'filled'}
      for (const card of field.flat()) {
        card.abilities=field[0][0].abilities
        card.summonRound=1
        card.tapped=false
      }
      game.revision++
    })
    if (!mobile) {
      // Simulate a WebView without :has(). Only this fixture document is
      // changed, and the next load restores the real stylesheets.
      await page.evaluate(() => {
        function omitHas(sheet) {
          for (let i=sheet.cssRules.length-1;i>=0;i--) {
            const rule=sheet.cssRules[i]
            if (rule.selectorText?.includes(':has(')) sheet.deleteRule(i)
            else if (rule.cssRules) omitHas(rule)
          }
        }
        for (const sheet of document.styleSheets) if (!sheet.href || new URL(sheet.href).origin===location.origin) omitHas(sheet)
        const g=window.__l12State.game, field=g.players[0].field
        field[1][0].hasRangeBonus=true
        g.legalAttackTargets[field[1][0].instanceId]=[...g.legalAttackTargets[field[0][0].instanceId]]
        g.revision++
      })
    }
    const tiles=page.locator('.my-half .formation-slot .card-tile')
    for (const i of [5,4,3,2,1,0]) {
      await act(tiles.nth(i))
      await reachable(menu)
      if (!mobile && (i===0 || i===3)) {
        const attack='.field-actions [data-tutorial-action="attack"]'
        await reachable(attack)
        await page.locator(attack).hover()
        await reachable(attack)
      }
    }
    await page.evaluate(()=>{
      const game=window.__l12State.game, field=game.players[0].field
      field[1][0]=null
      field[0][0].ruleActions=[{id:'cavalryMove',enabled:true}]
      game.revision++
    })
    assert.equal(await page.locator(menu).count(),4,label)
    await reachable(menu)
    if (mobile) {
      const handle=page.locator('.mobile-card-inspector-handle-global')
      await act(handle)
      await page.locator('.mobile-card-inspector').waitFor()
      await reachable(menu)
      await act(page.locator('.mobile-card-inspector header button').first())
    }
    await act(page.locator('.field-actions [data-tutorial-action="attack"]'))
    assert.equal(await page.locator('.formation-slot.inline-actions').count(),0,label+' closed menu')
    await act(page.locator('.opponent-half .formation-slot.targetable').first())
    assert.equal(await page.evaluate(()=>window.__sentCommands?.at(-1)?.command?.type),'attack',label)

    await load('board-target=1')
    const baseline=await tiles.first().boundingBox()
    const dock=page.locator('.counter-dock')
    for (const opts of [{}, {many:true,hand:true}, {target:true}]) {
      await page.evaluate(projectResponse,opts)
      await reachable('.counter-dock footer button')
      if (portrait) assert.deepEqual(await tiles.first().boundingBox(),baseline,label)
      if (opts.many) {
        await reachable('.counter-choices button')
        const checkSeparation=async()=> {
          if (!portrait) return
          const top=(await dock.locator('footer').boundingBox()).y
          for (const button of await dock.locator('.counter-choices button').all()) {
            const rect=await button.boundingBox()
            assert(rect.y+rect.height<=top,label+' choice overlaps footer')
          }
        }
        await checkSeparation()
        await act(dock.locator('[data-tutorial-choice="reply-2"]'))
        await act(dock.locator('.counter-fold'))
        await reachable('.counter-restore')
        await act(dock.locator('.counter-restore'))
        await checkSeparation()
        assert.equal(await dock.locator('[aria-pressed=true]').getAttribute('data-tutorial-choice'),'reply-2')
      }
      if (opts.target) {
        await reachable('.counter-list button.layer')
        assert(await dock.locator('.counter-confirm').isDisabled())
        await act(dock.locator('[data-tutorial-choice="effect-1"]'))
        assert(await dock.locator('.counter-confirm').isEnabled())
      }
    }
    await page.evaluate(projectResponse)
    await page.evaluate(()=>{
      const game=window.__l12State.game
      game.prompts[0].validChoices=['pass']
      game.effectStack[0].trigger='attack'
    })
    await dock.locator('.pass-source').waitFor()
    await reachable('.counter-confirm')
    await page.evaluate(()=>{
      const game=window.__l12State.game
      const text='没有费用为0的合法军团，继续结算'
      game.effectStack=[]
      game.prompts=[{...game.prompts[0],promptId:'none',kind:'option',text,
        validChoices:['mode:none','skip'],data:{sourceName:'天照大神'},
        choiceLabels:{'mode:none':text,skip:'取消发动'},presentation:{title:'天照大神',situation:text,paymentStatus:'paid'}}]
      game.revision++
    })
    await reachable('.no-target .actions button')
    await act(page.locator('.no-target header button'))
    await reachable('.no-target .resume')
    await act(page.locator('.no-target .resume'))
    await reachable('.no-target .continue')

    if (!mobile) {
      await load('canvas=1&board-target=1&inline-rich=1&inline-long=1')
      await act(page.locator('.my-half .formation-slot.targetable').first())
      await reachable('.target-docked button')
      await load('canvas=1&opening-fixture=1&opening-phase=Mulligan&hand=6&rankedClock=1&activePlayer=0&operationMs=42500')
      await act(page.locator('.mulligan-card').first())
      await act(page.locator('.mulligan-stage .prompt-minimize'))
      await reachable('.prompt-minimized-bar button')
      await reachable('.l12-actions button:visible')
    } else {
      await load('defense=1&rankedClock=1')
      await reachable('.combat-resolution-panel button:visible')
      await load('morale=5&morale-payment=1&payment-actions=1&inline-rich=1&rankedClock=1')
      await reachable('.inline-prompt-controls button:visible')
      await act(page.locator('.board-control-minimize'))
      await reachable('.board-control-restore')
      await act(page.locator('.board-control-restore'))
      await reachable('.inline-prompt-controls button:visible')
      await load('disaster-choice=1&choice-count=20')
      await page.evaluate(()=>{
        const game=window.__l12State.game
        game.phase='DisasterPreparation'
        game.revision++
      })
      const fold=page.locator('.disaster-stage .prompt-minimize')
      await fold.waitFor()
      await fold.evaluate(el=>Promise.all(el.getAnimations({subtree:true}).map(a=>a.finished)))
      await reachable('.disaster-stage .prompt-minimize')
      assert(await fold.evaluate(el=>{
        const {left,top,width,height}=el.getBoundingClientRect()
        return [[2,2],[width-2,2],[2,height-2],[width-2,height-2]].every(([x,y])=>
          el.contains(document.elementFromPoint(left+x,top+y)))
      }),label+' draft fold edges')
      await act(fold)
      await reachable('.prompt-minimized-bar button')
    }
    if (height === 270 || width === 270) {
      await load('game-over=win')
      await page.locator('.game-over .result-return').waitFor()
      await reachable('.game-over .report-actions button')
      await act(page.locator('.game-over-minimize'))
      await page.locator('.game-over').waitFor({state:'detached'})
      await act(page.locator('.game-over-restore'))
      await reachable('.game-over .report-actions button')
    }
    console.log('PASS',label)
  } finally { await page.close() }
}
try {
  const errors=[]
  for (const size of sizes) {
    try { await verify(size) }
    catch (error) { console.error(size,error.message); errors.push(size) }
  }
  assert.deepEqual(errors,[])
} finally { await browser.close() }
