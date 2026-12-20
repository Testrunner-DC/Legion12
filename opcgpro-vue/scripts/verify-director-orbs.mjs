import assert from 'node:assert/strict'
import path from 'node:path'

export async function verifyOrbs(page,origin,out) {
  await page.setViewportSize({width:1280,height:720})
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
  await page.waitForSelector('#desk')
  await page.keyboard.press('f')
  await page.evaluate(async()=>{
    const {g}=window.fixture
    const {loadCardArchiveCatalog}=await import('/src/l12/decks.ts')
    const catalog=await loadCardArchiveCatalog()
    window.orbCard=(id,key)=>{
      const d=catalog.find(c=>c.id===id)
      return {...d,cardId:d.id,instanceId:key,name:d.nameZh,baseTroops:d.troops,troops:d.troops,tapped:false}
    }
    for(const [i,p] of g.players.entries()){
      for(const row of [0,1]){
        const key='richard-'+i+'-'+row
        const c=window.orbCard('S02-0608',key)
        c.attachedCards=Array.from({length:row===0?3:1},(_,j)=>window.orbCard('S02-0609',key+'-squire-'+j))
        c.tapped=!!row
        c.statusIcons=['power-up','shield']
        c.troops=12000
        p.field[row][1]=c
      }
    }
    g.revision++
  })
  await page.waitForSelector('.attached-card-orb')
  await page.waitForTimeout(2150)
  const check=async expected=>{
    const errors=await page.evaluate(expected=>{
      const failures=[]
      const boxes=[...document.querySelectorAll('.director-attachments')]
      if(boxes.length!==expected) failures.push('hosts '+boxes.length+' expected '+expected)
      const intersects=(a,b)=>Math.min(a.right,b.right)>Math.max(a.left,b.left)+.2 &&
        Math.min(a.bottom,b.bottom)>Math.max(a.top,b.top)+.2
      const anchors=new Set()
      for(const box of boxes){
        const parent=box.parentElement
        const bounds=parent.getBoundingClientRect()
        const compact=box.classList.contains('compact')
        const protectedRects=[...parent.querySelectorAll('strong,.card-power,.card-cost,.card-status-icon,.card-keyword-row')].map(e=>e.getBoundingClientRect())
        const ink=[...box.querySelectorAll('b,.attached-card-orb,.more')]
        for(const el of ink){
          const r=el.getBoundingClientRect()
          const id=el.dataset.attachedCardInstanceIds
          if(r.x<bounds.x || r.y<bounds.y || r.right>bounds.right || r.bottom>bounds.bottom)
            failures.push('outside '+id)
          if(protectedRects.some(p=>intersects(r,p))) failures.push('covers protected label '+id)
          if(el.matches('b')){
            const art=el.parentElement.querySelector('.l12-round-card-image').getBoundingClientRect()
            const img=el.parentElement.querySelector('.l12-round-card-image img')?.getBoundingClientRect()
            if(!img || intersects(r,img))failures.push('image over count')
            const gap=Math.max(r.left-art.right,art.left-r.right)
            if(gap<bounds.width*.028) failures.push('crowded count '+gap)
          }
          for(const other of ink)if(!el.contains(other)&&!other.contains(el)&&intersects(r,other.getBoundingClientRect()))
            failures.push('overlap '+id)
          if(id) for(const key of id.split(' ')){
            if(anchors.has(key)) failures.push('duplicate anchor '+key)
            anchors.add(key)
          }
        }
        if(compact)continue
        const rect=box.getBoundingClientRect()
        const rested=parent.classList.contains('tapped')
        const right=!!parent.closest('.side-opponent')
        if(rested!==box.classList.contains('rested') || (right?bounds.right-rect.right:rect.left-bounds.left)>bounds.width*.08)
          failures.push('incorrect edge')
      }
      return failures
    },expected)
    assert.deepEqual(errors,[])
  }
  await check(4)
  assert.equal(await page.locator('.card-tile .attached-card-orbs').count(),0)
  const shot=name=>page.screenshot({path:path.join(out,name+'.jpg'),quality:96})
  await shot('after')
  const richard=page.locator('[data-attached-card-instance-ids~="richard-0-0-squire-0"]')
  assert.equal(await richard.getAttribute('aria-label'),'侍从骑士 ×3')
  assert.equal(await richard.innerText(),'3')
  await richard.click()
  await page.waitForSelector('.spot')
  assert.equal(await page.locator('.spot h2').innerText(),'侍从骑士')
  await page.keyboard.press('Escape')
  await page.waitForSelector('.spot',{state:'detached'})
  await page.evaluate(()=>{
    const {g}=window.fixture,make=window.orbCard
    for(const [i,p] of g.players.entries()){
      for(const [r,s,id,child,count] of [[0,0,'S02-0601','S02-06S2',1],[1,0,'S01-0204','S01-0212',3],
        [0,2,'S02-0501','S02-0502',1],[1,2,'S01-0401','ST04-10',1]]){
        const key=id+'-'+i
        const host=make(id,key)
        host.attachedCards=Array.from({length:count},(_,j)=>make(child,key+'-child-'+j))
        host.tapped=r===1
        if(child==='ST04-10')host.activeKeywords=['强攻']
        p.field[r][s]=host
      }
      p.relic.attachedCards=[make('S02-0013','lock-'+i)]
    }
    g.revision++
  })
  await page.waitForTimeout(2100)
  await check(14)
  await shot('families')
  for(const [width,height] of [[1920,1080],[2560,1080],[1366,768],[1280,720]]){
    await page.setViewportSize({width,height})
    await page.evaluate(()=>{
      const {g}=window.fixture
      for(const p of g.players)for(const c of [p.field[0][1],p.field[1][2]]) c.tapped=!c.tapped
      g.revision++
    })
    await page.waitForTimeout(1250)
    await page.waitForFunction(()=>!document.querySelector('[data-l12-card-state-animation-face]'),null,{timeout:10000})
    await check(14)
    if(width===1920)await shot('families-hd')
  }
  await page.evaluate(()=>{
    const {g}=window.fixture
    for(const p of g.players)for(const row of [0,1]){
      const host=p.field[row][1]
      host.attachedCards=['S02-0609','S02-0609','S01-0212','S01-0212'].map((id,i)=>window.orbCard(id,host.instanceId+'-pair-'+i))
    }
    g.revision++
  })
  await check(14)
  assert.equal(await page.locator('.multiple .attached-card-orb').count(),8)
  await shot('pairs')
  // Deliberately exceed current card combinations to test the layout independently of rules.
  await page.evaluate(()=>{
    const {g}=window.fixture
    for(const [i,p] of g.players.entries()){
      for(const r of [0,1]){
        const host=p.field[r][1]
        host.attachedCards=Array.from({length:12},(_,j)=>window.orbCard('S02-0609',host.instanceId+'-x'+j))
        for(const id of ['S02-06S2','S01-0212','ST04-10','S02-0502','S02-0013'])
          host.attachedCards.push(window.orbCard(id,host.instanceId+'-'+id))
      }
      p.field[0][0].attachedCards=[{...window.orbCard('S02-0609','secret-'+i),hidden:true}]
      p.field[0][2].hidden=true
    }
    g.revision++
  })
  await page.waitForTimeout(1100)
  await check(10)
  assert.equal(await page.locator('.more').filter({hasText:'+5'}).count(),4)
  assert.equal(await page.locator('[data-attached-card-instance-ids*="secret-"]').count(),0)
  await shot('overflow')
  await page.evaluate(()=>{
    const {g}=window.fixture
    for(const p of g.players){
      for(const c of p.field.flat())c.attachedCards=[]
      p.relic.attachedCards=[]
    }
    g.revision++
  })
  await check(0)
  console.log('Director attachments passed: 6 families, 4 viewports, ready/rested, mirror, inspect, concealment, aggregation and removal')
}
