import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { publicRevealSummary } from '../src/l12/game/publicRevealPresentation.ts'
import { effectResultPresentationText, factionRuneText, moraleFlipResultText } from '../src/l12/game/effectResultPresentation.ts'
import { compactRevealReceipt } from '../src/l12/game/publicRevealReceipt.ts'
import { cardEffectPresentationCards, isCardEffectPresentationEvent } from '../src/l12/game/visualTransitionProjection.ts'

// Read only the opt-in synthetic traversal export, never player replays.
// Run against preview-l12-battle-layout.mjs and an offline asset manifest.
const [base,inventory,projections,art,out] = process.argv.slice(2)
assert.equal(new URL(base).hostname,'127.0.0.1')
for (const dir of [inventory, projections, art, out]) assert(path.isAbsolute(dir))
fs.mkdirSync(out,{recursive:true})
const read = file => fs.readFileSync(file,'utf8')
const catalog = JSON.parse(read(inventory))
const manifest = JSON.parse(read(path.join(art,'card-assets.manifest.json')))
const assets = manifest.cards
const cardIds = new Set([...catalog.CardsWithoutAbilities,...catalog.Abilities.map(a=>a.CardId)])
assert.equal(cardIds.size,catalog.CardCount)
const scenes = catalog.Abilities.flatMap(a=>a.Definition.Presentations)
assert.equal(new Set(scenes.map(s=>s.SceneId)).size,scenes.length)
const cases = [], seen = new Set(), streams = new Set(), playable = []
const triggered = new Set(), sourcesWithResults = new Set()
const leaks = [], issues = []
const totals = {cards:cardIds.size, abilities:catalog.Abilities.length, scenes:scenes.length, artwork:0,
  branches:0, pairs:0, resultEvents:0, displays:0, groups:0}
const save = (file, data) => fs.writeFileSync(path.join(out,file),JSON.stringify(data,null,2))
function add(id,text,faces) {
  assert(text.trim(), id)
  if (/\bABILITY\s*\d|Cost|\{(?:playerName|cardName|count)\}|\bundefined\b|\[object Object\]/i.test(text)) leaks.push({id,text})
  const key = JSON.stringify([faces,text])
  if (seen.has(key)) return
  seen.add(key)
  cases.push({id,text,faces})
}
// Catalog text is measured with public dummy values only. These previews
// do not authorize a hidden or rule-only scene for the actual public queue.
for (const scene of scenes) {
  const a = assets[scene.CardId]
  assert(a,scene.CardId)
  const source = {cardId:scene.CardId,name:a.name,instanceId:'measured',cardType:a.cardType}
  const effectText = scene.EffectiveText.replaceAll('{cardName}','狮心王理查一世')
    .replaceAll('{count}','12').replaceAll('{playerName}','测试选手')
  const event = {type:'effect-result',sequence:1,cards:[source],playerIndex:0,effectSceneId:scene.SceneId,
    effectAbilityId:scene.AbilityId,effectText,effectResultStatus:'resolved'}
  const text = publicRevealSummary([{event,text:effectResultPresentationText(event,source)}])
  add(scene.SceneId,text,[a.orientation])
  if (['effect','effect-trigger','search','reveal'].includes(scene.EventType)) {
    const sample = {...event, text:effectText, type:scene.EventType==='effect'?'effect-result':scene.EventType}
    const expected = sample.type==='effect-result'?text:publicRevealSummary([{event:sample,text:effectText}])
    playable.push({event:sample,expected})
  }
}
let amaterasu
for (const line of read(projections).trim().split(/\r?\n/)) {
  const {evidence,branch,views} = JSON.parse(line)
  const id = evidence.split('/')[0]
  streams.add(id+'/'+branch)
  totals.pairs++
  assert.equal(views.length,2)
  for (const [seat,events] of views.entries()) {
    const groups = new Map()
    for (const event of events) {
      if (event.type==='effect-result') totals.resultEvents++
      if (!isCardEffectPresentationEvent(event) && !['search','reveal'].includes(event.type)) continue
      const cards = cardEffectPresentationCards(event)
      const source=cards[0]
      if (!source || source.hidden) continue
      if (event.type==='effect-result' && event.effectSceneId) {
        triggered.add(event.effectSceneId)
        sourcesWithResults.add(source.cardId)
      }
      const text = factionRuneText(event) || moraleFlipResultText(event,events) ||
        (event.type==='effect-result' ? compactRevealReceipt(event,source,events) ??
          effectResultPresentationText(event,source) : event.effectText || event.text)
      const caption = {event,text}
      const key = evidence+'/'+branch+'/'+seat+'/'+event.sequence
      const summary = publicRevealSummary([caption])
      totals.displays++
      add(key,summary,cards.filter(c=>!c.hidden).map(c=>assets[c.cardId]?.orientation || 'portrait'))
      if (!event.playerLogGroupId) continue
      const g = groups.get(event.playerLogGroupId) || []
      g.push(caption)
      groups.set(event.playerLogGroupId,g)
    }
    for (const [name,g] of groups) {
      if (g.length<2) continue
      totals.groups++
      const sources = new Map(g.flatMap(c=>cardEffectPresentationCards(c.event)).filter(c=>!c.hidden).map(c=>[c.instanceId,c]))
      const summary = publicRevealSummary(g)
      const key = evidence+'/'+branch+'/'+seat+'/'+name
      add(key,summary,[...sources.values()].slice(0,4).map(c=>assets[c.cardId]?.orientation || 'portrait'))
      if (id==='S01-04M1' && g.some(x=>x.event.effectResultStatus==='skipped' && x.text.includes('费用降低结算后'))) {
        const paid=g[0].event.playerLogSemantic.outcomeLabel.split('已支付费用：')[1]
        assert(['消耗1士气','消耗1神力'].includes(paid))
        assert.equal(summary.split(paid).length-1,1)
        assert.match(summary,/跳过击杀/)
        if(paid==='消耗1士气') amaterasu=g.map(c=>c.event)
      }
    }
  }
}
totals.branches=streams.size
totals.visibleProjectedResultScenes=triggered.size
totals.visibleProjectedResultCards=sourcesWithResults.size
for (const id of cardIds) for (const b of ['minimum','maximum','decline','adversarial']) assert(streams.has(id+'/'+b),id+'/'+b)
assert(amaterasu,'real projected split cost case required')
for (const count of [2,3,4]) for(const orientation of ['portrait','landscape'])
  add('multi-'+orientation+count,'同时展示 '+count+' 张卡牌',Array(count).fill(orientation))
