import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { verifyRounds } from './verify-director-rounds.mjs'

export async function verifyAir(browser,origin,out,route) {
  const page=await browser.newPage({viewport:{width:1280,height:720},serviceWorkers:'block'})
  page.context().setDefaultTimeout(8500)
  await page.context().route('**/*',route)
  await page.routeWebSocket(/.*/,s=>s.close())
  page.context().on('page',p=>p.on('pageerror',e=>{throw e}))
  page.on('pageerror',e=>{throw e})
  const shot=name=>page.screenshot({path:path.join(out,name+'.jpg'),quality:94})
  const active=()=>page.waitForSelector('#desk')
  try {
    await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
    await active()
    await page.keyboard.press('f')
    await page.keyboard.press('1')
    assert.equal(await page.locator('.hand-panel').count(),0)
    await page.evaluate(()=>{window.nativeOpen=window.open;window.open=()=>null})
    await page.keyboard.press('c')
    assert.equal(await page.locator('.blocked').count(),0)
    await page.keyboard.press('f')
    await page.waitForSelector('.blocked')
    await page.evaluate(()=>{window.open=window.nativeOpen})
    const pp=page.waitForEvent('popup')
    await page.keyboard.press('c')
    const desk=await pp
    await desk.waitForSelector('.seat')
    await desk.keyboard.press('1')
    await desk.waitForSelector('.faces')
    assert.equal(await page.locator('.hand-panel').count(),0)
    await desk.locator('.broadcast').first().click()
    await page.waitForSelector('.hand-panel')
    async function panic(source){
      const start=Date.now()
      await source.keyboard.press('F8')
      await page.waitForSelector('.emergency .standby',{timeout:500})
      console.log('Emergency cut incl driver, ms',Date.now()-start)
      assert.equal(await page.locator('#desk,.spot,.replay,.slate,.hand-panel,.handover,.intermission').count(),0)
      await desk.getByRole('button',{name:'恢复播出',exact:true}).click()
      await active()
      assert.equal(await page.locator('.spot,.hand-panel,.replay').count(),0)
    }
    await desk.locator('.lookup-open').click()
    await desk.waitForSelector('dialog[open]')
    await panic(desk)
    await page.evaluate(()=>{
      const {g}=window.fixture
      const p=g.players[0]
      p.faction='otherworld'
      p.specialZones={runes:1,trialLevel:4,trialCapacity:2,canopicTrack:[],godPower:[],trials:[
        {cardId:'S02-06S3',name:'已完成',trialCompleted:true,trialProgress:8,instanceId:'trial-a'},
        {cardId:'hidden-trial',name:'测试机密',trialCompleted:false,trialProgress:4,hidden:true,instanceId:'trial-b'}]}
      g.revision++
    })
    await page.locator('.director-trials').getByText('4/8').waitFor()
    await page.waitForTimeout(480)
    await page.evaluate(()=>window.fixture.g.revision++)
    await desk.getByRole('button',{name:'回放 10 秒',exact:true}).click()
    await page.waitForSelector('.replay')
    await page.locator('.director-trials').getByText('4/8').waitFor()
    assert.equal(await page.locator('.trial-track i').count(),2)
    assert.doesNotMatch(await page.locator('#desk').innerHTML(),/测试机密|trial-b/)
    await page.waitForTimeout(420)
    await shot('public-trial')
    await panic(page)
    await page.evaluate(()=>{const g=window.fixture.g;g.players[0].specialZones.runes=2;g.revision++})
    await page.locator('.log').getByText(/符文 1 → 2/).waitFor()
    await page.waitForTimeout(350)
    await shot('resource')
    const file=path.join(out,'engine','frames.json')
    if(fs.existsSync(file)){
      const {frames}=JSON.parse(fs.readFileSync(file,'utf8'))
      const apply=async n=>{await page.evaluate(state=>{window.fixture.l12State.game=state},frames[n].state);await page.waitForTimeout(200)}
      await apply(0);await apply(1)
      await desk.keyboard.press('r')
      await desk.locator('.view h2').getByText(/须佐之男/).waitFor()
      await apply(2);await apply(3);await apply(4)
      await desk.locator('.view h2').getByText(/戏法师的傀儡/).waitFor()
      await desk.keyboard.press('r')
      await desk.locator('.take').click()
      await page.waitForSelector('.spot.pair')
      assert.deepEqual(await page.locator('.spot img').evaluateAll(nodes=>nodes.map(n=>n.alt)),['宫廷魔术师','戏法师的傀儡'])
      await page.waitForTimeout(600)
      await shot('review-vs')
      await panic(desk)
      await apply(10)
      await page.evaluate(()=>{
        const g=window.fixture.l12State.game
        g.players[1].master.hp=0
        Object.assign(g,{phase:'GameOver',winner:0,winnerReason:'主宰血量归零'})
        g.revision++
      })
      await page.locator('.log').getByText(/血量归零/).waitFor()
      await page.waitForTimeout(1600)
      assert.equal(await page.locator('.slate').count(),0)
      assert.deepEqual(await page.locator('.card-tile.tapped .card-keyword').evaluateAll(nodes=>
        nodes.filter(n=>n.scrollWidth>n.clientWidth+1).map(n=>n.innerText)),[])
      await shot('final-hit')
      await page.waitForSelector('.slate')
    }
    await desk.close()
    console.log('Director: clean feed, emergency, trial progress, first resource cue and final shot passed')
    await verifyRounds(page,origin,out)
  } finally {await page.close()}
}
