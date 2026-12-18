import assert from 'node:assert/strict'
import path from 'node:path'

// Invoked by the guarded director suite. Exercise the real Vue stage and same-session popup.
export async function verifyDelay(page,origin,out) {
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
  const popup=page.waitForEvent('popup')
  await page.locator('.studio-open').click()
  const desk=await popup
  desk.setDefaultTimeout(9500)
  const choice=()=>desk.locator('header select')
  const button=name=>desk.getByRole('button',{name,exact:true})
  const prime=async()=>{
    await page.waitForSelector('.standby')
    assert.doesNotMatch(await page.locator('.screen').innerText(),/延时准备|剩余.*秒/)
    assert.equal(await page.locator('#desk,.hand-panel,.spot,.slate,.replay').count(),0)
    assert.equal(await desk.locator('.seat,.faces').count(),0)
  }
  const visible=async name=>{
    await page.waitForSelector('#desk',{timeout:9000})
    await desk.waitForSelector('.seat')
    assert.ok((await page.locator('#desk').innerText()).includes(name))
    assert.equal(await desk.locator('.seat h2').first().innerText(),name)
  }
  const name=async label=>page.evaluate(label=>{
    const {g}=window.fixture
    g.players[0].name=label
    g.revision++
  },label)
  try {
    await visible('北辰')
    await desk.locator('.broadcast').first().click()
    await page.waitForSelector('.hand-panel')
    await page.evaluate(()=>{
      const {g}=window.fixture
      g.tournamentId='delay-event'
      g.tournamentMatchId='one'
      g.revision=50
    })
    await page.waitForSelector('.hand-panel',{state:'detached'})
    await page.evaluate(()=>{
      const {g}=window.fixture
      const secret={...g.players[0].hand[0],name:'测试暗牌禁止播出'}
      g.players[0].hand[0]=secret
      for(const type of ['draw','counter-set','effect-response','play']){
        g.recentEvents.push({type,sequence:++g.revision,playerIndex:0,text:secret.name,
          cards:[{...secret,cardType:'tactic'}]})
      }
    })
    for(const type of ['prompt','prompt-resolved','private-trigger-prompt']){
      await page.evaluate(type=>{
        const {g}=window.fixture
        const text='机密选择：是否用秘策响应'
        g.lastAction={type,sequence:++g.revision,playerIndex:0,text}
        g.recentEvents.push(g.lastAction)
      },type)
      assert.doesNotMatch(await page.locator('#desk').innerHTML(),/机密选择|秘策响应/)
      assert.doesNotMatch(await desk.locator('.monitor').innerText(),/机密选择|秘策响应/)
    }
    await desk.keyboard.press('1')
    await desk.waitForSelector('.take:disabled')
    assert.match(await desk.locator('.view').innerText(),/测试暗牌/)
    assert.equal(await desk.locator('.seat').first().locator('nav button').last().isDisabled(),true)
    assert.doesNotMatch(await page.locator('#desk').innerHTML(),/测试暗牌/)
    await name('第一桌')
    await button('标记前 10 秒').click()
    await button('播放标记').click()
    await page.waitForSelector('.replay')
    for(let i=0;i<7;i++){
      await page.waitForTimeout(270)
      assert.doesNotMatch(await page.locator('#desk').innerHTML(),/测试暗牌|机密选择|秘策响应/)
    }
    assert.equal(await page.locator('.hand-panel,.spot,.cut').count(),0)
    await choice().selectOption('5')
    await prime()
    await name('未到播出时间')
    await page.waitForTimeout(750)
    await prime()
    await page.evaluate(()=>{window.fixture.l12State.status='offline'})
    await prime()
    await page.evaluate(()=>{
      const {g,l12State}=window.fixture
      g.players[0].name='重连桌'
      g.revision++
      l12State.status='online'
    })
    await prime()
    await page.waitForTimeout(4450)
    await prime()
    await visible('重连桌')
    assert.equal(await button('播放标记').isDisabled(),true)
    await page.evaluate(()=>{
      const {directorTournament}=window.fixture
      directorTournament.value={id:'delay-event',visibility:'public',registrationVisibility:'public',
        rounds:[{number:3,standings:[{accountId:'a',rank:99,wins:99,losses:0}],
        matches:[{id:'one',playerAName:'重连桌',playerAAccountId:'a',playerBAccountId:'b',playerBName:'长河',status:'running'}]}]}
    })
    await button('即将开赛').click()
    await page.waitForSelector('.slate')
    assert.doesNotMatch(await page.locator('.slate').innerText(),/99胜|第99名/)
    await button('返回现场').click()
    await page.waitForSelector('.slate',{state:'detached'})
    await desk.locator('.broadcast').first().click()
    await page.waitForSelector('.hand-panel')
    await name('旧进度')
    await page.evaluate(()=>{
      const {g}=window.fixture
      g.players[0].name='回退桌'
      g.revision=12
      g.recentEvents=[]
    })
    await prime()
    await page.waitForTimeout(650)
    await page.evaluate(()=>{
      const {g}=window.fixture
      g.tournamentMatchId='two'
      g.directorTable.table=2
      g.players[0].name='第二桌'
      g.revision++
    })
    await page.waitForTimeout(4510)
    await prime()
    await visible('第二桌')
    assert.equal(await page.locator('.hand-panel,.spot,.cut').count(),0)
    assert.equal(await button('回放 10 秒').isDisabled(),true)
    await page.screenshot({path:path.join(out,'delay-switch.jpg'),quality:91})
    await name('实时恢复')
    await choice().selectOption('0')
    await visible('实时恢复')
    assert.equal(await button('播放标记').isDisabled(),true)
    console.log('Director: priming, private events, replay, reconnect, rollback, table switch, slate spoilers and live return passed')
  } finally {await desk.close()}
}
