import assert from 'node:assert/strict'

export async function checkMobileTurn({page,width,height,wait,snap}) {
  const loc=s=>page.locator(s)
  const info=loc('.mobile-turn-status')
  const stage=async kind=>{
    await page.evaluate(k=>window.turnProbe(k),kind)
    await wait()
    await page.waitForTimeout(245)
  }
  await page.evaluate(()=>localStorage.setItem('l12-battle-orientation-v1','auto'))
  await page.reload()
  await loc('.felt-board').waitFor()
  const rects=async selector=>loc(selector).evaluateAll(els=>els.map(el=>{
    const r=el.getBoundingClientRect()
    return [r.x,r.y,r.width,r.height]
  }))
  const shown=async selector=>{
    const details=await loc(selector).evaluateAll(els=>els.map(el=>{
      const r=el.getBoundingClientRect()
      const hit=document.elementsFromPoint(r.x+r.width*.5,r.y+r.height*.5)[0]
      return [el.textContent.trim(),r.x,r.y,r.width,r.height,el.contains(hit)||hit?.contains(el),el.scrollWidth-el.clientWidth,el.scrollHeight-el.clientHeight]
    }))
    assert(details.length,selector)
    for(const [text,x,y,w,h,ok,dw,dh] of details)
      assert(w&&h&&x>=-1&&y>=-1&&x+w<=width+1&&y+h<=height+1&&ok&&dw<=2&&dh<=2,selector+' '+JSON.stringify([text,x,y,w,h,ok,dw,dh]))
    return details
  }
  await stage('ready')
  if(width===1440){
    assert.equal(await info.count(),0)
    await snap('main')
    console.log('PASS desktop',width)
    return
  }
  const initial=await rects('.felt-board .formation-slot')
  assert.equal(initial.length,12)
  for(const [key,turn,actor] of [
    ['ready','我方回合','我方操作'],['DefenseChoice','对方回合','我方操作'],
    ['support','对方回合','我方操作'],['CombatDamage','对方回合','伤害结算'],
    ['wait','我方回合','对方操作'],['untimed','对方回合','我方操作'],
    ['offline','对方回合','我方操作']
  ]){
    if(key!=='ready')await stage(key)
    if(key==='ready')await loc('.resource-morale-count .value-delta').first().waitFor({state:'detached'})
    if(key==='ready'||key==='DefenseChoice'||key==='support'||width===390||width===568)await snap(key)
    assert.deepEqual(await info.locator('span').allTextContents(),[turn,actor])
    await shown('.mobile-turn-status span')
    await shown('.mobile-current-disaster-value b')
    await shown('.mobile-current-disaster-value span')
    assert.equal((await shown('.mobile-landscape-board .resource-morale-count')).length,2)
    assert.equal(await loc('.mobile-current-disaster-value b').innerText(),'4')
    assert.deepEqual(await rects('.felt-board .formation-slot'),initial)
    if(key==='untimed')assert.equal(await loc('.mobile-timed-clocks').count(),0)
    else{
      const clocks=await shown('.mobile-timed-clocks b')
      assert.equal(clocks.length,2)
      const seat=key==='wait'||key==='CombatDamage'?'1':'0'
      const clock=loc('.mobile-timed-clocks .mobile-rail-clock')
      assert.equal(await clock.count(),1)
      assert.equal(await clock.getAttribute('data-player-index'),seat)
      assert.match(await clock.innerText(),seat==='0'?/我方/:/对方/)
      if(key==='CombatDamage')assert.match(await clock.innerText(),/等待/)
      if(key==='offline')assert((await loc('.mobile-timed-clocks .side-my').innerText()).includes('重连'))
    }
    if(['DefenseChoice','support'].includes(key)){
      await shown('[data-tutorial-action="decline-defense"]')
      const bounds=await loc('.defense-versus > :is(b,span)').evaluateAll(els=>els.map(el=>{
        const box=el.getBoundingClientRect(),parent=el.closest('.mobile-battle-dock__context').getBoundingClientRect()
        return [box.top,box.bottom,parent.top,parent.bottom,el.scrollWidth-el.clientWidth]
      }))
      assert(bounds.length===2&&bounds.every(([a,b,c,d,e])=>a>=c-1&&b<=d+1&&e<=1),JSON.stringify(bounds))
      const pair=await loc('.defense-versus').innerText()
      assert(pair.includes('野猪王')&&pair.includes(key==='support'?'进攻聂隐娘':'进攻主宰'),pair)
    }
  }
  await stage('DefenseChoice')
  await loc('.combat-decision-minimize').tap()
  await loc('.combat-decision-restore').tap()
  await shown('[data-tutorial-action="decline-defense"]')
  assert.deepEqual(await page.evaluate(()=>window.__sentCommands),[])
  console.log('PASS',width,height,'turn, actor, defense, support, timing, reconnect, waiting prompt, resolution, untimed, fixed slots')
}