const {chromium} = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const browser = await chromium.launch({channel:'msedge',headless:true})
const profiles=[],errors=[]
try {
  const page=await browser.newPage()
  page.setDefaultTimeout(16000)
  page.on('pageerror',e=>errors.push(e.message))
  const routeAssets=r=>{
    const u=new URL(r.request().url())
    const m=u.pathname.match(/^\/card-assets\/(card-assets\.manifest\.json|cards\/[\w./-]+)$/)
    if(m && !m[1].includes('..')) {
      const file=path.join(art,m[1])
      if (fs.existsSync(file)) return r.fulfill({path:file})
    }
    if (u.hostname==='127.0.0.1')return r.continue()
    return r.abort()
  }
  await page.route('**/*',routeAssets)
  for(const [width,height] of [[1440,810],[844,390],[568,320],[390,844],[320,568]]){
    const size=width+'x'+height
    await page.setViewportSize({width,height})
    await page.goto(base+'?canvas=1&field=full&hand=5'+(width<1024?'&mobile=1':''),{waitUntil:'domcontentloaded'})
    await page.locator('.formation-slot').first().waitFor()
    await page.waitForTimeout(450)
    await page.evaluate(events=>{
      const g=window.__l12State.game
      const seq=Math.max(...g.recentEvents.map(e=>e.sequence),0)+1
      for(const e of events){
        e.sequence+=seq
        if(e.playerPresentationFactSequences)e.playerPresentationFactSequences=e.playerPresentationFactSequences.map(i=>i+seq)
        if(e.causeSequence)e.causeSequence+=seq
      }
      g.recentEvents=[...g.recentEvents,...events]
      g.revision++
    },amaterasu)
    const live=page.locator('.public-reveal-animation').first()
    await live.locator('strong').getByText(/跳过击杀/).or(live.locator('strong').filter({hasText:'跳过击杀'})).first().waitFor()
    await live.locator('.public-reveal-card-ready').first().waitFor()
    await page.waitForTimeout(500)
    const banner=await live.innerText()
    assert.equal(banner.split('消耗1士气').length-1,1)
    await page.screenshot({path:path.join(out,'effect-'+size+'.jpg'),quality:90})
    // Use a copy of the live scoped DOM so testing every text and face count
    // never advances the client's animation queue or alters game state.
    const result=await live.evaluate((el,cases)=>{
      const original=el.cloneNode(true), parent=el.parentNode
      original.classList.remove('public-reveal-enter-from','public-reveal-enter-active','public-reveal-enter-to')
      original.style.opacity='0'
      const rail=original.querySelector('.public-reveal-cards')
      const face=rail.firstElementChild.cloneNode(true)
      face.style.animation='none'
      const overlaps=(a,b)=>Math.min(a.right,b.right)-Math.max(a.left,b.left)>2 && Math.min(a.bottom,b.bottom)-Math.max(a.top,b.top)>2
      const errors=[]
      let max=0
      for(let i=0;i<cases.length;i+=36){
        const batch=cases.slice(i,i+36).map(c=>{
          const probe=original.cloneNode(true), r=probe.querySelector('.public-reveal-cards')
          probe.querySelector('strong').textContent=c.text
          r.replaceChildren(...c.faces.map(f=>{
            const item=face.cloneNode(true)
            item.classList.toggle('horizontal',f==='landscape')
            return item
          }))
          parent.append(probe)
          return probe
        })
        batch.forEach((probe,k)=>{
          const c=cases[i+k], label=probe.querySelector('strong')
          const photos=[...probe.querySelector('.public-reveal-cards').children]
          const l=label.getBoundingClientRect()
          const boxes=photos.map(e=>e.getBoundingClientRect())
          const problems=[]
          max=Math.max(max,label.scrollHeight)
          if (label.scrollHeight>label.clientHeight+1||label.scrollWidth>label.clientWidth+1) problems.push('clipped')
          if ([l,...boxes].some(r=>r.x< -1||r.y< -1||r.right>innerWidth+1||r.bottom>innerHeight+1||r.width<1||r.height<1))problems.push('viewport')
          if (boxes.some((r,n)=>overlaps(l,r)||boxes.slice(n+1).some(b=>overlaps(r,b))))problems.push('overlap')
          if (problems.length) errors.push({id:c.id,problems,text:c.text,faces:c.faces,position:[l.x,l.y,l.width,l.height]})
        })
        batch.forEach(probe=>probe.remove())
      }
      return {max,errors}
    },cases)
    // Replay the actual first and second segment in two revisions close to
    // expiry. Check both the original owner and the extra reading time.
    if(width===844) {
      await live.waitFor({state:'detached'})
      await page.evaluate(events=>{
        const g=window.__l12State.game
        const shift=Math.max(...g.recentEvents.map(e=>e.sequence))+1
        const deliver=e=>{
          e.sequence+=shift
          if(e.causeSequence)e.causeSequence+=shift
          e.playerLogGroupId+='-delayed'
          g.recentEvents=[...g.recentEvents,e]
          g.revision++
        }
        deliver(events[0])
        window.setTimeout(()=>deliver(events[1]),2520)
      },amaterasu)
      await live.locator('.public-reveal-card-ready').first().waitFor()
      const owner = await live.getAttribute('data-presentation-owner-key')
      assert(owner)
      await live.locator('strong').filter({hasText:'跳过击杀'}).waitFor()
      await page.waitForTimeout(850)
      assert.equal(await live.getAttribute('data-presentation-owner-key'),owner)
      assert.equal((await live.innerText()).split('消耗1士气').length-1,1)
      assert.equal(await live.locator('.public-reveal-card-ready').count(),1)
      await live.waitFor({state:'detached'})
      totals.lateSegment=true
    }
    profiles.push({size,checks:cases.length,maxCaptionHeight:result.max,failures:result.errors.length})
    issues.push(...result.errors.map(e=>({...e,size})))
    console.log(profiles.at(-1))
  }
  // Confirm that a detailed local face for every gameplay ID actually decodes.
  const faces = [...cardIds].map(id=>{
    const entry = assets[id]
    assert(entry?.variants?.detailWebp,id)
    return [id,entry.variants.detailWebp]
  })
  const broken = await page.evaluate(async faces=>{
    const errors=[]
    for (let i=0;i<faces.length;i+=10)await Promise.all(faces.slice(i,i+10).map(async ([id,file])=>{
      const img=new Image()
      img.src='/card-assets/'+file
      try {await img.decode();if (!img.naturalWidth) errors.push(id)} catch { errors.push(id) }
    }))
    return errors
  },faces)
  totals.artwork=faces.length-broken.length
  if(process.argv.includes('--field')||process.argv.includes('--play-all')){
    totals.field=await exerciseFieldScenes(page)
    assert.equal(totals.field+playable.length,scenes.length)
  }
  const playback=process.argv.includes('--play-all') ? await exerciseCatalog(browser,routeAssets,playable) : null
  save('report.json',{totals,profiles,leaks,broken,issues,errors,playback})
  if(playback) assert.equal(playback.failures.length,0)
  console.log(JSON.stringify({totals,leaks:leaks.length,broken:broken.length,issues:issues.length,errors}))
  assert(!leaks.length&&!broken.length&&!issues.length&&!errors.length)
}finally{await browser.close()}

