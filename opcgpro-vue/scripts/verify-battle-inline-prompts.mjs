import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'

const require = createRequire(import.meta.url)
const { chromium } = require(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
const base = process.argv[2] || 'http://127.0.0.1:5193/__l12_battle_preview__'
const viewports = [[320,568],[360,800],[390,844],[430,932],[568,320],[667,375],[844,390],[932,430]]
const screenshotOut = process.env.L12_INLINE_PROMPT_OUT
if (screenshotOut) fs.mkdirSync(screenshotOut, { recursive: true })
const browser = await chromium.launch({ headless: true, channel: 'msedge' })
let passed = 0

async function open(page, query, mobile = true) {
  await page.goto(`${base}?${mobile ? 'mobile=1&canvas=1&' : ''}${query}`, { waitUntil: 'domcontentloaded' })
  await page.locator('.inline-prompt-controls, .morale-decision-panel').first().waitFor()
}
async function checkBounds(page, selector, width, height) {
  const bounds = await page.locator(selector).boundingBox()
  assert(bounds && bounds.x >= 0 && bounds.y >= 0 && bounds.x + bounds.width <= width + 1 && bounds.y + bounds.height <= height + 1,
    `${selector} within ${width}x${height}: ${JSON.stringify(bounds)}`)
}
async function sentChoice(page) {
  return page.evaluate(() => window.__sentCommands?.at(-1)?.command)
}

try {
  const context = await browser.newContext()
  const page = await context.newPage()
  page.setDefaultTimeout(10000)
  // Open hands are keyed by instance, including when the artwork repeats.
  for (const [width,height] of [[1600,900],[1280,720],[844,390],[568,320],[390,844],[320,568]]) {
    await page.setViewportSize({width,height})
    const stage = page.locator('.mulligan-stage')
    const cards = stage.locator('.mulligan-card')
    const swap = stage.locator('[data-tutorial-action="confirm-mulligan"]')
    const setup = async (count,timed) => {
      await page.goto(base+'?canvas=1&field=empty&opening-fixture=1&opening-phase=Mulligan&hand='+count
        +(timed?'&rankedClock=1&activePlayer=0&operationMs=42500':'')+(width<1000?'&mobile=1':''))
      await stage.waitFor()
      assert.equal(await cards.count(),count)
      assert.equal(await stage.locator('[role=timer]').count(),timed?1:0)
      assert(await swap.isDisabled())
      return cards.evaluateAll(nodes => nodes.map(node => node.dataset.tutorialMulliganCard))
    }
    const ids = await setup(6,true)
    assert.match(await stage.locator('[role=timer]').innerText(),/超时将保留全部手牌/)
    await cards.first().click()
    await cards.first().press('Space')
    assert(await swap.isDisabled())
    await cards.first().press('Enter')
    await cards.last().click()
    assert.equal(await swap.innerText(),'换掉 2 张')
    assert(await stage.locator('.mulligan-card-row').evaluate(row => {
      const card = row.querySelector('.mulligan-card')
      const face = card.querySelector('.l12-card-image')
      return row.scrollWidth <= row.clientWidth+1 && row.scrollHeight <= row.clientHeight+1
        && face.offsetWidth >= 76 && Math.abs(face.offsetHeight - face.offsetWidth*1.4) < 2
        && card.offsetHeight === face.offsetHeight
    }), 'six cards must fit fully at '+width+'x'+height)
    await checkBounds(page,'.mulligan-stage footer',width,height)
    await checkBounds(page,'.mulligan-stage [role=timer]',width,height)
    await stage.locator('.prompt-minimize').click()
    const expand = page.locator('.prompt-minimized-bar button')
    await expand.waitFor()
    if (width >= 1000) {
      const action = page.locator('.l12-actions button:visible').first()
      assert(await action.evaluate(button => {
        const {x,y,width,height} = button.getBoundingClientRect()
        return button.contains(document.elementFromPoint(x+width/2,y+height/2))
      }), 'the folded hand must leave the normal action accessible')
    }
    assert(!await sentChoice(page))
    await expand.click()
    assert.equal(await stage.locator('[aria-pressed=true]').count(),2)
    await swap.click()
    assert.deepEqual(await sentChoice(page),{type:'mulligan',cardInstanceIds:[ids[0],ids[5]]})
    assert.equal(await page.evaluate(() => window.__sentCommands.length),1)
    passed++

    await setup(12,false)
    await cards.first().click()
    await cards.last().click()
    assert.equal(await swap.innerText(),'换掉 2 张')
    await page.keyboard.press('Escape')
    await expand.click()
    assert.equal(await swap.innerText(),'换掉 2 张')
    await stage.locator('[data-tutorial-action="keep-all-mulligan"]').click()
    assert.deepEqual(await sentChoice(page),{type:'mulligan',cardInstanceIds:[]})
    passed++

    await setup(5,true)
    await cards.nth(2).click()
    await page.evaluate(() => {
      const {game,rankedClock} = window.__l12State
      game.players[0].hand.splice(2,1)
      game.firstPlayer = 1
      rankedClock.paused = true
    })
    await stage.getByText('计时已暂停').waitFor()
    assert.match(await stage.locator('header').innerText(),/我方后手/)
    assert(await swap.isDisabled())
    await page.evaluate(() => {
      const clock = window.__l12State.rankedClock
      clock.paused = false
      clock.players[0].operationRemainingMs = 0
    })
    await stage.getByText('等待服务器处理').waitFor()
    await page.evaluate(() => { window.__l12State.game.players[0].mulliganDone = true })
    await stage.waitFor({state:'hidden'})
    assert(!await sentChoice(page))
    passed++
  }

  // Fixed costs stay on the battlefield. Keep the same IDs on the hand strip
  // and in the player mat, including rested cards and cards with a reset lock.
  for (const [width, height] of [[1600,900],[1280,720],[844,390],[568,320],[390,844],[320,568]]) {
    await page.setViewportSize({width,height})
    const phone = width < 1000
    const panel = page.locator('.morale-decision-panel')
    const reset = panel.getByRole('button',{name:'重选'})
    const primary = panel.locator('button.primary')
    const mat = page.locator('.my-half .morale-orb.payable')
    const tokens = phone ? panel.locator('.choices button') : mat
    const setup = async (payment = false, quantity = 5) => {
      await page.goto(base+'?canvas=1&field=full&morale='+quantity+(phone?'&mobile=1':''))
      await page.locator('.my-half .formation-slot').first().waitFor()
      const ids = await page.evaluate(payment => {
        const g = window.__l12State.game
        const me = g.players[0]
        const validChoices = me.morale.map(card => card.instanceId)
        const kind = payment ? 'resource-payment' : 'resource-return'
        me.morale.forEach((card, i) => {
          card.tapped = !payment && (i === 1 || i === 3)
          card.cannotUntapAtNextReset = !payment && i === 1
        })
        me.master.masterName = '杨戬'
        const presentation = payment ? {title:'关羽',situation:'〈关羽〉需要支付2份资源才能继续。可用资源为士气。',
          instruction:'请选择恰好2份可用资源并确认；也可以取消当前操作。',paymentStatus:'pending',
          paymentSummary:'2份资源（士气）',submissionConsequence:'支付所选的2份资源。'} :
          {title:'杨戬',situation:'〈杨戬〉需要返还2张可选士气才能继续。',
           instruction:'请选择恰好2张符合条件的士气并确认；也可以选择不发动。'}
        g.prompts = [{promptId:'fixed-morale',kind,playerIndex:0,text:'选择士气',presentation,
          data:{choiceMode:kind,cancel:payment?'取消打出':'不发动'},minChoose:2,maxChoose:2,
          validChoices:[...validChoices,'cancel'],step:1,createdRevision:1,controller:0}]
        g.revision++
        return validChoices
      },payment)
      await panel.waitFor()
      assert.equal(await tokens.count(),quantity)
      assert.equal(await page.locator('.mobile-morale-overlay,.resource-payment-controls').count(),0)
      assert.equal(await page.locator('.my-half .resource-morale-stack.choosing-morale').count(),1)
      assert.equal(await page.locator('.resource-morale-stack.choosing-morale').count(),1)
      assert(await primary.isDisabled())
      await checkBounds(page,'.morale-decision-panel',width,height)
      assert(await panel.evaluate(node => node.scrollWidth <= node.clientWidth+1))
      if (phone) {
        assert(await panel.evaluate(node => {
          const bar = node.getBoundingClientRect()
          return [...document.querySelectorAll('.my-half .formation-slot')].every(slot => {
            const box = slot.getBoundingClientRect()
            return box.bottom <= bar.top+1 || box.right <= bar.left+1 || box.left >= bar.right-1
          })
        }), 'strip must not cover either formation row')
      }
      return ids
    }
    const ids = await setup()
    assert.match(await panel.innerText(), /将剩 3 张/)
    const getIds = locator => locator.evaluateAll(nodes => nodes.map(n=>n.getAttribute('data-tutorial-payment-resource')))
    assert.deepEqual(await getIds(tokens), [ids[0],ids[2],ids[4],ids[1],ids[3]])
    await tokens.nth(3).click()
    await tokens.nth(0).click()
    assert.equal(await page.locator('.my-half .morale-orb.selected').count(),2)
    await reset.click()
    assert.equal(await page.locator('.my-half .morale-orb.selected').count(),0)
    assert(await primary.isDisabled())
    await tokens.nth(2).click()
    await panel.locator('.fold').click()
    await panel.waitFor({state:'detached'})
    if (phone) assert(await page.locator('.mobile-primary-hand').isVisible())
    await page.locator(phone ? '.board-control-restore' : '.payment-dock-restore').click()
    assert.equal(await tokens.nth(2).getAttribute('aria-pressed'),'true')
    assert(!await sentChoice(page))
    await tokens.nth(3).click()
    await primary.click()
    assert.deepEqual((await sentChoice(page)).cardInstanceIds, [ids[4],ids[1]])
    assert.equal(await page.evaluate(() => window.__sentCommands.length),1)
    passed++

    const many = await setup(true,12)
    assert.doesNotMatch(await panel.innerText(),/将剩/)
    if (phone) assert(await panel.locator('.choices').evaluate(el => el.scrollWidth > el.clientWidth))
    await tokens.last().click()
    await tokens.first().click()
    await page.evaluate(id => {
      const g = window.__l12State.game
      g.prompts[0].data.lockedChoices = id
      g.revision++
    },many[0])
    await reset.click()
    assert.equal(await tokens.first().getAttribute('aria-pressed'),'true')
    assert(await primary.isDisabled())
    await tokens.last().click()
    await primary.click()
    assert.deepEqual((await sentChoice(page)).cardInstanceIds,[many[0],many[11]])
    passed++

    await setup()
    await tokens.first().click()
    await page.evaluate(() => {
      const g = window.__l12State.game
      g.prompts[0].validChoices.shift()
      g.revision++
    })
    await panel.getByText('0 / 2').waitFor()
    assert(await primary.isDisabled())
    await panel.getByRole('button',{name:'不发动'}).click()
    assert.deepEqual((await sentChoice(page)).cardInstanceIds,['cancel'])
    passed++

    await setup(true)
    await page.evaluate(() => {
      const g = window.__l12State.game
      g.players[0].morale[0].isGodPower = true
      g.revision++
    })
    await page.locator('.resource-payment-controls').waitFor()
    assert.equal(await panel.count(),0)
    if (phone) {
      await page.locator('.my-half .resource-morale-summary').click()
      await page.locator('.mobile-morale-overlay .mobile-morale-choice.god-power').waitFor()
    }
    assert(!await sentChoice(page))
    passed++
  }
  // A single manual effect still needs its own confirmation. Opening, folding
  // and revalidating the panel are read-only on desktop and the rotated dock.
  for (const [width, height] of [[1600,900],[844,390],[568,320],[390,844],[320,568]]) {
    await page.setViewportSize({ width, height })
    const panel = page.locator('.active-ability-panel')
    const ability = id => panel.locator('[data-tutorial-ability="'+id+'"]')
    const source = page.locator('.my-half .formation-slot').first()
    const setup = async () => {
      await page.goto(base+'?canvas=1&field=full&morale=5'+(width < 1000 ? '&mobile=1' : ''))
      await source.waitFor()
      return page.evaluate(() => {
        const g = window.__l12State.game
        const me = g.players[0], card = me.field[0][0]
        g.activePlayer = g.you
        g.phase = 'Main'
        g.round = 7
        const trigger = {id:'automatic',label:'触发效果',triggerOnly:true}
        me.master = {...me.master,masterId:'S01-01M1',masterName:'杨戬',abilities:[
          {id:'drawCycle',enabled:false,label:'换牌',disabledReason:'该效果本回合已经发动'},
          {id:'nonLethal',enabled:true,label:'非致命'},trigger,
        ]}
        me.relic = {...card,instanceId:'relic',cardId:'S01-0117',name:'山河社稷图',cardType:'artifact',abilities:[
          {id:'artifactDraw',enabled:true,label:'抽牌'}, {id:'artifactSearch',enabled:true,label:'检索'},
        ]}
        Object.assign(card,{cardId:'S01-0105',name:'刘备',tapped:false,abilities:[
          {id:'searchBrothers',label:'检索关羽/张飞',enabled:true},trigger,
        ]})
        g.revision++
        return card.instanceId
      })
    }
    const confirm = async (id, cardInstanceId) => {
      assert(!await sentChoice(page))
      await ability(id).click()
      assert.deepEqual(await sentChoice(page), {type:'activateAbility',cardInstanceId,ability:id})
      assert.equal(await page.evaluate(() => window.__sentCommands.length), 1)
      await panel.waitFor({state:'detached'})
      passed++
    }
    await setup()
    await page.locator('.my-half .mini-master').click()
    await ability('nonLethal').waitFor()
    assert.equal(await panel.locator('.ability-row').count(), 2)
    assert(await ability('drawCycle').isDisabled())
    assert.match(await panel.innerText(), /本回合已发动/)
    await panel.locator('.master-minimize').click()
    await page.locator('.master-minimized button').click()
    await panel.locator('.master-close').click()
    assert(!await sentChoice(page))
    await page.locator('.my-half .mini-master').click()
    await confirm('nonLethal', 'S01-01M1')

    await setup()
    await page.locator('.my-half .relic-zone .card-tile').first().click()
    await ability('artifactSearch').waitFor()
    await checkBounds(page,'.active-ability-panel',width,height)
    assert.match(await panel.innerText(), /全部放回底部/)
    await panel.locator('.faction-close').click({trial:true})
    await panel.locator('.faction-minimize').click()
    await page.locator('.faction-minimized-bar button').click()
    await confirm('artifactSearch','relic')

    await setup()
    const launch = page.locator('.field-actions .card-ability-action')
    await source.click()
    await launch.click()
    await ability('searchBrothers').waitFor()
    assert.equal(await panel.locator('.ability-row').count(),1)
    assert.match(await panel.innerText(), /重洗牌库/)
    assert.equal(await launch.count(),0)
    await page.keyboard.press('Escape')
    await page.locator('.faction-minimized-bar button').click()
    await page.evaluate(() => {
      const g = window.__l12State.game, row = g.players[0].field[0]
      row[0] = {...row[0],abilities:[{...row[0].abilities[0],enabled:false,disabledReason:'已休整'}]}
      g.revision++
    })
    await panel.getByText('已休整').waitFor()
    assert(await ability('searchBrothers').isDisabled())
    await page.evaluate(() => {
      const g = window.__l12State.game, row = g.players[0].field[0]
      row[0] = {...row[0],instanceId:'replacement'}
      g.revision++
    })
    await panel.waitFor({state:'detached'})
    assert(!await sentChoice(page))
    passed++
    const fresh = await setup()
    await source.click()
    await launch.click()
    await confirm('searchBrothers',fresh)

    // 服部半藏 is still actionable when covered and known to the owner.
    await setup()
    await page.evaluate(() => {
      const g = window.__l12State.game
      Object.assign(g.players[0].field[0][0],{cardId:'S01-0415',name:'服部半藏',hidden:true,identityKnown:true,
        abilities:[{id:'revealHidden',enabled:true,label:'主动：翻回正面，作为军团恢复公开状态。'}]})
      g.revision++
    })
    await source.click()
    await launch.click()
    await ability('revealHidden').waitFor()
    assert.match(await panel.innerText(), /翻回正面/)
    await page.evaluate(() => {
      const g = window.__l12State.game
      g.players[0].field[0][0].identityKnown = false
      g.revision++
    })
    await panel.waitFor({state:'detached'})
    assert.equal(await launch.count(),0)
    assert(!await sentChoice(page))
    passed++
  }
  // Field actions must stay beside the source on desktop, or inside the mobile dock.
  for (const [width, height] of [[1600,900],[1280,720],[844,390],[568,320],[390,844],[320,568]]) {
    await page.setViewportSize({ width, height })
    const mobile = width < 1000
    const menu = page.locator('.field-actions')
    const button = name => menu.getByRole('button', { name, exact: true })
    const slot = (row, col) => page.locator('.my-half .formation-slot[data-tutorial-row="'+row+'"][data-tutorial-slot="'+col+'"]')
    await page.goto(base+'?canvas=1&field=full&action-fixture=1&morale=5&trials=1&myTrials=1'+(mobile?'&mobile=1':''))
    await slot(0,0).waitFor()
    const [source, target] = await page.evaluate(() => {
      const g = window.__l12State.game
      const [me, opp] = g.players
      const card = me.field[0][0]
      me.field[1][0] = null
      card.ruleActions = [{id:'cavalryMove', label:'骑兵位移', enabled:true, targetKeys:['1:2']}]
      card.abilities.push({id:'trialAdvance', label:'试炼', enabled:true})
      g.round = 7
      g.revision++
      return [card.instanceId,opp.field[0][0].instanceId]
    })
    await slot(0,0).click()
    await button('进攻').waitFor()
    assert.deepEqual(await menu.locator('button').allTextContents(), ['进攻','移动','骑兵位移','发动','试炼'])
    assert.equal(await page.locator('.mobile-battle-dock__context .field-actions').count(),mobile?1:0)
    const hit = () => menu.locator('button').evaluateAll(buttons => buttons.length > 0 && buttons.every(button => {
      const b = button.getBoundingClientRect()
      return button.contains(document.elementFromPoint(b.x + b.width/2,b.y + b.height/2))
        && button.scrollWidth <= button.clientWidth + 1 && button.scrollHeight <= button.clientHeight + 1
    }))
    if (!mobile) {
      assert(await hit(), 'all five desktop actions must be reachable')
      const card = await slot(0,0).locator('.card-tile').boundingBox()
      assert((await menu.boundingBox()).x >= card.x + card.width)
    } else {
      for (const action of await menu.locator('button').all()) {
        await action.scrollIntoViewIfNeeded()
        await action.click({trial:true})
      }
    }
    await page.keyboard.press('Escape')
    await menu.waitFor({ state:'detached' })
    await slot(0,0).click()
    await button('进攻').waitFor()
    await slot(1,2).click()
    await menu.waitFor({ state:'detached' })
    assert(!await sentChoice(page))
    passed++
    // Move the fixture to the other edge and withdraw the rule actions while the menu is open.
    await page.evaluate(() => {
      const g = window.__l12State.game
      const row = g.players[0].field[0]
      ;[row[0],row[2]] = [row[2],row[0]]
      row[2].ruleActions = [{id:'cavalryMove', enabled:false, disabledReason:'本回合已位移'}]
      row[2].abilities = [{id:'disabled',enabled:false},{id:'passive',triggerOnly:true}]
      g.revision++
    })
    await slot(0,2).click()
    await button('进攻').waitFor()
    assert.deepEqual(await menu.locator('button').allTextContents(), ['进攻','移动'])
    if (!mobile) {
      const box = await menu.boundingBox()
      assert(box.x + box.width <= (await slot(0,2).locator('.card-tile').boundingBox()).x)
      assert(await hit())
    }
    await page.evaluate(() => { window.__l12State.game.players[0].field[0][2].tapped = true; window.__l12State.game.legalAttackTargets = {} })
    await menu.waitFor({ state:'detached' })
    assert(!await sentChoice(page))
    passed++
    await page.evaluate(({source, target}) => {
      const g = window.__l12State.game
      g.players[0].field[0][2].tapped = false
      g.legalAttackTargets = { [source]: [target,'master'] }
    }, {source, target})
    await button('进攻').click()
    await menu.waitFor({state:'detached'})
    await slot(1,2).click()
    assert(!await sentChoice(page), 'empty friendly slot must not send a play command during attack selection')
    await page.locator('.formation-slot.targetable').first().click()
    assert.deepEqual(await sentChoice(page), {type:'attack', cardInstanceId:source, target:{type:'legion',instanceId:target}})
    assert.equal(await page.evaluate(() => window.__sentCommands.length), 1)
    passed++
  }
  // Top-card choices submit one projected destination, never the preview instance.
  for (const [width,height] of [[1600,900],[1280,720],[844,390],[568,320],[390,844],[320,568]]) {
    await page.setViewportSize({width,height})
    await open(page,'canvas=1&field=full&board-target=1',width<1000)
    const stage=page.locator('.reveal-stage')
    const pick=id=>stage.locator('[data-tutorial-choice="'+id+'"]')
    const cases=[
      ['李靖',['top','bottom','recruit'],'recruit'],
      ['李靖',['top','bottom'],'top'],
      ['阿麦金',['hand','top','bottom'],'hand'],
      ['李牧',['play','bottom'],'bottom'],
      ['冲田总司',['play','hand'],'play'],
    ]
    for (const [source,choices,choice] of cases) {
      const key='reveal-'+choice
      await page.evaluate(({source,choices,key})=>{
        const state=window.__l12State
        const game=state.game
        state.pendingAction=false
        game.prompts=[{promptId:key,playerIndex:game.you,kind:'option',text:'展示牌库顶',
          activationId:'reveal',step:2,createdRevision:8,controller:game.you,minChoose:1,maxChoose:1,
          validChoices:choices,choiceLabels:{play:'无需消耗费用打出'},data:{
            previewPresentation:'handled-card',previewCardId:'shown',sourceName:source,
            'shown:zone':'牌库','shown:cardId':'S01-0107','shown:cardType':'legion','shown:name':'张飞',
            hand:'加入手牌',
          }}]
        game.revision++
      },{source,choices,key})
      await stage.waitFor()
      assert((await stage.locator('h2').innerText()).includes(source))
      assert.equal(await stage.locator('[data-tutorial-choice]').count(),choices.length)
      assert.equal(await page.locator('.prompt-choice-panel,.prompt-action-footer').count(),0)
      assert.equal(await pick('recruit').count(),Number(choices.includes('recruit')))
      assert(await stage.locator('button').evaluateAll(nodes=>nodes.every(el=>{
        const r=el.getBoundingClientRect()
        return Math.min(r.width,r.height)>=32 && r.left>=-1 && r.top>=-1
          && r.right<=innerWidth+1 && r.bottom<=innerHeight+1
          && el.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))
      })),source+' controls visible at '+width)
      if(choice==='recruit') {
        assert.match(await pick(choice).innerText(),/返还 1 张士气，活跃登场/)
        await stage.focus()
        await page.keyboard.press('Escape')
        await page.locator('.prompt-minimized-bar button').click()
        assert(await stage.locator('.reveal-fold').evaluate(el=>el===document.activeElement))
        await stage.locator('.reveal-fold').click()
        await page.evaluate(()=>{window.__l12State.game.revision++})
        await page.locator('.prompt-minimized-bar button').click()
        assert(!await sentChoice(page))
        assert(await pick(choice).evaluate(async button=>{
          window.__l12State.pendingAction=true
          await Promise.resolve()
          button.click()
          const locked=button.disabled
          window.__l12State.pendingAction=false
          return locked
        }))
        assert(!await sentChoice(page))
      }
      await pick(choice).click()
      const cmd=await sentChoice(page)
      assert.equal(cmd.type,'resolvePrompt')
      assert.equal(cmd.promptId,key)
      assert.equal(cmd.activationId,'reveal')
      assert.equal(cmd.step,2)
      assert.equal(cmd.createdRevision,8)
      assert.deepEqual(cmd.cardInstanceIds,[choice])
      passed++
    }
    await page.evaluate(()=>{
      const p=window.__l12State.game.prompts[0]
      p.data['shown:zone']='手牌'
    })
    await stage.waitFor({state:'detached'})
    await page.evaluate(()=>{
      const p=window.__l12State.game.prompts[0]
      p.data['shown:zone']='牌库'
      p.data['shown:cardId']='hidden-card'
    })
    assert.equal(await stage.count(),0)
    await page.evaluate(()=>{
      const p=window.__l12State.game.prompts[0]
      p.data['shown:cardId']='S01-0107'
      p.validChoices=['top','bottom','other']
    })
    assert.equal(await stage.count(),0)
    await page.evaluate(()=>{
      const p=window.__l12State.game.prompts[0]
      p.validChoices=['top','bottom']
      p.data.previewPresentation='information-card'
    })
    assert.equal(await stage.count(),0)
    assert.equal(await page.evaluate(()=>window.__sentCommands.length),cases.length)
    passed++
  }
  for (const [width, height] of viewports) {
    await page.setViewportSize({ width, height })
    await open(page, 'field=full&board-target=1&inline-rich=1')
    const targetBar = page.locator('.inline-prompt-controls')
    await checkBounds(page, '.inline-prompt-controls', width, height)
    const targetText = await targetBar.innerText()
    assert(targetText.includes('指定效果目标'), `target ${width}: brief title`)
    assert(!targetText.includes('第1格'), `target ${width}: no numbered slot`)
    await targetBar.getByRole('button', { name: '任务说明' }).click()
    assert(await targetBar.isHidden(), 'task details replace the board controls')
    const targetInfo = page.locator('.inline-prompt-info-overlay')
    for (const expected of ['指定效果目标','你的操作','需选择 1 至 2 项','〈同名测试军团〉','确认后']) assert((await targetInfo.innerText()).includes(expected), `target ${width}: ${expected}`)
    assert(await targetInfo.getByRole('button', { name: '返回选择' }).evaluate(element => document.activeElement === element), `target ${width}: focus enters sheet`)
    await checkBounds(page, '.inline-prompt-info-overlay', width, height)
    if (screenshotOut && (width === 320 || width === 568)) await page.screenshot({ path: path.join(screenshotOut, `target-info-${width}x${height}.png`) })
    await targetInfo.getByRole('button', { name: '返回选择' }).click()
    assert(await targetBar.getByRole('button', { name: '任务说明' }).evaluate(element => document.activeElement === element), `target ${width}: focus returns to task`)
    assert(await targetBar.getByRole('button', { name: '确认目标' }).isDisabled(), `target ${width}: selection required`)
    await page.locator('.my-half .formation-slot.targetable').first().click()
    await targetBar.getByRole('button', { name: '任务说明' }).click()
    assert((await targetInfo.innerText()).includes('我方前排左格'), `target ${width}: selected position: ${await targetInfo.innerText()}`)
    await targetInfo.getByRole('button', { name: '返回选择' }).click()
    if (screenshotOut && (width === 320 || width === 568)) await page.screenshot({ path: path.join(screenshotOut, `target-${width}x${height}.png`) })
    assert(await targetBar.getByRole('button', { name: '确认目标' }).isEnabled(), `target ${width}: can submit`)
    if (await targetBar.getByRole('button', { name: '最小化' }).count()) {
      await targetBar.getByRole('button', { name: '最小化' }).click()
      const restore = page.locator('.board-control-restore')
      assert((await restore.getAttribute('aria-label')).includes('需选择 1 至 2 项'), `target ${width}: task retained`)
      await restore.click()
      assert((await targetBar.innerText()).includes('已选 1/2'), `target ${width}: selection retained`)
    }
    await targetBar.getByRole('button', { name: '确认目标' }).click()
    assert.equal((await sentChoice(page))?.type, 'resolvePrompt', `target ${width}: submitted`)
    passed++

    await open(page, 'field=empty&board-slot=1&slot-opponent=1&inline-rich=1')
    await checkBounds(page, '.inline-prompt-controls', width, height)
    await page.locator('.inline-prompt-controls').getByRole('button', { name: '任务说明' }).click()
    const slotText = await page.locator('.inline-prompt-info-overlay').innerText()
    for (const expected of ['选择登场格位','对方前排中格','对方后排右格','点击高亮的格子即提交']) assert(slotText.includes(expected), `slot ${width}: ${expected} in ${slotText}`)
    assert(!slotText.includes('第2格'), `slot ${width}: no numbered slot`)
    await page.locator('.inline-prompt-info-overlay').getByRole('button', { name: '返回选择' }).click()
    await page.locator('.formation-slot.available').first().click()
    assert.equal((await sentChoice(page))?.type, 'resolvePrompt', `slot ${width}: submitted`)
    passed++

    await open(page, 'morale=5&morale-payment=1&payment-actions=1&inline-rich=1')
    await checkBounds(page, '.inline-prompt-controls', width, height)
    const resourceBar = page.locator('.inline-prompt-controls')
    await resourceBar.getByRole('button', { name: '任务说明' }).click()
    const resourceText = await page.locator('.inline-prompt-info-overlay').innerText()
    for (const expected of ['支付士气','需选择 2 项','已选择 0/2','待支付：2枚士气','确认后']) assert(resourceText.includes(expected), `resource ${width}: ${expected} in ${resourceText}`)
    await page.locator('.inline-prompt-info-overlay').getByRole('button', { name: '返回选择' }).click()
    assert(await resourceBar.getByRole('button', { name: '确认支付' }).isDisabled(), `resource ${width}: payment required`)
    await resourceBar.getByRole('button', { name: '不发动' }).click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds, ['skip'], `resource ${width}: skip`)
    passed++
  }
  await page.setViewportSize({ width: 667, height: 375 })
  await open(page, 'field=full&board-target=1&inline-rich=1&inline-long=1')
  await page.locator('.inline-prompt-controls').getByRole('button', { name: '任务说明' }).click()
  const longBody = page.locator('.inline-prompt-info-body')
  assert(await longBody.evaluate(element => element.scrollHeight > element.clientHeight), 'long task explanation scrolls inside sheet')
  await longBody.evaluate(element => { element.scrollTop = element.scrollHeight })
  const returnLobby = page.getByRole('button', { name: '返回大厅' })
  assert(await returnLobby.evaluate(element => { const box = element.getBoundingClientRect(); return element.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2)) }), 'return lobby stays reachable while task sheet is open')
  await page.locator('.inline-prompt-info-overlay').getByRole('button', { name: '返回选择' }).click()
  passed++
  await open(page, 'morale=5&morale-payment=1&payment-return=1&inline-rich=1')
  assert((await page.locator('.morale-strip').innerText()).includes('返还 2枚士气'), 'return is distinct from payment')
  passed++
  await open(page, 'morale=5&morale-payment=1&payment-actions=1&inline-rich=1')
  await page.locator('.my-half .resource-morale-summary').click()
  const picker = page.locator('.mobile-morale-overlay')
  await picker.waitFor()
  const pickerText = await picker.innerText()
  assert(await page.locator('.inline-prompt-controls').isHidden(), 'picker is the only active decision')
  assert(!pickerText.includes('待支付：'), 'fixed payment must not repeat the amount')
  for (const expected of ['同名测试军团','支付 2枚士气','已选择 0/2','确认支付','取消打出']) assert(pickerText.includes(expected), `morale picker: ${expected} in ${pickerText}`)
  if (screenshotOut) await page.screenshot({ path: path.join(screenshotOut, 'morale-picker-667x375.png') })
  await picker.locator('.mobile-morale-choice[aria-disabled="false"]').first().click()
  assert((await picker.innerText()).includes('已选择 1/2'), 'morale picker selected count')
  await picker.getByRole('button', { name: '最小化' }).click()
  const moraleRestore = page.locator('.mobile-morale-restore')
  assert((await moraleRestore.innerText()).includes('需选择 2 项'), 'morale minimized task retained')
  await moraleRestore.click()
  assert((await picker.innerText()).includes('已选择 1/2'), 'morale picker selection retained')
  await picker.getByRole('button', { name: '取消打出' }).click()
  assert.deepEqual((await sentChoice(page))?.cardInstanceIds, ['cancel'], 'morale cancel')
  passed++
  await open(page, 'morale=5&morale-payment=1&inline-rich=1')
  await page.locator('.my-half .resource-morale-summary').click()
  const payable = page.locator('.morale-strip .choices button:enabled')
  await payable.nth(0).click()
  await payable.nth(1).click()
  assert.match(await page.locator('.morale-strip .progress').innerText(), /已选\s*2 \/ 2/, 'two resources selected')
  await page.locator('.morale-strip').getByRole('button', { name: '确认支付' }).click()
  assert.equal((await sentChoice(page))?.cardInstanceIds?.length, 2, 'resource payment submits selected IDs')
  passed++
  await open(page, 'field=full&board-target=1&target-mixed=1&target-locked=1&morale=5&inline-rich=1')
  const mixedBar = page.locator('.inline-prompt-controls')
  await mixedBar.getByRole('button', { name: '任务说明' }).click()
  assert((await page.locator('.inline-prompt-info-overlay').innerText()).includes('待支付：1至2个战场对象'), 'mixed payment status')
  assert((await page.locator('.inline-prompt-info-overlay').innerText()).includes('我方前排左格'), 'locked candidate is named')
  await page.locator('.inline-prompt-info-overlay').getByRole('button', { name: '返回选择' }).click()
  await page.locator('.my-half .formation-slot.targetable').first().click()
  assert((await mixedBar.innerText()).includes('已选 1/2'), 'locked candidate cannot be deselected')
  await mixedBar.getByRole('button', { name: '确认费用' }).click()
  assert.equal((await sentChoice(page))?.type, 'resolvePrompt', 'mixed board payment submitted')
  passed++
  for (const [width, height] of [[568,320],[390,844]]) {
    await page.setViewportSize({ width, height })
    await open(page, 'field=full&morale=5&board-target=1&target-mixed-real=1&inline-rich=1')
    const ids = await page.evaluate(() => ({ legion: window.__l12State.game.players[0].field[0][0].instanceId,
      morale: window.__l12State.game.players[0].morale.slice(0,2).map(item => item.instanceId) }))
    const bar = page.locator('.inline-prompt-controls')
    assert(await bar.getByRole('button', { name: '确认费用' }).isDisabled(), `mixed ${width}: no premature submit`)
    await page.locator('.my-half .formation-slot.targetable').first().click()
    assert((await bar.innerText()).includes('已选 1/2'), `mixed ${width}: legion selected`)
    await page.locator('.my-half .resource-morale-summary').click()
    const drawer = page.locator('.mobile-morale-overlay')
    await drawer.waitFor()
    assert((await drawer.innerText()).includes('选择士气'), `mixed ${width}: drawer is interactive`)
    const resources = drawer.locator('.mobile-morale-choice[aria-disabled="false"]')
    assert.equal(await resources.count(), 2, `mixed ${width}: two legal resources`)
    await resources.first().click()
    assert((await drawer.innerText()).includes('已选择 2/2'), `mixed ${width}: merged count`)
    assert(await drawer.getByRole('button', { name: '确认费用' }).isEnabled(), `mixed ${width}: submit enabled`)
    if (screenshotOut) await page.screenshot({ path: path.join(screenshotOut, `mixed-manual-${width}x${height}.png`) })
    assert.equal(await page.evaluate(() => window.__sentCommands?.length ?? 0), 0, `mixed ${width}: no split pre-submit`)
    await drawer.getByRole('button', { name: '确认费用' }).click()
    const submitted = await sentChoice(page)
    assert.equal(submitted?.type, 'resolvePrompt', `mixed ${width}: one board-target command`)
    assert.deepEqual(new Set(submitted.cardInstanceIds), new Set([ids.legion,ids.morale[0]]), `mixed ${width}: legion and morale submitted together`)
    assert.equal(await page.evaluate(() => window.__sentCommands?.length ?? 0), 1, `mixed ${width}: exactly one command`)
    passed++

    await open(page, 'field=full&morale=5&board-target=1&target-mixed-real=1&target-mixed-unique=1&inline-rich=1')
    const unique = await page.evaluate(() => ({ legion: window.__l12State.game.players[0].field[0][0].instanceId,
      morale: window.__l12State.game.players[0].morale[0].instanceId }))
    const lockedBar = page.locator('.inline-prompt-controls')
    assert((await lockedBar.innerText()).includes('已选 1/2'), `unique ${width}: resource preselected`)
    await page.locator('.my-half .resource-morale-summary').click()
    const lockedDrawer = page.locator('.mobile-morale-overlay')
    const lockedResource = lockedDrawer.locator('.mobile-morale-choice[aria-disabled="false"]').first()
    assert.equal(await lockedResource.getAttribute('aria-pressed'), 'true', `unique ${width}: lock visible`)
    await lockedResource.click()
    assert.equal(await lockedResource.getAttribute('aria-pressed'), 'true', `unique ${width}: cannot deselect lock`)
    await lockedDrawer.getByRole('button', { name: '返回对局' }).click()
    await page.locator('.my-half .formation-slot.targetable').first().click()
    assert(await lockedBar.getByRole('button', { name: '确认费用' }).isEnabled(), `unique ${width}: board submit enabled`)
    await page.locator('.my-half .resource-morale-summary').click()
    assert(await lockedDrawer.getByRole('button', { name: '确认费用' }).isEnabled(), `unique ${width}: drawer submit enabled`)
    if (screenshotOut) await page.screenshot({ path: path.join(screenshotOut, `mixed-locked-${width}x${height}.png`) })
    await lockedDrawer.getByRole('button', { name: '确认费用' }).click()
    assert.deepEqual(new Set((await sentChoice(page)).cardInstanceIds), new Set([unique.legion,unique.morale]), `unique ${width}: one merged submission`)
    passed++

    await open(page, 'field=full&morale=5&board-target=1&target-mixed-real=1&target-mixed-cancel=1&inline-rich=1')
    await page.locator('.my-half .resource-morale-summary').click()
    const exitDrawer = page.locator('.mobile-morale-overlay')
    await exitDrawer.getByRole('button', { name: '取消选择' }).click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds, ['cancel'], `mixed ${width}: cancel uses current prompt`)
    await open(page, 'field=full&morale=5&board-target=1&target-mixed-real=1&inline-rich=1')
    await page.locator('.my-half .resource-morale-summary').click()
    await page.locator('.mobile-morale-overlay').getByRole('button', { name: '不发动' }).click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds, ['skip'], `mixed ${width}: skip uses current prompt`)
    passed++
  }
  for (const [width,height] of [[1440,900],[844,390],[320,568]]) {
    await page.setViewportSize({width,height})
    await open(page, 'canvas=1&field=full&board-target=1', width < 1000)
    const ids = await page.evaluate(() => {
      const game = window.__l12State.game
      const [a,b] = game.players[1].field.flat().filter(Boolean)
      const source = game.players[0].hand[1]
      a.troops = 5000
      Object.assign(game.prompts[0], {
        kind:'enemy-legion', text:'选择目标', validChoices:[a.instanceId,b.instanceId,'skip'],
        sourceInstanceId:source.instanceId, sourceCardId:source.cardId, minChoose:1, maxChoose:1,
        data:{choiceMode:'board-target', [a.instanceId+':previewTroops']:'1000'},
      })
      game.revision++
      return [a.instanceId,b.instanceId]
    })
    const bar = page.locator('.inline-prompt-controls')
    const button = bar.getByRole('button', {name:'确认目标'})
    const slot = i => page.locator(`.formation-slot:has([data-card-instance-id="${ids[i]}"])`)
    const line = page.locator('.board-target-line .trail')
    assert(await button.isDisabled(), 'no implicit first choice')
    assert.equal(await line.count(),0)
    await slot(0).click()
    await line.waitFor()
    assert.match(await line.getAttribute('d'), /^M .* Q /)
    assert((await bar.innerText()).includes(width > 1000 ? '兵力将从 5000 降至 1000' : '将降至 1000'))
    if (width > 1000) {
      const box = await bar.boundingBox()
      assert(box.x > width * .73 && box.y > height * .27, 'decision stays at the record')
      await bar.getByRole('button',{name:'重选'}).click()
    } else {
      await slot(0).click()
    }
    assert(await button.isDisabled())
    assert.equal(await line.count(),0)
    await slot(0).click()
    await slot(1).click()
    assert.equal(await page.locator('.formation-slot.prompt-selected').count(),1)
    assert(!(await bar.innerText()).includes('将降至'), 'values may not follow a different target')
    assert(!(await bar.innerText()).includes('将从'), 'unprojected targets show no predicted change')
    await page.evaluate(() => {
      const game = window.__l12State.game
      game.prompts[0].validChoices.splice(1,1)
      game.revision++
    })
    await line.waitFor({state:'detached'})
    assert(await button.isDisabled(), 'retracted target is never submitted')
    await slot(0).click()
    await button.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,[ids[0]])
    passed++
  }
  await page.setViewportSize({ width: 1440, height: 810 })
  await open(page, 'field=full&board-target=1&inline-rich=1', false)
  await checkBounds(page, '.inline-prompt-controls', 1440, 810)
  assert((await page.locator('.inline-prompt-controls').innerText()).includes('指定效果目标'), 'desktop prompt title')
  passed++
  for (const [width,height] of [[1440,900],[844,390],[568,320],[320,568]]) {
    await page.setViewportSize({width,height})
    const bar = page.locator('.hand-decision')
    const confirm = bar.locator('.primary')
    const cards = page.locator('.l12-hand .choosing')
    const pick = i => cards.nth(i).locator('.card-tile').click()
    async function setup(kind, count, alternate) {
      await open(page, 'canvas=1&field=full&hand=7&board-target=1', width < 1000)
      const ids = await page.evaluate(({kind,count,alternate}) => {
        const game = window.__l12State.game
        const ids = game.players[game.you].hand.map(card => card.instanceId)
        game.prompts = [{
          promptId:'hand-' + kind, playerIndex:game.you, kind, text:'选择手牌',
          validChoices:ids.slice(1).concat(alternate ? [alternate] : []),
          minChoose:count, maxChoose:count, choiceLabels:{}, activationId:'payment', step:2,
          data:alternate === 'cancel' ? {allowCancel:'true'} : count === 1 ? {choiceMode:'instant'} : {},
          presentation:{title:'手牌选择', situation:'', waitingSummary:'', choiceConsequences:{},
            instruction:alternate === 'decline' ? '放弃则本次抵挡无效。' : '选择手牌'},
        }]
        game.revision++
        return ids
      }, {kind,count,alternate})
      await bar.waitFor()
      await checkBounds(page,'.hand-decision',width,height)
      assert.equal(await page.locator('.prompt-choice-panel:visible').count(),0)
      assert(await confirm.isDisabled())
      return ids
    }
    const ids = await setup('discard-cost',1,'cancel')
    await pick(0)
    assert(await confirm.isDisabled(), 'ineligible card')
    await pick(1)
    await pick(2)
    assert.equal(await cards.locator('.hand-choice').count(),1)
    assert.equal(await cards.nth(2).locator('.hand-choice').innerText(),'弃置')
    assert(!await sentChoice(page), 'no command before confirmation')
    await confirm.click()
    const sent = await sentChoice(page)
    assert.deepEqual(sent?.cardInstanceIds,[ids[2]])
    assert.equal(sent?.activationId,'payment')
    assert.equal(sent?.step,2)
    passed++
    await setup('discard-cost',1,'cancel')
    await pick(2)
    await bar.getByRole('button',{name:'返回重选'}).click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['cancel'])
    passed++
    const many = await setup('discard',2)
    assert.equal(await bar.getByRole('button',{name:'返回重选'}).count(),0)
    await pick(1)
    assert(await confirm.isDisabled())
    await pick(2)
    await pick(3)
    assert.equal(await cards.locator('.hand-choice').count(),2)
    await pick(2)
    assert(await confirm.isDisabled())
    await pick(3)
    if (width < 1000) {
      await bar.getByRole('button',{name:'最小化'}).click()
      await page.locator('.board-control-restore').click()
      await bar.getByRole('button',{name:'任务说明'}).click()
      await page.locator('.inline-prompt-info-overlay').getByRole('button',{name:'返回选择'}).click()
    }
    await page.evaluate(() => {
      const game = window.__l12State.game
      game.prompts[0].validChoices.splice(2,1)
      game.revision++
    })
    assert(await confirm.isDisabled(), 'withdrawn choice invalidated')
    await pick(2)
    await confirm.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,[many[1],many[2]])
    passed++
    await setup('discard-or-decline',2,'decline')
    await pick(1)
    assert.match(await bar.innerText(),/抵挡无效/)
    await bar.getByRole('button',{name:'放弃支付'}).click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['decline'])
    passed++
    await setup('hand-card',1)
    await pick(1)
    assert.equal(await cards.nth(1).locator('.hand-choice').innerText(),'已选')
    assert(!await sentChoice(page))
    await page.evaluate(() => {
      const game = window.__l12State.game
      game.prompts[0].step++
      game.revision++
    })
    assert(await confirm.isDisabled(), 'new step starts empty')
    await page.evaluate(() => {
      const game = window.__l12State.game
      game.prompts[0].data.selectionConstraint = 'distinct-card-names'
      game.revision++
    })
    await bar.waitFor({state:'detached'})
    await page.locator('.prompt-choice-panel').waitFor()
    passed++
  }
  for (const [width,height] of [[1600,900],[844,390],[568,320],[390,844]]) {
    await page.setViewportSize({width,height})
    await open(page,'canvas=1&field=full&board-target=1',width < 1000)
    const stage = page.locator('.library-stage')
    const cards = stage.locator('.library-card')
    const confirm = stage.locator('.library-confirm')
    const expand = page.locator('.prompt-minimized-bar button')
    const setup = n => page.evaluate(n => {
      const game = window.__l12State.game
      const ids = Array.from({length:n}, (_,i) => 'library-' + i)
      const data = { sourceName:'刘备', action:'liubei-search', cardSelection:'true', displayCardIds:ids.join('|') }
      ids.forEach((id,i) => {
        data[id + ':cardId'] = i%2 ? 'S01-0107' : 'S01-0106'
        data[id + ':cardType'] = 'legion'
        data[id + ':zone'] = '牌库'
        data[id + ':name'] = i%2 ? '张飞' : '关羽'
        if (n > 4) data[id + ':troops'] = String(i * 1000)
      })
      game.prompts = [{promptId:'lookup-' + n, playerIndex:game.you, kind:'search',
        validChoices:ids, minChoose:1, maxChoose:1, data, choiceLabels:{}, step:1, createdRevision:game.revision,
        text:'选择牌库中1张〈关羽〉或〈张飞〉加入手牌'}]
      game.revision++
    },n)
    await setup(4)
    await stage.waitFor()
    await checkBounds(page,'.library-fold',width,height)
    assert.equal(await cards.count(),2)
    assert.equal(await cards.locator('.count').count(),2)
    assert(await confirm.isDisabled())
    await cards.nth(1).click()
    await stage.locator('.library-fold').click()
    await expand.waitFor()
    await checkBounds(page,'.prompt-minimized-bar button',width,height)
    assert(await stage.isHidden())
    assert.match(await expand.innerText(),/1\/1/)
    assert(!await sentChoice(page))
    assert(await page.locator('.formation-slot').first().evaluate(el => {
      const r = el.getBoundingClientRect()
      return !document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)?.closest('.l12-prompt-overlay')
    }))
    await expand.click()
    assert.equal(await cards.nth(1).getAttribute('aria-pressed'),'true')
    await stage.locator('.library-meta button').click()
    assert.equal(await cards.count(),4)
    await cards.nth(3).click()
    await stage.locator('.library-meta button').click()
    assert.equal(await cards.nth(1).getAttribute('aria-pressed'),'true')
    passed++
    await setup(12)
    assert.equal(await cards.count(),12, 'different stats cannot be combined')
    assert(await confirm.isDisabled())
    const rail = stage.locator('.library-rail')
    const offset = await rail.evaluate(el => { el.scrollLeft=340; return el.scrollLeft })
    assert(offset > 100)
    await page.keyboard.press('Escape')
    await expand.click()
    await stage.waitFor()
    await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))))
    assert(Math.abs(await rail.evaluate(el => el.scrollLeft) - offset) < 2, 'restore library scroll '+width)
    assert(!await sentChoice(page))
    passed++
    await setup(4)
    await page.evaluate(() => {
      const p=window.__l12State.game.prompts[0]
      p.data.choiceMode='required-add'
      p.validChoices.pop()
      p.data['disabledChoice:library-3']='当前不可选择'
    })
    assert.equal(await cards.count(),4, 'preserve deck positions')
    assert(await cards.last().isDisabled())
    await cards.first().click()
    await stage.locator('.library-fold').click()
    await page.evaluate(() => { window.__l12State.game.prompts[0].step++ })
    await stage.waitFor()
    assert(await confirm.isDisabled(), 'selection cannot persist across steps')
    passed++
    await setup(4)
    await stage.locator('.library-meta button').click()
    await cards.last().click()
    await stage.locator('.library-meta button').click()
    await confirm.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['library-3'])
    assert.equal((await sentChoice(page))?.promptId,'lookup-4')
    passed++
    await open(page,'canvas=1&field=full&board-target=1',width < 1000)
    await setup(4)
    await page.evaluate(() => {
      const p=window.__l12State.game.prompts[0]
      p.kind='card'
      p.minChoose=0
      p.maxChoose=2
      p.data.action='starter-aeneas-search'
    })
    assert.equal(await cards.count(),4,'deploy copies remain individually selectable')
    assert.match(await confirm.innerText(),/不登场/)
    await cards.first().click()
    await cards.nth(2).click()
    await stage.locator('.library-fold').click()
    assert.match(await expand.innerText(),/2\/2/)
    await expand.click()
    await confirm.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['library-0','library-2'])
    passed++
    await open(page,'canvas=1&field=full&board-target=1',width < 1000)
    await setup(4)
    await page.evaluate(() => {
      const p=window.__l12State.game.prompts[0]
      p.kind='optional-card'
      p.data.choiceMode='optional-add'
      p.validChoices.push('skip')
      p.choiceLabels.skip='不加入手牌'
      p.data['library-0:zone']='墓地'
    })
    await stage.waitFor({state:'detached'})
    await page.evaluate(() => {
      const p=window.__l12State.game.prompts[0]
      p.data['library-0:zone']='牌库'
      p.data['library-0:cardId']='hidden-card'
    })
    assert(await stage.isHidden())
    await page.evaluate(() => {window.__l12State.game.prompts[0].data['library-0:cardId']='S01-0106'})
    await stage.getByRole('button',{name:'不加入手牌'}).click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['skip'])
    passed++
  }
  for (const [width,height] of [[1600,900],[844,390],[568,320],[390,844]]) {
    const mobile = width < 1000
    const size = mobile ? 8 : 10
    await page.setViewportSize({ width, height })
    const stage = page.locator('.grave-stage')
    const cards = stage.locator('.grave-grid button')
    const filter = stage.locator('.grave-tools button')
    const current = stage.locator('.grave-pages [aria-current]')
    const confirm = stage.locator('.grave-confirm')
    const go = n => stage.locator('.grave-pages').getByRole('button',{ name:String(n),exact:true }).click()
    async function setup(owner = 0) {
      await open(page,'canvas=1&field=full&piles=40&board-target=1',mobile)
      const ids = await page.evaluate(owner => {
        const game = window.__l12State.game
        const pile = game.players[owner].graveyard
        const ids = pile.map(c => c.instanceId)
        Object.assign(pile[39], {cardId:pile[0].cardId,name:pile[0].name})
        const legal = ids.filter((_,i) => i%5 !== 1)
        game.prompts = [{
          promptId:'grave-test',playerIndex:game.you,kind:'grave-card',step:1,activationId:'test',
          text:owner ? '选择两个军团' : '选择一个军团',minChoose:owner+1,maxChoose:owner+1,
          data:{sourceZone:'graveyard',cardSelection:'true',displayCardIds:[...legal,...ids.filter(id=>!legal.includes(id))].join('|')},
          validChoices:owner ? [...legal,'skip'] : legal,choiceLabels:{skip:'取消整次发动'}
        }]
        game.revision++
        return ids
      },owner)
      await stage.waitFor()
      return ids
    }
    let ids = await setup()
    assert.equal(await cards.count(),size)
    assert(await cards.nth(1).isDisabled(),'unavailable cards keep their positions')
    assert(await confirm.isDisabled(),'preview does not select a card')
    for (const selector of ['.grave-fold','.grave-confirm','.grave-pages','.grave-grid']) await checkBounds(page,selector,width,height)
    const grid = await stage.locator('.grave-grid').boundingBox()
    const x = grid.x + grid.width/2, y = grid.y + grid.height/2
    await page.mouse.move(x,y)
    await page.mouse.down()
    await page.mouse.move(width < height ? x : x-65,width < height ? y-65 : y)
    await page.mouse.up()
    assert.equal(await current.innerText(),'2')
    assert(await confirm.isDisabled(),'swipe does not select a card')
    passed++
    await go(3)
    await cards.nth(23-2*size).click()
    await go(1)
    assert.match(await stage.locator('.grave-location').innerText(),/已选第 24 张/)
    await stage.locator('.grave-location button').click()
    assert.equal(await current.innerText(),'3')
    await filter.click()
    assert.match(await stage.locator('.grave-tools').innerText(),/\/ 32/)
    await go(2)
    await page.keyboard.press('Escape')
    const expand = page.locator('.prompt-minimized-bar button')
    assert.match(await expand.innerText(),/1\/1/)
    await expand.click()
    assert.equal(await current.innerText(),'2')
    assert.equal(await filter.getAttribute('aria-pressed'),'true')
    assert(!await sentChoice(page))
    await confirm.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,[ids[23]])
    assert.equal((await sentChoice(page))?.promptId,'grave-test')
    passed++
    ids = await setup(1)
    assert.match(await stage.innerText(),/对方墓地/)
    await go(40/size)
    await cards.last().click()
    assert(await confirm.isDisabled())
    await go(1)
    await cards.first().click()
    assert.equal(await cards.first().locator('span').last().innerText(),'2')
    await stage.locator('.grave-fold').click()
    await expand.click()
    await confirm.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,[ids[39],ids[0]],'distinct instances in selection order')
    passed++
    await setup(1)
    await cards.first().click()
    await stage.getByRole('button',{name:'取消整次发动',exact:true}).click()
    await confirm.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['skip'])
    passed++
    ids = await setup()
    await cards.first().click()
    await page.evaluate(id => { window.__l12State.game.prompts[0].validChoices = [id] },ids[39])
    assert(await confirm.isDisabled(),'stale choice removed')
    assert.equal(await current.innerText(),String(40/size))
    await cards.last().click()
    await stage.locator('.grave-fold').click()
    await page.evaluate(() => { window.__l12State.game.prompts[0].step++ })
    await stage.waitFor()
    assert(await confirm.isDisabled())
    await page.evaluate(id => { window.__l12State.game.prompts[0].data[id+':cardId']='hidden-card' },ids[0])
    assert(await stage.isHidden(),'no graveyard preview for hidden cards')
    assert(!await sentChoice(page))
    passed++
  }
  for (const [width,height] of [[1440,810],[844,390],[568,320],[390,844]]) {
    const mobile = width < 1000
    await page.setViewportSize({width,height})
    const dock = page.locator('.counter-dock')
    const submit = dock.locator('.counter-confirm')
    const fold = dock.locator('.counter-fold')
    const pick = id => dock.locator('[data-tutorial-choice="'+id+'"]').click()
    const project = ({many=false,target=false,hand=false}={})=>{
      const game=window.__l12State.game, [self,other]=game.players
      game.activePlayer=1
      const card=(id,name,i)=>({...self.field[1][i],instanceId:'reply-'+i,cardId:id,cardType:'tactic',name,hidden:true,identityKnown:true,imageUrl:undefined,subType:'反击',troops:0,baseTroops:0})
      const first=card('S01-0018','落穴陷阱',1)
      self.field[1][1]=first
      if(many)self.field[1][2]=card('S01-0019','伏击',2)
      const source=other.field[0][0]
      const make=(id,c)=>({stackItemId:id,sourceInstanceId:c.instanceId,sourceName:c.name,sourceCardId:c.cardId,controller:1,trigger:'enter',text:'从士气牌库追加一张士气。',targets:[],publicTargetLabels:[],negated:false})
      const stack=[make('effect-1',source)]
      if(many||target)stack.push(make('effect-2',other.field[1][1]))
      const text=stack.map(i=>'对手使用〈'+i.sourceName+'〉\n时点：登场时\n'+i.text+'\n是否响应？').join('\n\n')
      game.effectStack=stack
      const validChoices=target?['effect-1','effect-2','cancel']:['reply-1',...(many?['reply-2']:[]),...(hand?[self.hand[0].instanceId]:[]),'pass']
      const data=target?{responseId:first.instanceId,cancel:'取消发动'}:{choiceMode:'instant',responseTargetIds:'[]'}
      for(const item of stack)data[item.stackItemId]='对手使用〈'+item.sourceName+'〉\n'+item.text
      game.prompts=[{promptId:target?'counter-target':'counter',playerIndex:0,kind:target?'response-target':'response',text:target?'选择本次响应的效果对象':text,validChoices,minChoose:1,maxChoose:1,data,choiceLabels:{pass:'不响应',cancel:'取消发动'},createdRevision:1,controller:0,step:1,presentation:{title:'是否响应',situation:text,instruction:'请选择1张可响应的卡牌，或选择“不响应”。'}}]
      game.revision++
      return {source:source.instanceId,hand:self.hand[0].instanceId}
    }
    async function createResponse(opts = {}) {
      await open(page,'canvas=1&field=full&board-target=1',mobile)
      const result = await page.evaluate(project,opts)
      await dock.waitFor()
      return result
    }
    const checkActions = async () => {
      await checkBounds(page,'.counter-confirm',width,height)
      assert(await submit.evaluate(el => {
        const rect = el.getBoundingClientRect()
        return el.contains(document.elementFromPoint(rect.x+rect.width/2,rect.y+rect.height/2))
      }),'confirmation must not be clipped '+width)
    }
    await createResponse()
    await checkActions()
    assert.equal(await page.locator('.counter-source').count(),1)
    assert.equal(await page.locator('.counter-picked').count(),1)
    assert.equal(await page.locator('.l12-prompt-overlay .prompt-choice-panel').count(),0)
    await dock.locator('header button').first().click()
    assert.match(await dock.locator('.declaration').innerText(),/从士气牌库/)
    await page.keyboard.press('Escape')
    await dock.locator('.counter-restore').click()
    assert(!await sentChoice(page))
    await pick('pass')
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['pass'])
    passed++
    const { hand } = await createResponse({many:true,hand:true})
    await checkActions()
    await page.locator('.my-half .formation-slot.counter-ready').last().click()
    assert.equal(await dock.locator('[aria-pressed=true]').getAttribute('data-tutorial-choice'),'reply-2')
    await fold.click()
    await dock.locator('.counter-restore').click()
    assert.equal(await dock.locator('[aria-pressed=true]').getAttribute('data-tutorial-choice'),'reply-2')
    assert(!await sentChoice(page))
    await submit.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['reply-2'])
    assert.equal((await sentChoice(page))?.promptId,'counter')
    passed++
    await createResponse({hand:true})
    await page.locator('.hand-card-wrap[data-flip-id="'+hand+'"]').first().click()
    assert.equal(await dock.locator('[aria-pressed=true]').getAttribute('data-tutorial-choice'),hand)
    assert(!await sentChoice(page))
    await submit.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,[hand])
    passed++
    await createResponse({target:true})
    assert(await submit.isDisabled())
    assert.deepEqual(await dock.locator('.order').allTextContents(),['2','1'])
    await page.evaluate(() => {
      const g=window.__l12State.game
      g.effectStack[0].publicTargetLabels=['我方军团']
      g.prompts[0].data['effect-1:responseTargetIds']=JSON.stringify([g.players[0].field[0][1].instanceId])
      g.prompts[0].data['effect-1:responsePaidCostSummary']='弃置1张手牌'
    })
    assert.match(await dock.innerText(),/我方军团/)
    assert.match(await dock.innerText(),/弃置1张手牌/)
    await pick('effect-1')
    assert.equal(await page.locator('.formation-slot.response-target').count(),1)
    assert.equal(await page.locator('.counter-source').count(),1)
    assert(!await sentChoice(page))
    await checkActions()
    await submit.click()
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['effect-1'])
    assert.equal((await sentChoice(page))?.promptId,'counter-target')
    passed++
    await createResponse()
    await page.evaluate(() => {
      const g = window.__l12State.game
      g.prompts[0].validChoices = ['pass']
      g.effectStack[0].trigger = 'attack'
    })
    await dock.locator('.pass-source').waitFor()
    assert.match(await dock.innerText(), /进攻时/)
    assert.equal(await page.locator('.l12-prompt-overlay:visible').count(), 0)
    await checkBounds(page, '.counter-dock.passing .counter-confirm', width, height)
    if (screenshotOut) await page.screenshot({path:path.join(screenshotOut, width+'-pass-only.jpg')})
    await fold.click()
    assert(!await sentChoice(page))
    await dock.locator('.counter-restore').click()
    await pick('pass')
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds, ['pass'])
    passed++
    await createResponse({target:true})
    await pick('cancel')
    assert.deepEqual((await sentChoice(page))?.cardInstanceIds,['cancel'])
    passed++
    await createResponse({many:true})
    await pick('reply-2')
    await page.evaluate(() => { window.__l12State.game.prompts[0].validChoices=['reply-1','pass'] })
    assert.match(await dock.innerText(),/落穴陷阱/)
    await page.evaluate(() => {window.__l12State.game.players[0].field[1][1].identityKnown=false})
    await dock.waitFor({state:'detached'})
    assert(!await sentChoice(page))
    passed++
  }
  console.log(JSON.stringify({ status: 'passed', cases: passed, viewports }))
} finally {
  await browser.close()
}
