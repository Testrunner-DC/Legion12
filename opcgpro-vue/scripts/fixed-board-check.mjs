import assert from 'node:assert/strict'

// Drive the real board, with recipient snapshots for the server-owned combat stages.
export async function checkFixedBoard({page,width,height,wait,snap}) {
  if(width===1440 || (process.env.L12_FIXED_SAMPLE && !process.env.L12_FIXED_SAMPLE.split(',').includes(String(width))))return
  const loc=s=>page.locator(s)
  const portrait=height>width
  const phase=loc('.phase-column')
  const play=loc('.hand-actions [data-tutorial-action="play-card"]')
  const hand=loc('.mobile-primary-hand [data-card-instance-id="hand-0"]')
  const unit=loc('.my-half [data-card-instance-id="unit"]')
  const attack=loc('.field-actions [data-tutorial-action="attack"]')
  const cancel=loc('.board-mode-hint button')
  const panel=loc('.combat-resolution-panel')
  const stage=kind=>page.evaluate(kind=>window.fixedStage(kind),kind)
  const layout=()=>page.evaluate(()=>{
    const pick=selector=>Array.from(document.querySelectorAll(selector),node=>{
      const {x,y,width,height}=node.getBoundingClientRect()
      return [x,y,width,height]
    })
    return {
      board:pick('.felt-board'),slots:pick('.felt-board .formation-slot'),
      cards:pick('.my-half [data-card-instance-id="second"],.opponent-half [data-card-instance-id="foe"]'),
      hand:pick('.mobile-primary-hand [data-card-instance-id="hand-1"]'),
      expand:pick('.hand-expand')
    }
  })
  const hit=async (button,label)=>{
    await button.waitFor()
    const result=await button.evaluate(b=>{
      const r=b.getBoundingClientRect()
      const target=document.elementFromPoint(r.x+r.width/2,r.y+r.height/2)
      return [b.contains(target),r.x,r.y,r.width,r.height,target?.className]
    })
    const [visible,x,y,w,h]=result
    assert(visible && x>=-1 && y>=-1 && x+w<=width+1 && y+h<=height+1 && w>=30 && h>=30,label+' '+JSON.stringify(result))
  }
  for(const mode of ['short','full']){
    await page.evaluate(mode=>{
      localStorage.setItem('l12-battle-orientation-v1','auto')
      localStorage.setItem('l12-battle-card-mode-v1',mode)
    },mode)
    await page.reload()
    await hand.waitFor()
    await stage('ready')
    if(mode==='short')await hand.locator('canvas').waitFor()
    await page.waitForTimeout(380)
    const base=await layout()
    assert.equal(base.slots.length,12)
    assert.equal(base.hand.length,1)
    assert.equal(base.expand.length,1)
    assert.equal(base.cards.length,2)
    if(portrait)assert(await phase.isVisible())
    let delta=0
    const record=async name=>{
      await wait()
      await page.waitForTimeout(290)
      if(mode==='short')await snap(name)
      const current=await layout()
      for(const key of Object.keys(base)){
        const values=current[key].flat()
        assert.equal(values.length,base[key].flat().length,key)
        const shift=Math.max(0,...base[key].flat().map((n,i)=>Math.abs(n-values[i])))
        if(shift>0)console.log('SHIFT',width,mode,name,key,shift.toFixed(2))
        delta=Math.max(delta,shift)
      }
    }
    console.log('BASE',width,mode,JSON.stringify(base.board),JSON.stringify(base.hand))
    await record('idle')
    await hand.tap()
    await record('select')
    await hit(play,'play')
    if(portrait)assert(!await phase.isVisible())
    await hand.tap()
    await play.waitFor({state:'hidden'})
    await record('cancel')
    await unit.tap()
    await record('actions')
    await hit(attack,'attack')
    await attack.tap()
    await record('attack')
    await hit(cancel,'cancel')
    await cancel.tap()
    await stage('DefenseChoice')
    await record('defense')
    await hit(panel.locator('[data-tutorial-action="confirm-defense"]'),'confirm defense')
    await hit(panel.locator('[data-tutorial-action="decline-defense"]'),'decline defense')
    await hand.tap()
    await record('block')
    await stage('support')
    await record('support')
    await hit(panel.locator('[data-tutorial-action="decline-defense"]'),'decline support')
    await stage('CombatDamage')
    await record('damage')
    assert(await loc('.combat-stage-label').isVisible())
    await stage('Complete')
    await record('complete')
    await stage('ready')
    await record('return')
    assert.deepEqual(await page.evaluate(()=>window.__sentCommands),[])
    assert.equal(delta,0,'layout shift '+delta)
    if(portrait)assert(await phase.isVisible())
    console.log('PASS',width,height,mode,'12 slots, field, hand, expand; max shift',delta)
  }
}
