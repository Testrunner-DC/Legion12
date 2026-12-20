import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'

// A public command-path capture can be supplied to exercise the engine's split
// response/authority windows. The deterministic checks below also run without it.
export async function verifyTransfers(page,origin,out){
  const fresh=async()=>{
    await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
    await page.waitForSelector('#desk')
    await page.keyboard.press('f')
    await page.waitForTimeout(410)
  }
  const shot=async name=>page.screenshot({path:path.join(out,'transfer-'+name+'.jpg'),quality:94})
  const panel=page.locator('.transfer')
  const done=()=>page.waitForSelector('.transfer',{state:'detached'})
  const pathToEvents=path.join(out,'mercenary.json')
  const captured=fs.existsSync(pathToEvents)?JSON.parse(fs.readFileSync(pathToEvents,'utf8')):null
  await fresh()
  const setup=async()=>page.evaluate(events=>{
    const {g,sample}=window.fixture
    const a=g.players[0].field[0][1], b=g.players[1].field[0][1]
    const response=sample('0002')
    response.instanceId='mercenary-log-response'
    // Remap event references instead of changing the field IDs mid-match.
    if(events)events=JSON.parse(JSON.stringify(events,(_,value)=>
      value==='mercenary-log-attacker'?a.instanceId:value==='mercenary-log-target'?b.instanceId:value))
    const attack={combatId:'combat-4',attackerInstanceId:a.instanceId,targetInstanceId:b.instanceId}
    g.pendingDefense={combatId:attack.combatId,attackerInstanceId:a.instanceId,attackerPlayer:0,
      target:{type:'legion',instanceId:b.instanceId},stage:'DefenseChoice',attackValue:a.troops}
    window.actions=events?.filter(e=>e.sequence>=4).map(e=>({...e,cards:e.cards?.map(c=>
      c.instanceId===a.instanceId?a:c.instanceId===b.instanceId?b:c)}))??[
      {type:'attack',sequence:4,playerIndex:0,playerCombat:{...attack,eventKind:'attack'},text:'进攻',cards:[a,b]},
      {type:'discard',sequence:10,playerIndex:1,text:'弃置',originZone:'hand',cards:[response]},
      {type:'effect-response',sequence:12,playerIndex:1,text:'响应',cards:[response]},
      {type:'effect-result',sequence:19,playerIndex:1,text:'结算',effectResultStatus:'resolved',cards:[response]},
      {type:'defense',sequence:28,playerIndex:1,text:'抵挡',cards:[response,a,b],playerCombat:{...attack,eventKind:'defense',outcomeCode:'blocked'}}
    ]
    window.step=n=>{
      g.recentEvents=window.actions.filter(e=>e.sequence<=n)
      if(n>=10 && g.players[1].graveyardCount==null){
        g.players[1].graveyardCount=(g.players[1].graveyard?.length??0)+1
        g.players[1].hand.pop()
        g.players[1].handCount=g.players[1].hand.length
      }
      if(n>=28)g.pendingDefense=null
      g.revision++
    }
    window.step(8)
  },captured)
  await setup()
  await page.waitForTimeout(1150)
  await page.evaluate(()=>window.step(19))
  await page.waitForSelector('.transfer[data-kind=response]')
  await page.waitForTimeout(1120)
  assert.equal(await page.locator('.guard,.transfer .result,.zone-card-movement').count(),0)
  assert.equal(await panel.count(),1)
  await page.evaluate(()=>window.step(32))
  await page.waitForSelector('.guard[data-protected]')
  await page.waitForTimeout(260)
  assert.equal(await panel.locator('.result').innerText(),'抵挡成功')
  assert.equal(await page.locator('.attack-connection-layer').count(),0)
  assert.ok(await page.evaluate(()=>{
    const el=document.querySelector('.guard')
    const target=window.fixture.g.players[1].field[0][1].instanceId
    if(el.dataset.protected!==target)return false
    const slot=document.querySelector('[data-tutorial-card-instance="'+CSS.escape(target)+'"]')
    const a=el.getBoundingClientRect(), b=slot.getBoundingClientRect()
    return Math.abs(a.x+a.width/2-b.x-b.width/2)<2 && Math.abs(a.y+a.height/2-b.y-b.height/2)<2
  }))
  await page.waitForTimeout(130)
  await shot('block')
  await page.waitForFunction(()=>document.querySelector('.log')?.innerText.includes('保护了'))
  assert.doesNotMatch(await page.locator('.log').innerText(),/保护了主宰/)
  await done()
  await fresh()
  await setup()
  await page.evaluate(()=>{ window.actions.find(e=>e.sequence===19).effectResultStatus='negated';window.step(19) })
  await panel.locator('.result').waitFor()
  assert.equal(await panel.locator('.result').innerText(),'效果无效')
  assert.equal(await page.locator('.guard').count(),0)
  await done()
  await fresh()
  await page.evaluate(()=>{
    const {g,sample}=window.fixture
    const p=g.players[0]
    p.graveyardCount=(p.graveyardCount??p.graveyard?.length??0)+3
    p.libraryCount-=3
    g.recentEvents=[{type:'mill',sequence:110,playerIndex:0,text:'弃置牌库顶部3张牌',
      cards:['0104','0105','0106'].map(id=>({...sample(id),instanceId:'mill'+id}))}]
    g.revision++
  })
  await page.waitForSelector('.transfer[data-kind=mill]')
  await page.waitForTimeout(810)
  assert.equal(await panel.locator('.leaf').count(),3)
  assert.equal(await page.locator('.zone-card-movement').count(),0)
  assert.equal(await page.locator('.zone-change').innerText(),'+3')
  await shot('mill')
  await done()
  await page.evaluate(()=>{
    const {g,sample}=window.fixture
    const cards=Array.from({length:8},(_,i)=>({...sample('0105'),instanceId:'discard'+i,hidden:i===1,name:i===1?'不能露出':'张飞'}))
    g.players[1].graveyardCount=(g.players[1].graveyardCount??g.players[1].graveyard?.length??0)+8
    g.recentEvents.push(...cards.map((c,i)=>({type:'discard',sequence:111+i,originZone:'hand',playerIndex:1,text:'弃置',cards:[c]})))
    g.revision++
  })
  await page.waitForSelector('.transfer.right[data-kind=hand]')
  assert.equal(await panel.locator('.leaf').count(),5)
  assert.equal(await panel.locator('.hidden .l12-card-image').count(),0)
  assert.match(await panel.innerText(),/× 8/)
  assert.doesNotMatch(await panel.innerText(),/不能露出/)
  await page.waitForTimeout(1080)
  await shot('hand')
  await done()
  await page.evaluate(()=>{
    const {g,sample}=window.fixture
    const c={...sample('0104'),instanceId:'recovered'}
    g.players[0].hand.push(c)
    g.players[0].graveyardCount--
    g.recentEvents.push({type:'reveal',sequence:119,playerIndex:0,text:'从墓地公开加入手牌',cards:[c]},
      {type:'return',sequence:120,playerIndex:0,text:'从墓地回到手牌',cards:[c]})
    g.revision++
  })
  await page.waitForSelector('.transfer[data-kind=recover]')
  await page.waitForTimeout(470)
  assert.equal(await panel.locator('.leaf').count(),1)
  assert.equal(await page.locator('.zone-card-movement').count(),0)
  await shot('recover')
  await page.keyboard.press('Shift+1')
  await page.waitForSelector('.hand-panel')
  assert.equal(await panel.count(),0)
  await page.keyboard.press('Escape')
  await page.waitForTimeout(500)
  assert.equal(await panel.count(),0)
  await page.evaluate(()=>{
    const {g,sample}=window.fixture
    const c={...sample('0106'),instanceId:'forced'}
    const src=g.players[1].field[0][0]
    g.players[0].graveyardCount++
    g.recentEvents.push(
      {type:'discard',sequence:123,playerIndex:0,text:'弃置手牌',cards:[c]},
      {type:'discard',sequence:124,playerIndex:0,text:'佐佐木小次郎使对方弃置〈关羽〉',cards:[c]},
      {type:'effect-result',sequence:125,playerIndex:1,text:'结算',playerPresentationFactSequences:[123,124],cards:[src]})
    g.revision++
  })
  await page.waitForSelector('.transfer.hostile')
  await page.waitForTimeout(580)
  assert.equal(await panel.locator('.leaf').count(),1)
  assert.equal(await page.locator('.zone-card-movement').count(),0)
  assert.match(await panel.innerText(),/被迫弃置手牌/)
  await shot('forced')
  await done()
  await page.evaluate(()=>{
    const {g,sample}=window.fixture
    const c={...sample('0105'),instanceId:'substitute'}
    g.players[0].graveyardCount++
    g.recentEvents.push(
      {type:'discard',sequence:126,playerIndex:0,text:'弃置手牌代替承受致命结果',cards:[c]},
      {type:'replacement',sequence:127,playerIndex:0,text:'从手牌弃置代替承受致命结果',cards:[g.players[0].field[0][0],c]})
    g.revision++
  })
  await page.waitForSelector('.transfer[data-kind=hand]')
  await page.waitForTimeout(460)
  assert.equal(await panel.locator('.leaf').count(),1)
  assert.equal(await page.locator('.zone-card-movement').count(),0)
  await done()
  await page.evaluate(()=>{
    const {g,sample}=window.fixture
    const c={...sample('0106'),instanceId:'private-return',name:'回收秘密'}
    g.players[1].hand.push(c)
    g.players[1].graveyardCount--
    g.recentEvents.push({type:'return',sequence:128,playerIndex:1,text:'回收秘密从墓地回到手牌',cards:[c]})
    g.revision++
  })
  await page.waitForSelector('.transfer.right[data-kind=recover] .hidden')
  assert.doesNotMatch(await page.locator('#desk').innerText(),/回收秘密/)
  assert.equal(await panel.locator('.l12-card-image').count(),0)
  await done()
  await fresh()
  await page.evaluate(()=>window.fixture.cue('tactic'))
  await page.waitForSelector('.cut')
  await page.waitForTimeout(550)
  await page.evaluate(()=>{
    const {g}=window.fixture
    const card=g.recentEvents.find(e=>e.type==='play').cards[0]
    g.players[0].graveyard.push(card)
    g.recentEvents.push({type:'grave',sequence:++g.revision,playerIndex:0,text:'战术结算后进入墓地',cards:[card]})
  })
  await page.waitForSelector('.transfer[data-kind=spent]')
  await page.waitForTimeout(380)
  assert.equal(await page.locator('.zone-card-movement').count(),0)
  await done()
  assert.equal(await page.locator('.cut').count(),0)
  console.log('Director transfers passed: '+(captured?'engine events':'fixture')+', target, negation, mill, concealed batch, recovery, manual override, forced, substitute, private return and spent tactic')
}
