// Invoked only from the guarded director browser suite, with its authorized output root.
import assert from 'node:assert/strict'
import path from 'node:path'

export async function verifyDirectorDraft(page, out) {
  const draft = page.locator('.director-draft')
  const fields = ['phase','round','firstPlayer','activePlayer','activeDisaster','disasterMode','disasterValue',
    'bannedDisasters','chosenDisasters','revealedDisasters','sessionDisasters','disasterPreparationStep',
    'disasterDeck','waitingPrompt','prompts','recentEvents']
  await page.evaluate(keys => {
    const { g } = window.fixture
    window.fixture.savedDraft = keys.map(key => [key, Object.hasOwn(g,key), g[key]])
  }, fields)

  async function step(n, first=0, mode='all') {
    const { names, banned, shared } = await page.evaluate(({ n, first, mode }) => {
      const { g, sample } = window.fixture
      // The director gets no offer or private prompt. FirstPlayer stays active through the whole draft.
      const actor = n===1 || n===5 ? 1-first : first
      const banned = ['DS01','DS02','DS03'].slice(0,n).map(id=>sample(id))
      const shared = sample('DS08')
      const seen = n>=3 ? [shared] : []
      const unknown = Array.from({length:3-seen.length},(_,i)=>({hidden:true,instanceId:'unknown-disaster-'+i}))
      Object.assign(g,{
        phase:'DisasterPreparation',round:0,disasterMode:mode,firstPlayer:first,activePlayer:first,
        activeDisaster:null,disasterValue:0,disasterDeck:[],disasterPreparationStep:n,
        bannedDisasters:banned,revealedDisasters:seen,
        chosenDisasters:n===5?[{instanceId:'private-draft-lock',ownerIndex:first,hidden:true}]:[],
        sessionDisasters:[...seen,...unknown,sample('DS10')],recentEvents:[],prompts:[],
        waitingPrompt:{playerIndex:actor,playerName:g.players[actor].name,
          kind:n<3?'disaster-ban':n===3?'disaster-reveal':'disaster-pick'}
      })
      return {names:g.players.map(p=>p.name),banned:banned.map(c=>c.name),shared:shared.name}
    }, {n,first,mode})
    const stage = n<3?'ban':n===3?'reveal':'pick'
    await page.waitForSelector('.director-draft[data-step="'+n+'"][data-stage="'+stage+'"]')
    const timeline=await draft.locator('.draft-progress > li').evaluateAll(items=>
      items.map(e=>[Number(e.dataset.side),e.dataset.status]))
    assert.deepEqual(timeline,[first,1-first,first,-1,first,1-first].map((side,i)=>
      [side,i<n?'locked':i===n?'active':'waiting']))
    assert.equal(await draft.locator('.draft-side').count(),2)
    assert.equal(await draft.locator('.ban-slot[data-status="locked"]').count(),Math.min(n,3))
    assert.equal(await draft.locator('.pick-slot[data-status="locked"]').count(),Number(n===5))
    assert.equal(await draft.locator('.ban-slot[data-status="active"]').count(),Number(n<3))
    assert.equal(await draft.locator('.pick-slot[data-status="active"]').count(),Number(n>=4))
    const actor = n===1 || n===5 ? 1-first : first
    for (const seat of [0,1]) {
      const side = draft.locator('.draft-side[data-side="'+seat+'"]')
      const text = await side.innerText()
      assert.ok(text.includes(names[seat]))
      assert.equal(await side.evaluate(e=>e.classList.contains('acting')),n===3||seat===actor)
      for (const [i,name] of banned.entries()) {
        if ((i===1?1-first:first)===seat) assert.ok(text.includes(name),name+' should be on side '+seat)
      }
      assert.equal(await side.locator('.pick-slot[data-status="locked"]').count(),Number(n===5&&seat===first))
    }
    assert.ok((await draft.locator('.draft-final').innerText()).includes('湮灭'))
    if(n===1 || n===2) assert.equal(await draft.locator('.draft-last b').innerText(),names[n===1?first:1-first])
    if(n===3){
      if(await draft.locator('.draft-last').count()){
        assert.equal(await draft.locator('.draft-last b').innerText(),names[first])
        assert.ok((await draft.locator('.draft-last').innerText()).includes(banned[2]))
      }
      await draft.locator('.draft-public').waitFor()
    }
    assert.equal(await draft.locator('.draft-public').count(),Number(n>=3))
    if(n>=3)assert.ok((await draft.locator('.draft-public').innerText()).includes(shared))
    else assert.ok(!(await draft.innerText()).includes(shared))
    assert.equal(await draft.locator('.pick-slot img[alt="未公开"]').count(),Number(n===5))
    assert.ok(!(await draft.innerHTML()).includes('private-draft-lock'))
  }

  async function capture(file) {
    await page.waitForFunction(()=>{
      const box=document.querySelector('.director-draft')
      const images=box.querySelectorAll('.ban-slot[data-status="locked"] img, .draft-final img, .orbit img, .pick-slot[data-status="locked"] img')
      return images.length>=3 && [...images].every(i=>i.complete && i.naturalWidth>0)
    },null,{timeout:5000})
    await page.waitForTimeout(450)
    const errors=await draft.evaluate(el=>{
      const frame=document.querySelector('#desk').getBoundingClientRect()
      const tools=document.querySelector('#desk .tools')?.getBoundingClientRect()
      const left=el.querySelector('[data-side="0"]').getBoundingClientRect()
      const right=el.querySelector('[data-side="1"]').getBoundingClientRect()
      const bad=[]
      if(left.right>right.left+1||Math.abs(left.width-right.width)>1)bad.push('asymmetric sides')
      for(const node of el.querySelectorAll('.draft-side,.ban-slot,.pick-slot,.draft-progress,.draft-final,.draft-public')) {
        const r=node.getBoundingClientRect()
        if(!r.width||!r.height||r.left<frame.left-1||r.right>frame.right+1||
          r.top<frame.top-1||r.bottom>(tools?.top??frame.bottom)+1)bad.push(node.className)
      }
      return bad
    })
    assert.deepEqual(errors,[],file)
    await page.screenshot({path:path.join(out,file),quality:95})
  }

  try {
    for (const n of [0,1,2]) await step(n)
    await capture('draft-ban.jpg')
    await page.keyboard.press('f')
    assert.equal(await page.locator('#desk .tools').count(),0)
    for(const n of [3,4,5]) await step(n)
    await capture('draft.jpg')
    await page.evaluate(()=>{
      // Even a stale, over-specified hidden record must render as a back.
      Object.assign(window.fixture.g.chosenDisasters[0],{cardId:'PRIVATE-DRAFT',name:'PRIVATE-DRAFT',imageUrl:'/PRIVATE-DRAFT.png'})
    })
    assert.ok(!(await draft.innerHTML()).includes('PRIVATE-DRAFT'))
    await page.evaluate(()=>{window.fixture.g.disasterPreparationStep=6})
    await draft.waitFor({state:'detached'})
    await page.setViewportSize({width:1920,height:1080})
    await step(2,1,'season')
    await step(5,1,'season')
    await capture('draft-reversed.jpg')
    for (const mode of ['none','random']) {
      await page.evaluate(mode=>{Object.assign(window.fixture.g,{disasterMode:mode,disasterPreparationStep:0})},mode)
      await draft.waitFor({state:'detached'})
    }
  } finally {
    await page.evaluate(()=>{
      const {g,savedDraft}=window.fixture
      for(const [key,defined,value] of savedDraft) {
        if(defined)g[key]=value
        else delete g[key]
      }
      delete window.fixture.savedDraft
    })
    await page.setViewportSize({width:1280,height:720})
    if(await page.locator('.director.clean').count())await page.keyboard.press('f')
    await page.waitForSelector('#desk .tools')
    await draft.waitFor({state:'detached'})
    await page.waitForTimeout(370)
  }
  console.log('Director: ban/reveal/private picks, first player on either side and non-draft modes passed')
}
