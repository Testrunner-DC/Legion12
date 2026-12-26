import assert from 'node:assert/strict'
import { createRequire } from 'node:module'

const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5193/__l12_battle_preview__'
const browser = await chromium.launch({channel:'msedge', headless:true})
const errors = []
let cases = 0
try {
  const page = await browser.newPage({hasTouch: true})
  const cdp = await page.context().newCDPSession(page)
  page.setDefaultTimeout(5000)
  page.on('pageerror', err => errors.push(err.message))
  await page.route('**/*', route => new URL(route.request().url()).hostname === '127.0.0.1' ? route.continue() : route.abort())
  const panel = page.locator('.disaster-stage')
  const submit = panel.locator('.draft-submit')
  const options = panel.locator('.draft-option')
  const next = panel.locator('.draft-next')
  const history = panel.locator('.slot')
  const commands = () => page.evaluate(() => window.__sentCommands.map(event => event.command))
  const fold = async () => {
    await panel.locator('.prompt-minimize').click()
    await page.locator('.prompt-minimized-bar button').click()
    await panel.waitFor()
  }
  const set = async (kind, size, need = 1, variant = false) => {
    await page.evaluate(({kind,size,need,variant}) => {
      const game = window.__l12State.game
      const id = n => 'candidate-'+n
      const offer = Array.from({length:size},(_,i)=>id(i))
      const data = {}
      for (const [i,k] of offer.entries()) {
        data[k+':name'] = '天灾'+(i+1)
        data[k+':cardId'] = 'S01-DS0'+(i%9+1)
        data[k+':effect'] = '持续 当前效果'+(i+1)
      }
      const card = (name,id) => ({name,instanceId:name,cardId:id,cardType:'destruction',effectText:'触发 记录效果'})
      game.firstPlayer = kind==='second'?1:0
      game.phase = 'DisasterPreparation'
      game.disasterPreparationStep = kind==='second'?5:kind==='pick'?4:kind==='reveal'?3:0
      game.bannedDisasters = variant || kind==='ban'?[]:[
        card('甲','S01-DS01'),card('乙','S01-DS03'),card('丙','S01-DS04')]
      game.revealedDisasters = variant || kind==='ban'?[]:[card('公开天灾','S01-DS08')]
      game.chosenDisasters = kind==='second'?[{hidden:true,ownerIndex:1,instanceId:'private-id',cardId:'S01-DS09',
        name:'不可泄露的选择',effectText:'不可泄露的文字'}]:[]
      game.waitingPrompt = null
      if (variant) game.variant = {variantId:'deity',seats:[0,1],cities:[null,null],armor:[[],[]],sharedAvailable:false}
      game.prompts = [{promptId:kind+'-'+size,kind:'disaster-'+(kind==='second'?'pick':kind),playerIndex:0,
        data,validChoices:offer,choiceLabels:{},minChoose:need,maxChoose:need,controller:0,
        createdRevision:8,activationId:'binding',step:3,text:'天灾禁选'}]
      game.revision++
    },{kind,size,need,variant})
    await panel.waitFor()
    await page.waitForFunction(size=>document.querySelectorAll('.draft-option').length>0 || !size,size)
  }

  for (const [width,height] of [[1600,900],[1280,720],[844,390],[568,320],[390,844],[320,568]]) {
    await page.setViewportSize({width,height})
    await page.goto(base+'?canvas=1&field=empty&rankedClock=1&hand=0'+(width<1000?'&mobile=1':''))
    await page.locator('.formation-slot').first().waitFor()
    await set('ban',63)
    await next.waitFor()
    assert.equal(await history.count(),6)
    assert.equal(await panel.locator('input').count(),0)
    assert.doesNotMatch(await panel.innerText(),/禁用后将|请确认|请选择|搜索/)
    assert(await submit.isDisabled())
    if (width < 1000) {
      const {x,y,width:w,height:h} = await panel.locator('.grid').boundingBox()
      for (let i=0; i<=6; i++) {
        const position = .77 - i * .09
        const point = {x:x + w * (width < height ? .5 : position),
          y:y + h * (width < height ? position : .5), id:1}
        await cdp.send('Input.dispatchTouchEvent', {type:i ? 'touchMove' : 'touchStart', touchPoints:[point]})
      }
      await cdp.send('Input.dispatchTouchEvent', {type:'touchEnd', touchPoints:[]})
      await panel.locator('.draft-prev:enabled').waitFor()
      assert.equal(await panel.locator('.selected').count(),0)
      assert.equal((await commands()).length,0)
      await panel.locator('.draft-prev').click()
      cases++
    }
    await options.first().click()
    assert.equal(await submit.innerText(),'禁用天灾1')
    const firstCount = await options.count()
    const actual = []
    for (let i=0;i<20;i++) {
      actual.push(...await options.evaluateAll(nodes=>nodes.map(n=>n.dataset.choiceId)))
      if (await next.isDisabled()) break
      await next.click()
    }
    assert.deepEqual(actual,Array.from({length:63},(_,i)=>'candidate-'+i))
    await fold()
    assert.equal(await options.last().getAttribute('data-choice-id'),'candidate-62')
    await panel.locator('.locate').click()
    assert.equal(await options.first().getAttribute('aria-pressed'),'true')
    await options.first().press('Space')
    assert(await submit.isDisabled())
    assert.equal((await commands()).length,0)
    await options.last().click()
    await submit.click()
    const [ban] = await commands()
    assert.equal(ban.promptId,'ban-63')
    assert.equal(ban.activationId,'binding')
    assert.equal(ban.createdRevision,8)
    assert.deepEqual(ban.cardInstanceIds,['candidate-'+(firstCount-1)])
    cases++

    await set('second',2)
    assert.equal(await panel.locator('.banned').count(),3)
    assert(await history.nth(4).isDisabled())
    assert.match(await history.nth(4).innerText(),/未公开/)
    assert.doesNotMatch(await panel.innerHTML(),/不可泄露|private-id|S01-DS09/)
    await options.last().click()
    await history.nth(3).click()
    assert.match(await panel.locator('.pair').innerText(),/当前效果2/)
    assert.match(await panel.locator('.effect').innerText(),/记录效果/)
    await options.first().click()
    assert.match(await panel.locator('.pair').innerText(),/当前效果1/)
    await fold()
    assert.equal(await submit.innerText(),'返回当前选择')
    await submit.click()
    assert.equal((await commands()).length,1)
    await submit.click()
    assert.deepEqual((await commands())[1].cardInstanceIds,['candidate-0'])
    cases++

    await set('reveal',0,0)
    assert.match(await panel.locator('.effect').innerText(),/记录效果/)
    await submit.click()
    assert.deepEqual((await commands())[2].cardInstanceIds,[])
    await page.evaluate(()=>{
      const g=window.__l12State.game
      g.prompts=[]
      g.waitingPrompt={kind:'disaster-pick',playerIndex:1,playerName:'乙'}
    })
    await panel.locator('h1').filter({hasText:'等待对方选用'}).waitFor()
    assert.equal(await panel.locator('[data-tutorial-action="confirm-prompt"]').count(),0)
    await history.first().click()
    await submit.click()
    assert.equal((await commands()).length,3)
    cases++

    if(width>=1000){
      await set('pick',3,2,true)
      assert.equal(await history.count(),2)
      await options.last().click()
      assert(await submit.isDisabled())
      await options.first().click()
      await submit.click()
      assert.deepEqual((await commands())[3].cardInstanceIds,['candidate-2','candidate-0'])
      cases++
    }
  }
  assert.deepEqual(errors,[])
  console.log('Disaster draft passed:',cases,'cases')
} finally {await browser.close()}