// Render rule actions in field slots, and the one hidden reveal with its
// temporary face on the field. Neither is a synthetic public effect result.
async function exerciseFieldScenes(page) {
  await page.setViewportSize({width:1280,height:720})
  await page.goto(base+'?canvas=1&field=empty&hand=5',{waitUntil:'domcontentloaded'})
  await page.locator('.formation-slot').first().waitFor()
  const results=[]
  for(const scene of scenes.filter(s=>['rule-action','hidden-reveal'].includes(s.EventType))) {
    const a=assets[scene.CardId], hidden=scene.EventType==='hidden-reveal'
    const id='field-'+a.cardId
    const card={cardId:a.cardId,instanceId:id,cardType:a.cardType,name:a.name,hidden:false,
      troops:2000,baseTroops:2000,cost:1,traits:[],tapped:false,summonRound:0,profession:'骑兵'}
    const event={cards:[card],type:hidden?'hidden-reveal':'move',effectSceneId:scene.SceneId,
      effectAbilityId:scene.AbilityId,text:scene.EffectiveText.replaceAll('{cardName}',a.name)}
    await page.evaluate(card=>{
      const g=window.__l12State.game, own=g.players[g.you]
      own.field=[[card,null,null],[null,null,null]]
      g.revision++
    },card)
    const tile=page.locator('.formation-slot .card-tile[data-card-instance-id="'+id+'"]')
    await tile.locator('img').first().waitFor({state:'attached'})
    await page.waitForFunction(id=>{
      const img=document.querySelector('.formation-slot [data-card-instance-id="'+id+'"] img')
      return img?.complete && img.naturalWidth>0
    },id)
    await page.waitForTimeout(180)
    await page.evaluate(({event,hidden})=>{
      const g=window.__l12State.game, own=g.players[g.you], card=event.cards[0]
      event.sequence=Math.max(0,...g.recentEvents.map(e=>e.sequence))+1
      event.playerIndex=g.you
      if(hidden) own.field[0][0]={...card,hidden:true,identityKnown:false}
      else {
        event.playerBattlefieldMovement={facts:[{instanceId:card.instanceId,battlefieldPlayerIndex:g.you,fromRow:0,fromSlot:0,toRow:1,toSlot:2}]}
        own.field[0][0]=null
        own.field[1][2]=card
      }
      g.recentEvents=[event]
      g.revision++
    },{event,hidden})
    if (hidden) {
      await page.waitForTimeout(480)
      assert.equal(await tile.locator('img').first().getAttribute('alt'),card.name)
      await page.screenshot({path:path.join(out,'hidden-visible.jpg'),quality:90})
      await tile.locator('.covered-card-back').waitFor({timeout:4700})
      await page.screenshot({path:path.join(out,'hidden-ended.jpg'),quality:90})
    } else {
      const flight=page.locator('[data-movement-instance-id="'+id+'"][data-movement-from="field"][data-movement-to="field"]')
      await flight.first().waitFor({state:'attached',timeout:2200})
      assert.equal(await flight.count(),1)
      const cue=page.locator('.l12-action-presentation.kind-cavalry-move strong')
      assert.equal(await cue.innerText({timeout:1100}),card.name+' · 前排 → 后排')
      if(!results.length){
        await page.waitForTimeout(195)
        await page.screenshot({path:path.join(out,'field-move.jpg'),quality:90})
      }
      await flight.first().waitFor({state:'detached',timeout:3300})
      const dest=page.locator('[data-tutorial-row="1"][data-tutorial-slot="2"] .card-tile[data-card-instance-id="'+id+'"]')
      await dest.waitFor()
      assert.equal(await dest.locator('img').first().getAttribute('alt'),card.name)
      // The action header has a longer fade than the card flight itself.
      await cue.waitFor({state:'detached',timeout:2000})
    }
    assert.equal(await page.locator('.public-reveal-animation').count(),0)
    results.push(scene.SceneId)
    console.log('field ok',scene.CardId)
  }
  save('field.json',results)
  return results.length
}

