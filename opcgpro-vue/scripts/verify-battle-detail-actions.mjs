// Run against scripts/preview-l12-battle-layout.mjs with local card assets.
// Real pointer events and recipient projections only. No external requests.
import assert from 'node:assert/strict'
import { existsSync } from 'node:fs'
import path from 'node:path'
import { PNG } from 'pngjs'
import { chromium } from 'playwright'

const base = new URL(process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(base.hostname, '127.0.0.1')
const root = process.env.L12_CARD_ASSET_ROOT
assert(root && existsSync(path.join(root,'card-assets.manifest.json')))
const out = process.env.L12_DETAIL_OUT
const browser = await chromium.launch({channel:'msedge', headless:true})
const sizes = [[320,480],[320,568],[360,800],[390,844],[430,932],[480,270],[568,320],[844,390],
  [270,480,'landscape'],[390,844,'landscape'],[768,1024],[1280,720],[1600,900],[2560,1080]]
const errors = []
let count = 0

async function run([width,height,mode='auto']) {
  const mobile = width < 1000
  const id = [width,height,mode].join('-')
  const page = await browser.newPage({viewport:{width,height},isMobile:mobile,hasTouch:mobile})
  page.setDefaultTimeout(7500)
  page.on('pageerror',e=>errors.push([id,'runtime',e.message]))
  await page.addInitScript(m=>localStorage.setItem('l12-battle-orientation-v1',m),mode)
  await page.route('**/*', r=>{
    const u = new URL(r.request().url())
    if (/^\/card-assets\/(card-assets\.manifest\.json|cards\/[\w./-]+)$/.test(u.pathname)) {
      const file = path.join(root,u.pathname.slice(13))
      if (existsSync(file)) return r.fulfill({path:file})
    }
    return u.origin===base.origin && !u.pathname.startsWith('/api/') ? r.continue() : r.abort()
  })
  const one = s=>page.locator(s).first()
  const settle = ()=>page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r()))))
  const shot = async key=>{
    if (out) await page.screenshot({path:path.join(out,id+'-'+key+'.jpg'),quality:88})
  }
  async function load(q) {
    await page.goto(base+'?canvas=1&field=full&'+(mobile?'mobile=1&':'')+q,{waitUntil:'domcontentloaded'})
    await one('.formation-slot').waitFor()
    await page.waitForTimeout(320)
  }
  async function point(loc,click=false) {
    await loc.waitFor()
    const hit = await loc.evaluate(el=>{
      const b=el.getBoundingClientRect()
      for(const [x,y] of [[.5,.5],[.18,.18],[.82,.18],[.18,.82],[.82,.82]]) {
        const top=document.elementFromPoint(b.x+x*b.width,b.y+y*b.height)
        if (!el.contains(top)) return el.className+' blocked by '+(top?.className ?? 'viewport')
      }
      return [b.x+b.width/2,b.y+b.height/2]
    })
    assert(Array.isArray(hit),String(hit))
    if (click) {
      if(mobile) await page.touchscreen.tap(...hit)
      else await page.mouse.click(...hit)
      await settle()
    }
  }
  const click = s=>point(one(s),true)
  const actions = ()=>page.evaluate(()=>window.__sentCommands.filter(x=>x.type==='gameAction'||x.type==='teamAction'))
  async function aligned(selector,expected=2) {
    const buttons=page.locator(selector)
    await buttons.first().waitFor()
    assert.equal(await buttons.count(),expected,selector)
    const rects=await buttons.evaluateAll(els=>els.map(e=>{
      const {x,y,width,height}=e.getBoundingClientRect()
      return {x,y,width,height,over:e.scrollWidth>e.clientWidth+1||e.scrollHeight>e.clientHeight+1}
    }))
    for (const [i,b] of rects.entries()) {
      await point(buttons.nth(i))
      const a=rects[0]
      assert(!b.over && Math.abs(a.width-b.width)<=1 && Math.abs(a.height-b.height)<=1 &&
        (Math.abs(a.x-b.x)<=1 || Math.abs(a.y-b.y)<=1),selector+' '+JSON.stringify(rects))
    }
  }
  async function moraleFits(n) {
    const stacks=page.locator('.resource-morale-stack')
    assert.equal(await stacks.count(),2)
    for(const stack of await stacks.all()) {
      assert.equal(await stack.locator('.morale-orb').count(),n)
      const issue=await stack.evaluate(box=>{
        const b=box.getBoundingClientRect()
        const orbs=[...box.querySelectorAll('.morale-orb')].map(el=>el.getBoundingClientRect())
        return orbs.findIndex((r,i)=>!r.height||!r.width||r.x<b.x-1||r.y<b.y-1||r.right>b.right+1||r.bottom>b.bottom+1
          || orbs.slice(0,i).some(p=>p.x<r.right-1&&p.right>r.x+1&&p.y<r.bottom-1&&p.bottom>r.y+1))
      })
      assert.equal(issue,-1,'overlapping or clipped morale '+n+' index '+issue)
    }
  }
  async function checkDensity() {
    let anchors
    for(const n of [8,9,12,14,18]) {
      await page.evaluate(n=>{
        const g=window.__l12State.game
        for(const pl of g.players) {
          pl.morale=Array.from({length:Math.min(n,12)},(_,i)=>({...pl.morale[0],instanceId:pl.playerIndex+'-m'+i,
            isGodPower:i===1,resourceType:i===2?'black-lotus':undefined,tapped:i>=5}))
          pl.temporaryMorale=Math.max(0,n-12)
        }
        g.revision++
      },n)
      await settle()
      await moraleFits(n)
      const rects=await page.locator('.mini-master,.formation-slot,.mat-piles .pile,.resource-faction-action,.resource-morale-summary')
        .evaluateAll(els=>els.flatMap(e=>{
          const {x,y,width,height}=e.getBoundingClientRect()
          return [x,y,width,height]
        }))
      anchors ??= rects
      assert.deepEqual(rects.length,anchors.length)
      assert(rects.every((x,i)=>Math.abs(x-anchors[i])<=1),'resource count displaced another control at '+n)
      if(n===14)await shot('resources')
    }
  }
  async function clearOfRails(selector) {
    const overlap=await page.locator(selector).evaluateAll(els=>{
      const rails=document.querySelectorAll('.battle-route-controls button,.mobile-card-inspector-handle-global')
      for(const el of els) for(const rail of rails) {
        if(!rail.offsetWidth||getComputedStyle(rail).visibility==='hidden')continue
        const r=rail.getBoundingClientRect(),b=el.getBoundingClientRect()
        if(r.left<b.right && b.left<r.right && r.top<b.bottom && b.top<r.bottom)
          return [el.innerText,rail.innerText,b.toJSON(),r.toJSON()]
      }
    })
    assert(!overlap,'control overlap '+JSON.stringify(overlap))
  }
  async function check(key,job) {
    try { await job(); count++; console.log('PASS',id,key) }
    catch(e) {
      await shot(key+'-failure')
      const failure = [id,key,e.message.slice(0,300)]
      console.error('FAIL',...failure)
      errors.push(failure)
    }
  }
  try {
    if(!mobile) await check('desktop-density',async()=>{
      await load('rankedClock=1&hand=8&morale=8&active=5')
      await checkDensity()
    })
    if(mobile) await check('rail',async()=>{
      await load('rankedClock=1&hand=8&trials=2&myTrials=1&morale=8&active=5')
      const orbs=page.locator('.session-disaster-strip button')
      assert.equal(await orbs.count(),4)
      for(const el of await orbs.all()) {
        const clip = await el.evaluate(e=>{
          const b=e.getBoundingClientRect()
          for(let a=e.parentElement;a;a=a.parentElement) {
            const r=a.getBoundingClientRect(),c=getComputedStyle(a)
            if ((c.overflowX!=='visible'&&(b.x<r.x-1||b.right>r.right+1)) ||
                (c.overflowY!=='visible'&&(b.y<r.y-1||b.bottom>r.bottom+1))) return a.className
          }
        })
        assert(!clip,'disaster clipped by '+clip)
      }
      await aligned('.battle-route-controls button')
      await shot('rail')
      const end=one('[data-tutorial-action="end-turn"]')
      await point(end)
      assert(await end.evaluate(el=>{
        const dock=el.closest('.mobile-battle-dock').getBoundingClientRect()
        const r=el.getBoundingClientRect()
        return r.left>=dock.left-1 && r.top>=dock.top-1 && r.right<=dock.right+1 && r.bottom<=dock.bottom+1
      }),'end turn outside mobile dock')
      if (width<height&&mode==='auto') {
        const buttons=page.locator('.mobile-battle-dock__utility button,.mobile-card-inspector-handle-global,.mobile-record-trigger,[data-tutorial-action="end-turn"]')
        const boxes=await buttons.evaluateAll(els=>els.map(e=>e.getBoundingClientRect().toJSON()))
        assert.equal(boxes.length,6)
        for(const e of await buttons.all())await point(e)
        assert(boxes.every(b=>Math.abs(b.y-boxes[0].y)<=1&&Math.abs(b.height-boxes[0].height)<=1),JSON.stringify(boxes))
      }
      const trials=page.locator('.mobile-extra-zone .mobile-extra-card')
      assert.equal(await trials.count(),3)
      for(const card of await trials.all())await point(card)
      await checkDensity()
      if(width>height) {
        const rail=one('.left-rail')
        if(await rail.evaluate(r=>r.scrollHeight>r.clientHeight+1)){
          const pos=await rail.boundingBox()
          await page.mouse.move(pos.x+pos.width/2,pos.y+pos.height/2)
          await page.mouse.wheel(0,600)
          await page.waitForTimeout(350)
          assert(await rail.evaluate(r=>r.scrollTop+r.clientHeight>=r.scrollHeight-2),'unreachable phase track')
          await shot('rail-end')
        }
      }
    })
    if(mobile) await check('return-morale',async()=>{
      await load('morale-payment=1&payment-return=1&rankedClock=1&morale=8&active=5')
      await page.evaluate(()=>{
        const g=window.__l12State.game
        g.prompts[0].presentation={title:'能力',instruction:'请选择恰好2张符合条件的士气并确认。',situation:'〈能力〉需要返还2张可选士气才能继续。'}
        g.revision++
      })
      await settle()
      await shot('return')
      await aligned('.morale-strip .actions button')
      assert(await one('.morale-strip').evaluate(el=>{
        const board=el.closest('.board-center').getBoundingClientRect()
        return [...el.querySelectorAll('.actions button,.choices button:first-child')].every(e=>{
          const r=e.getBoundingClientRect()
          return r.left>=board.left-1 && r.top>=board.top-1 && r.right<=board.right+1 && r.bottom<=board.bottom+1
        })
      }),'payment outside board')
      assert(await page.locator('.morale-strip .actions button').evaluateAll(els=>els.every(e=>{
        const range=document.createRange()
        range.selectNodeContents(e)
        const b=range.getBoundingClientRect()
        const line=document.documentElement.dataset.l12Rotated==='true'?b.width:b.height
        return line<parseFloat(getComputedStyle(e).lineHeight)*1.5
      })),'wrapped payment action')
      await moraleFits(8)
    })
    if(mobile) await check('candidates',async()=>{
      await load('card-choice=1&choice-count=20&mixed-availability=1')
      const strip=one('.prompt-choices.prompt-card-strip')
      const cards=strip.locator('.prompt-card-candidate')
      await cards.first().waitFor()
      await shot('candidates')
      assert.equal(await cards.count(),20)
      assert(await strip.evaluate(e=>e.scrollWidth>e.clientWidth))
      const inspect=card=>card.evaluate(e=>{
        const body=e.closest('.prompt-choice-body').getBoundingClientRect()
        const art=e.querySelector('.l12-card-image')
        const label=e.querySelector('.prompt-card-candidate__name')
        const w=e.offsetWidth
        return w>=70 && art.offsetHeight>=38 && art.offsetWidth>=30 && label.offsetWidth>=44 &&
          [art,label].every(n=>{
            const r=n.getBoundingClientRect()
            return document.documentElement.dataset.l12Rotated==='true'
              ? r.left>=body.left-1 && r.right<=body.right+1
              : r.top>=body.top-1 && r.bottom<=body.bottom+1
          })
      })
      assert(await inspect(cards.first()),'first candidate clipped')
      await point(cards.first())
      await strip.evaluate(e=>e.scrollTo({left:e.scrollWidth,behavior:'instant'}))
      await page.waitForTimeout(180)
      assert(await inspect(cards.last()),'last candidate clipped')
      await point(cards.last())
    })
    await check('button-pairs',async()=>{
      await load('rankedClock=1&morale=8&active=5&action-fixture=1')
      await aligned('.battle-route-controls button')
      if (mobile) {
        await click('.mobile-record-trigger')
        await page.waitForTimeout(310)
        await aligned('.mobile-record-actions button')
        await clearOfRails('.mobile-record-actions button')
        await click('.mobile-record-close')
        await page.waitForTimeout(300)
        await click('.my-half .resource-morale-summary')
        await page.waitForTimeout(300)
        await aligned('.mobile-morale-header-actions button')
        await clearOfRails('.mobile-morale-header-actions button')
        await point(page.locator('.mobile-morale-header-actions button').last(),true)
        await page.waitForTimeout(300)
      }
      await click('.my-half .pile.graveyard')
      await page.waitForTimeout(300)
      await aligned('.graveyard-actions button')
      await clearOfRails('.graveyard-actions button')
      await click('.graveyard-close')
      await page.waitForTimeout(300)
      await click('.battle-route-controls .surrender')
      await aligned('.battle-session[open] .actions button')
      await click('.dialog-decline')
      assert.deepEqual(await actions(),[])
      await load('game-over=win')
      await page.waitForTimeout(1800)
      await aligned('.report-actions > button',3)
      await shot('result')
    })
    for (const n of [3,12]) await check('order'+n,async()=>{
      await load('order-direction-fixture='+(n===3?'all-top-bottom':'all-bottom'))
      if(n>3) await page.evaluate(n=>{
        const g=window.__l12State.game,p=g.prompts[0],pl=g.players[g.you]
        pl.hand=Array.from({length:n},(_,i)=>({...pl.hand[i%3],instanceId:'order-'+i}))
        pl.handCount=n
        p.validChoices=pl.hand.map(c=>c.instanceId)
        p.data.displayCardIds=p.validChoices.join('|')
        p.minChoose=p.maxChoose=n
        p.promptId+='-long'
        g.revision++
      },n)
      const row=one('.all-placement-row'), cards=row.locator('[data-order-id]')
      await row.waitFor()
      await settle()
      assert.equal(await cards.count(),n)
      const clipped=await row.evaluate(row=>{
        const root=row.closest('.order-stage'),r=row.getBoundingClientRect()
        const fold=root.querySelector('.fold').getBoundingClientRect()
        const range=document.createRange()
        for (const el of root.querySelectorAll('header h2,header .source')) {
          range.selectNodeContents(el)
          const t=range.getBoundingClientRect()
          if(t.right>fold.x&&t.x<fold.right&&t.bottom>fold.y&&t.y<fold.bottom) return 'fold over title'
        }
        for(const face of row.querySelectorAll('.face,.prompt-card-candidate__order')) {
          const b=face.getBoundingClientRect()
          const rotated=document.documentElement.dataset.l12Rotated==='true'
          const cross=rotated ? b.left<r.left-1||b.right>r.right+1 : b.top<r.top-1||b.bottom>r.bottom+1
          const start=rotated ? b.top<r.top-1&&b.bottom>r.top+1 : b.left<r.left-1&&b.right>r.left+1
          if(cross||start) return 'cut face or number'
        }
      })
      assert(!clipped,clipped)
      await point(one('.order-stage .fold'))
      if(n===3) {
        // The shared picture may replace a thumbnail node while decode is
        // pending. Retry only a replaced source, never an invalid stable one.
        await page.waitForFunction(async()=>{
          const images=[...document.querySelectorAll('.all-placement-row [data-order-id] .face img')]
          if(images.length!==3||images.some(i=>!i.complete||i.naturalWidth<100))return false
          return (await Promise.all(images.map(async img=>{
            const source=img.currentSrc
            try {await img.decode()}
            catch(error){
              if(img.isConnected && img.complete && img.currentSrc===source)throw error
              return false
            }
            return img.isConnected && img.complete && img.currentSrc===source && img.naturalWidth>=100
          }))).every(Boolean)
        },null,{timeout:7500})
        // Decoding can complete just before the visible picture changes resolution.
        // Require real painted pixels in each slot, including the third card.
        const boxes=await cards.locator('.face').evaluateAll(els=>els.map(e=>e.getBoundingClientRect().toJSON()))
        let paintedFrames=0
        for (let retry=0; retry<10; retry++) {
          await page.waitForTimeout(180)
          const {data,width:w}=PNG.sync.read(await page.screenshot())
          const blank=boxes.findIndex(b=>{
            for(let i=1;i<=8;i++) for(let j=1;j<=8;j++) {
              const k=4*(Math.floor(b.y+b.height*i/9)*w+Math.floor(b.x+b.width*j/9))
              if(data[k]+data[k+1]+data[k+2]>260) return false
            }
            return true
          })
          paintedFrames=blank<0?paintedFrames+1:0
          if(paintedFrames===2)break
          assert(retry<9,'card faces did not settle, last empty slot '+(blank+1))
        }
      }
      await shot('order'+n)
      const first=await cards.first().getAttribute('data-order-id')
      await point(cards.first(),true)
      if(n>3) {
        const next=one('.order-stage .next')
        assert(await next.evaluate(el=>Math.min(el.offsetWidth,el.offsetHeight)>=40))
        for(let j=0;j<n && await row.evaluate(r=>r.scrollLeft+r.clientWidth<r.scrollWidth-1);j++) await point(next,true)
      }
      await point(cards.last(),true)
      assert.equal(await cards.last().getAttribute('data-order-id'),first)
      assert.deepEqual(await actions(),[])
    })
    await check('optional-library',async()=>{
      await load('card-choice=1&choice-count=4')
      await page.evaluate(()=>{
        const g=window.__l12State.game,ids=['one','two','three','four']
        const data={action:'treasure-hunter',sourceName:'宝藏猎人',cardSelection:'true',displayCardIds:ids.join('|')}
        ids.forEach((id,i)=>{
          data[id+':zone']='牌库'
          data[id+':cardId']=i%2?'S01-0107':'S01-0106'
          data[id+':name']=i%2?'张飞':'关羽'
          data[id+':cardType']='legion'
        })
        g.prompts=[{promptId:'optional-library',playerIndex:g.you,kind:'optional-card',text:'选择一张牌',
          validChoices:[...ids,'skip'],minChoose:1,maxChoose:1,data,choiceLabels:{skip:'不加入手牌'},createdRevision:g.revision}]
        g.revision++
      })
      const cards=page.locator('.library-card')
      await cards.first().waitFor()
      await page.waitForTimeout(230)
      assert.equal(await cards.count(),2)
      await shot('library')
      await point(one('.library-fold'))
      await point(one('.library-actions button'))
      await point(one('.library-meta button'))
      assert(await one('.library-confirm').isDisabled())
      await point(cards.nth(1),true)
      await aligned('.library-actions button')
      if(mobile) {
        await click('.mobile-card-inspector-handle-global')
        assert.equal(await one('.mobile-card-inspector h2').innerText(),'张飞')
        await page.waitForTimeout(300)
        await shot('detail')
        await click('.mobile-card-inspector header button')
        await page.waitForTimeout(300)
      }
      await click('.library-meta button')
      assert.equal(await cards.count(),4)
      await click('.library-meta button')
      assert.equal(await cards.count(),2)
      assert.equal(await cards.nth(1).getAttribute('aria-pressed'),'true')
      assert.deepEqual(await actions(),[])
      await click('.library-actions button')
      assert.deepEqual((await actions()).map(a=>a.command.cardInstanceIds),[['skip']])
    })
    if ([390,1280].includes(width)) await check('opening-late-portrait',async()=>{
      let release
      const blocked=new Promise(r=>{release=r})
      const portrait='**/cards/**/ST02-M1/**/board-480.webp'
      await page.route(portrait,async route=>{await blocked;await route.fallback()})
      try {
        await load('opening-fixture=1&opening-role=owner&motion=standard')
        await one('.opening-faceoff:not(.ready)').waitFor({state:'attached'})
        await page.waitForTimeout(240)
        assert(await one('.mobile-card-inspector-handle-global').isHidden())
        assert.equal(await page.locator('.mini-master .master-art:visible').count(),0)
        await shot('pending')
      } finally {release()}
      await one('.opening-faceoff.ready').waitFor()
      await page.unroute(portrait)
      await page.evaluate(()=>{
        for(const a of document.getAnimations().filter(a=>a.animationName?.startsWith('opening-'))){
          a.pause()
          a.currentTime=a.effect.getComputedTiming().duration*.35
        }
      })
      await settle()
      assert(await page.locator('.opening-versus-player strong').evaluateAll(els=>els.length===2&&els.every(e=>e.scrollWidth<=e.clientWidth+1)))
      await shot('opening')
      await click('.initiative-skip')
      assert.equal(await page.locator('.mini-master .master-art:visible').count(),2)
    })
    if (!mobile) for(const kind of ['doubleDragon','deity']) await check(kind,async()=>{
      await load('hand=8&rankedClock=1')
      await page.evaluate(kind=>{
        const s=window.__l12State,g=s.game
        s.recoveryPhase='snapshot-acknowledged'
        const seats=kind==='doubleDragon'?[0,1,0,1]:[0,1,1]
        for(let i=2;i<seats.length;i++){
          const x=JSON.parse(JSON.stringify(g.players[seats[i]]))
          x.name='末席测试玩家'+i
          x.playerIndex=i
          x.hand=[]
          g.players.push(x)
        }
        if(kind==='doubleDragon') for(const pl of g.players) pl.field.forEach(row=>row.push(null))
        else g.you=1
        g.variant={variantId:kind,seats,cities:kind==='deity'?['S01-0101',null,null]:seats.map(()=>null),
          armor:[[{cardId:'S01-0102',instanceId:'test-armor'}],[]],sharedAvailable:true}
        s.teamFrame={matchId:g.matchId,roomCode:s.room.roomCode,me:g.you,teammate:'南星',offsetMs:0,
          state:{revision:2,owner:null,ownerUntil:null,offerBy:null,offerUntil:null,notice:null}}
        g.revision++
      },kind)
      const toggle=one('.comm-btn')
      await toggle.waitFor()
      await page.waitForTimeout(350)
      const publicInfo=kind==='deity'?one('.variant-bar .city .mini'):page.locator('.variant-bar .master-thumb').last()
      const layers=page.locator('.variant-bar .layer:visible,.comm-layer.open')
      await point(publicInfo,true)
      assert.equal(await layers.count(),1)
      await point(toggle,true)
      await click('.signal-toggle')
      assert.equal(await layers.count(),1)
      await page.evaluate(()=>{
        const s=window.__l12State
        s.game={...s.game,revision:s.game.revision+1}
      })
      await settle()
      assert.equal(await toggle.getAttribute('aria-expanded'),'true')
      await aligned('.comm-wrap > button')
      await shot(kind)
      const signals=page.locator('.signal-button')
      assert.equal(await signals.count(),5)
      for (const b of await signals.all()) await point(b)
      await point(signals.last(),true)
      assert.deepEqual((await actions()).filter(x=>x.operation!=='refresh').map(x=>[x.operation,x.revision]),[['signal:thanks',2]])
      await point(publicInfo,true)
      assert.equal(await toggle.getAttribute('aria-expanded'),'false')
      assert.equal(await layers.count(),1)
      await page.keyboard.press('Escape')
      await settle()
      assert.equal(await layers.count(),0)
      await point(toggle,true)
      await page.evaluate(()=>{const s=window.__l12State;s.game={...s.game,matchId:'next-match'}})
      await settle()
      assert.equal(await page.locator('.comm-layer.open').count(),0)
    })
  } finally {await page.close()}
}
try {
  await Promise.all([0,1].map(async lane=>{
    for(const size of sizes.filter((_,i)=>i%2===lane)) await run(size)
  }))
  console.log('Battle details passed',count,'failed',errors.length)
  assert.deepEqual(errors,[])
} finally {await browser.close()}
