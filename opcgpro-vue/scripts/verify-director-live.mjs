import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import {verifyDelay} from './verify-director-delay.mjs'
import {verifyRecovery} from './verify-director-recovery.mjs'

export async function verifyBroadcast(page,origin,out,route){
  const scenario=origin+'/director-test?spectator=1&morale=6&active=3'
  const file=path.join(out,'engine','frames.json')
  if(fs.existsSync(file)){
    const {frames}=JSON.parse(fs.readFileSync(file,'utf8'))
    assert.equal(frames.length,12)
    const size={width:1280,height:720}
    const feed=await page.context().browser().newPage({viewport:size,serviceWorkers:'block',recordVideo:{dir:out,size}})
    const recording=feed.video()
    const errors=[]
    feed.on('pageerror',e=>errors.push(e.message))
    feed.setDefaultTimeout(6500)
    await feed.routeWebSocket(/.*/,s=>s.close())
    await feed.route('**/*',route)
    try{
      await feed.goto(scenario)
      await feed.waitForSelector('#desk')
      const apply=async n=>{
        await feed.evaluate(state=>{window.fixture.l12State.game=state},frames[n].state)
        await feed.waitForTimeout(170)
      }
      const shot=async name=>{
        await feed.waitForTimeout(350)
        await feed.screenshot({path:path.join(out,name+'.jpg'),quality:94})
        assert.ok(await feed.locator('.log').evaluate(n=>n.scrollHeight<=n.clientHeight+1 &&
          [...n.querySelectorAll('strong,.caption div')].every(x=>x.scrollWidth<=x.clientWidth+1)))
      }
      const tag=async text=>feed.locator('.log .caption span').getByText(text,{exact:true}).waitFor()
      await apply(0)
      await feed.keyboard.press('f')
      await feed.waitForTimeout(700)
      await apply(1)
      await feed.waitForSelector('.portrait.targeted')
      await shot('attack')
      await apply(2)
      assert.doesNotMatch(await feed.locator('#desk').innerText(),/戏法师的傀儡|选择休整登场/)
      await feed.waitForTimeout(750)
      await apply(3)
      await tag('响应')
      await shot('engine-response')
      assert.match(await feed.locator('.log').innerText(),/戏法师的傀儡/)
      await apply(4)
      await tag('目标变更')
      await shot('redirect')
      await tag('击破')
      await shot('defeat')
      assert.match(await feed.locator('.fallen').innerText(),/戏法师的傀儡/)
      assert.match(await feed.locator('.log').innerText(),/宫廷魔术师.*2000.*→.*1000/)
      assert.match(await feed.locator('.log').innerText(),/宫廷魔术师[\s\S]*戏法师的傀儡/)
      assert.equal(await feed.locator('.portrait.targeted').count(),0)
      await feed.waitForTimeout(760)
      await apply(5)
      await feed.waitForTimeout(640)
      await apply(6)
      await feed.waitForTimeout(930)
      await apply(7)
      await tag('抵挡')
      await shot('block')
      assert.equal(await feed.locator('.portrait .hit').count(),0)
      await feed.waitForTimeout(850)
      await apply(8)
      await feed.waitForTimeout(760)
      await apply(9)
      await feed.waitForTimeout(750)
      await apply(10)
      await tag('主宰')
      await shot('master')
      assert.match(await feed.locator('.log').innerText(),/9.*→.*8/)
      await feed.waitForTimeout(940)
      await apply(11)
      await feed.waitForSelector('.slate .metrics')
      await feed.waitForTimeout(1800)
      assert.deepEqual(errors,[])
      console.log('Director: 12 room frames, hidden response, redirect, defeat, block, master HP and final report passed')
    } finally {
      await feed.close()
      await recording.saveAs(path.join(out,'engine-broadcast.webm'))
      await recording.delete()
    }
  } else console.log('Director: optional local engine recording not supplied')
  await page.goto(scenario)
  await page.waitForSelector('#desk')
  await page.keyboard.press('f')
  const checkTone=async rested=>{
    await page.evaluate(value=>{
      const g=window.fixture.g
      for(const p of g.players) p.field[0][1].tapped=value
      g.revision++
    },rested)
    await page.waitForTimeout(850)
    const tones=await page.evaluate(()=>{
      const filter=e=>getComputedStyle(e).filter
      const units=[...document.querySelectorAll('#desk .formation-slot .card-tile')]
      return {
        rested:units.filter(e=>e.classList.contains('tapped')).map(e=>filter(e.querySelector('.l12-card-image'))),
        active:units.filter(e=>!e.classList.contains('tapped')).map(e=>filter(e.querySelector('.l12-card-image'))),
        extra:[...document.querySelectorAll('#desk .row .l12-card-image, #desk .card-tile, #desk .card-power, #desk .card-cost, #desk .card-status-icon')].map(filter)
      }
    })
    assert.equal(tones.rested.length,rested?2:0)
    assert.ok(tones.rested.every(x=>x==='grayscale(0.38) brightness(0.86)'),JSON.stringify(tones))
    assert.ok([...tones.active,...tones.extra].every(x=>!x.includes('grayscale')),JSON.stringify(tones))
  }
  await checkTone(true)
  const gaps=[]
  for(const [width,height] of [[1366,768],[1600,900],[1920,1080],[1920,1200],[2560,1080],[1537,875],[1280,720]]){
    await page.setViewportSize({width,height})
    await page.waitForTimeout(135)
    const result=await page.evaluate(()=>{
      const w=document.querySelector('#desk').getBoundingClientRect().width
      const cards=[...document.querySelectorAll('#desk .formation-slot>.card-tile')].map(tile=>{
        const r=tile.getBoundingClientRect(), s=tile.parentElement.getBoundingClientRect()
        const power=tile.querySelector('.card-power')
        const gap=Math.min(r.left-s.left,s.right-r.right,r.top-s.top,s.bottom-r.bottom)
        return {gap,aspect:Math.min(r.width,r.height)/Math.max(r.width,r.height),
          power:parseFloat(getComputedStyle(power).fontSize),center:Math.hypot(r.x+r.width/2-s.x-s.width/2,r.y+r.height/2-s.y-s.height/2)}
      })
      return {w,cards}
    })
    assert.equal(result.cards.length,12)
    for(const card of result.cards){
      assert.ok(card.gap>=result.w*.008 && card.center<1,JSON.stringify({width,card}))
      assert.ok(Math.abs(card.aspect-5/7)<.002 && card.power>=result.w*.0118,JSON.stringify({width,card}))
    }
    gaps.push({width,height,minGap:Math.min(...result.cards.map(c=>c.gap)),power:result.cards[0].power})
  }
  fs.writeFileSync(path.join(out,'clearance.json'),JSON.stringify(gaps,null,2))
  await page.screenshot({path:path.join(out,'rested.jpg'),quality:96})
  await checkTone(false)
  await page.screenshot({path:path.join(out,'ready.jpg'),quality:96})
  console.log('Director: mirrored resting legions, face-only grayscale, full color on ready passed')
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.players[1].master.hp=1
    g.recentEvents.push({type:'damage',sequence:++g.revision,text:'主宰受伤'})
  })
  await page.locator('.log').getByText('主宰危急').waitFor()
  await page.waitForTimeout(360)
  await page.screenshot({path:path.join(out,'critical.jpg'),quality:92})
  await page.evaluate(()=>{
    const {g}=window.fixture
    const c=g.players[0].field[0][1]
    g.recentEvents.push({type:'effect-result',sequence:++g.revision,cards:[c],effectResultStatus:'negated',text:''})
  })
  await page.locator('.log').getByText('效果无效').waitFor()
  await page.evaluate(()=>{
    const {g}=window.fixture
    const a=g.players[1].field[0][0], b=g.players[0].field[0][0]
    g.recentEvents.push({type:'attack',sequence:++g.revision,cards:[a,b],playerIndex:1,text:''})
  })
  await page.waitForSelector('.log.reverse')
  assert.equal(await page.locator('.matchup em').innerText(),'←')
  assert.equal(await page.locator('aside.r .row[data-role=attacker]').count(),1)
  await page.waitForTimeout(380)
  await page.screenshot({path:path.join(out,'reverse.jpg'),quality:92})
  console.log('Director: critical HP, negation and reversed attack passed')
  if(process.argv.includes('--combat-only')) return
  await verifyDelay(page,origin,out)
  const recovery=await page.context().browser().newPage({viewport:{width:1280,height:720},serviceWorkers:'block'})
  await recovery.context().route('**/*',route)
  recovery.on('pageerror',e=>{throw e})
  try {
    await recovery.routeWebSocket(/.*/,s=>s.close())
    await verifyRecovery(recovery,origin,out)
  } finally {await recovery.close()}
}