// One presentation at a time in each real board. This verifies the public
// rendering path only, not that the rule engine would authorize the event.
// Rule actions and hidden flips have separate surfaces and never become public
// results for this test.
async function exerciseCatalog(browser, routeAssets, samples) {
  const checks = []
  const workers = [[1366,768],[844,390],[568,320],[390,844]]
  await Promise.all(workers.map(async ([width,height],n)=>{
    const page = await browser.newPage({viewport:{width,height}})
    page.on('pageerror',e=>errors.push(e.message))
    await page.route('**/*',routeAssets)
    try {
      await page.goto(base+'?canvas=1&field=full&hand=5'+(width<1024?'&mobile=1':''),{waitUntil:'domcontentloaded'})
      await page.locator('.formation-slot').first().waitFor()
      await page.evaluate(async ()=>{
        const prefs=await import('/src/l12/audioPreferences.ts')
        prefs.audioPreferences.animation='off'
        prefs.syncAudioStore()
      })
      const batch = samples.filter((_,i)=>i%workers.length===n)
      for (const [idx,sample] of batch.entries()) {
        const observed = await page.evaluate(async ({event,expected})=>{
          const g=window.__l12State.game
          const sleep=ms=>new Promise(r=>setTimeout(r,ms))
          const select=()=>document.querySelectorAll('[data-ui-contract="public-card-reveal-animation"]')
          const started=performance.now()
          event.sequence=Math.max(0,...g.recentEvents.map(e=>e.sequence))+1
          event.playerIndex=1-g.you
          g.recentEvents=[event]
          g.revision++
          let seen=false,ready=false,actual='',failure=''
          while(performance.now()-started<5200){
            await sleep(40)
            const nodes=select(), el=nodes[0]
            if(!el){if(seen)break;continue}
            seen=true
            if(nodes.length>1) failure='duplicate'
            const label=el.querySelector('strong')
            actual=label.textContent
            const img=el.querySelector('.public-reveal-card-ready img')
            if(!img || !img.complete || !img.naturalWidth || getComputedStyle(img).visibility!=='visible') continue
            if(img.alt!==event.cards[0].name || !decodeURIComponent(img.currentSrc).includes('/'+event.cards[0].cardId+'/')) failure='wrong-face'
            if (ready || Number(getComputedStyle(el).opacity)<0.95) continue
            ready=true
            if(label.scrollHeight>label.clientHeight+1||label.scrollWidth>label.clientWidth+1) failure='clipped'
            for(const node of [img,label]){
              const b=node.getBoundingClientRect()
              if (b.width<10||b.height<10||b.x< -1||b.y< -1||b.right>innerWidth+1||b.bottom>innerHeight+1) failure='bounds'
            }
          }
          if(!seen) failure='not-mounted'
          else if(!ready) failure='not-visible'
          else if(actual!==expected) failure='caption'
          else if(select().length) failure='not-dismissed'
          return {id:event.effectSceneId,failure,...(failure?{actual,expected}:{})}
        },sample)
        checks.push({...observed,width,height})
        if(observed.failure) console.log('failure',JSON.stringify(observed))
        if((idx+1)%40===0) console.log(width,idx+1,'/',batch.length)
        if (idx===4 && checks.filter(c=>c.width===width).every(c=>c.failure))
          throw Error('Browser sample setup failed')
      }
    } finally { await page.close() }
  }))
  save('playback.json',checks)
  assert.equal(checks.length,samples.length)
  return {count:checks.length,failures:checks.filter(c=>c.failure)}
}
