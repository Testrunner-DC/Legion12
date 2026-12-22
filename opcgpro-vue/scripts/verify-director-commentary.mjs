import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'

async function checkNarrator(page) {
  const result=await page.evaluate(async()=>{
    const {createNarrator}=await import('/src/l12/game/directorNarrator.ts')
    const {position,action,health}=await import('/src/l12/game/directorCommentary.ts')
    const make=seed=>createNarrator(()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296))
    function replay(seed){
      const narrator=make(seed)
      return Array.from({length:18},()=>narrator.event('master',0,'关羽').options[0])
    }
    const card={cardId:'a',instanceId:'1',name:'关羽',troops:3000,tapped:false}
    const secret={...card,name:'未公开测试',hidden:true,instanceId:'2'}
    const player=(front,back,handCount)=>({field:[front,back],master:{hp:8},handCount})
    const g={phase:'Main',players:[player([card],[card],4),player([secret],[],5)]}
    const narrator=make(23)
    const first=position(g,narrator)
    const same=position(structuredClone(g),narrator)
    g.players[1].handCount=4
    const handOnly=position(g,narrator)
    const concealed=action({type:'attack',playerIndex:1,cards:[secret]},g,narrator)
    const firstHit=health(g,[9,8],narrator)
    g.players[0].master.hp=7
    const ordinary=health(g,[8,8],narrator,true)
    g.players[0].master.hp=3
    const critical=health(g,[7,8],narrator,true)
    g.players[0].master.hp=0
    const noWinner=health(g,[3,8],narrator)
    narrator.reset()
    const again=position(g,narrator)
    const unit={front:1,back:1,power:2000,hidden:false}
    const other={...unit,power:4000}
    narrator.reset()
    narrator.position([unit,other],0)
    const overtake=narrator.position([{...unit,power:5000},other],22000)
    const secondFlip=narrator.position([unit,other],90000)
    const low=narrator.damage(1,5,3,30000,false)
    const follow=narrator.damage(1,3,2,30500,false)
    const regained=narrator.damage(1,5,3,50000,false)
    const defeated=narrator.event('defeat',0,'张飞')
    const spare=make(1)
    const delayed=spare.damage(1,9,8,0,true)
    const gap={...unit,hand:6}
    const fewer={...unit,hand:3}
    const hand=spare.position([gap,fewer],0)
    const repeatHand=spare.position([gap,fewer],60000)
    const more={...unit,front:2,back:2}
    const counts=[make(1).position([more,unit],0),make(2).position([unit,more],0)]
    const intro=make(3).scene('intro',undefined,'杨戬','伊西斯')
    return {counts,intro,a:replay(1),b:replay(1),c:replay(987),first,same,handOnly,secondFlip,concealed,firstHit,ordinary,critical,noWinner,again,overtake,low,follow,regained,defeated,delayed,hand,repeatHand}
  })
  assert.match(result.intro.options[0],/左方.*杨戬.*右方.*伊西斯/)
  for(const [i,side] of ['左方','右方'].entries()) {
    assert.ok(result.counts[i].options.some(s=>s.includes(side+'场上比对方多两个军团')))
  }
  assert.doesNotMatch(JSON.stringify(result),/左边|右边|两边|[支只]军团/)
  assert.ok(result.overtake.options.every(s=>s.includes('左方') && s.includes('总兵力')))
  assert.doesNotMatch(result.secondFlip?.options.join()??'',/反超/)
  for(const line of [result.low,result.regained]) assert.match(line.options[0],/右方.*三点血量/)
  assert.equal(result.follow,undefined)
  assert.equal(result.delayed,undefined)
  assert.match(result.hand.options[0],/手牌/)
  assert.equal(result.repeatHand,undefined)
  assert.doesNotMatch(result.defeated.options[0],/左方|右方/)
  assert.deepEqual(result.a,result.b)
  assert.notDeepEqual(result.a,result.c)
  assert.ok(new Set(result.a).size>=3)
  assert.ok(result.a.every((s,i)=>s!==result.a[i-1] && /关羽/.test(s) && /主宰/.test(s) && s.length<=64))
  for(const call of [result.first,result.again]){
    assert.equal(call.options.length,2)
    assert.doesNotMatch(call.options.join(),/未公开测试|手牌|空场|没有军团|血量/)
  }
  for(const key of ['same','handOnly','concealed','ordinary','noWinner']) assert.equal(result[key],undefined,key)
  assert.match(result.firstHit.options[0],/左方.*八点血量/)
  assert.match(result.critical.options[0],/左方.*三点血量/)
}


async function checkClashes(page) {
  const lines = await page.evaluate(async () => {
    const { createNarrator } = await import('/src/l12/game/directorNarrator.ts')
    const { action, position, formation } = await import('/src/l12/game/directorCommentary.ts')
    const n=createNarrator(()=>0)
    const card=(id,name)=>({cardId:id,instanceId:id,name,troops:3000,tapped:false})
    const a=card('a','李靖'), b=card('b','张飞'), c=card('c','关羽')
    const player=(front,back=[])=>({field:[front,back],master:{hp:8},handCount:4})
    const g={players:[player([a,c]),player([b])],turnSerial:4,phase:'Main'}
    const attack={type:'attack',sequence:1,playerIndex:0,cards:[a],
      playerCombat:{combatId:'one',attackerInstanceId:'a',targetInstanceId:'b'}}
    const defense={type:'defense',sequence:2,playerIndex:1,cards:[card('payment','代价牌')],
      playerCombat:{combatId:'one',outcomeCode:'blocked'}}
    const combat={type:'combat',sequence:3,playerIndex:1,cards:[a,b],
      playerCombat:{...attack.playerCombat,outcomeCode:'not-defeated'}}
    g.recentEvents=[attack]
    const say=(e,prior)=>action(e,g,n,prior)?.options[0]??''
    const results={duel:say(attack),held:say(combat),block:say(defense)}
    results.other=say({...defense,playerCombat:{...defense.playerCombat,combatId:'other'}})
    results.hidden=say({...attack,cards:[{...a,hidden:true,name:'暗牌'}]})
    const before=formation(g)
    g.players[1]=player([])
    combat.playerCombat.outcomeCode='defeated'
    results.last=say(combat,before)
    results.broken=say(combat)
    g.players[1]=player([],[b])
    const empty=formation(g)
    g.players[1]=player([a],[b])
    results.fill=say({type:'enter',cards:[a],playerIndex:1},empty)
    g.players[1]=player([b])
    position(g,n)
    b.tapped=true
    results.rest=position(g,n)??null
    const master=unit=>{
      g.pendingDefense={attackerInstanceId:unit.instanceId,target:{type:'master'}}
      return say({...attack,cards:[unit],playerCombat:{}})
    }
    results.first=master(a)
    results.link=master(c)
    results.again=master(a)
    g.turnSerial++
    results.newTurn=master(a)
    n.reset()
    results.reset=master(a)
    return results
  })
  for (const key of ['duel','held','broken']) {
    assert.match(lines[key],/李靖/)
    assert.match(lines[key],/张飞/)
  }
  assert.match(lines.duel,/攻/)
  assert.doesNotMatch(lines.duel,/击破/)
  assert.match(lines.held,/没能击破|未被击破|扛住/)
  assert.match(lines.broken,/击破/)
  assert.match(lines.block,/李靖/)
  assert.match(lines.block,/挡住/)
  assert.doesNotMatch(lines.other,/李靖/)
  assert.match(lines.last,/右方/)
  assert.match(lines.last,/前排/)
  assert.match(lines.fill,/李靖/)
  assert.match(lines.fill,/前排/)
  assert.equal(lines.hidden,'')
  assert.equal(lines.rest,null)
  assert.match(lines.link,/李靖.*关羽/)
  assert.match(lines.again,/再次|再度|又一次/)
  for(const key of ['first','newTurn','reset']) assert.doesNotMatch(lines[key],/再次|再度|又一次|关羽/)
  assert.doesNotMatch(JSON.stringify(lines),/暗牌|代价牌|活跃|休整/)
  console.log('Clashes',JSON.stringify(lines))
}

async function shadowGames(page) {
  if(!process.env.L12_CAST_GAMES) return
  for(const name of fs.readdirSync(process.env.L12_CAST_GAMES).filter(n=>/^game-\d+\.json$/.test(n))) {
    const frames=JSON.parse(fs.readFileSync(path.join(process.env.L12_CAST_GAMES,name),'utf8'))
    const result=await page.evaluate(async frames=>{
      const {action,health,position,sceneCall,rankingCall}=await import('/src/l12/game/directorCommentary.ts')
      const {safeDirectorView}=await import('/src/l12/game/useDirectorReplay.ts')
      const events=new Set()
      let before, cursor=0, hits=0, attacks=0, comments=0
      for(const {state} of frames) {
        const g=safeDirectorView(state)
        const hp=g.players.map(p=>p.master.hp)
        if(before) {
          const line=health(g,before)
          if(line) {
            const i=hp.findIndex((v,i)=>v<before[i])
            if(i===-1 || hp[i]<=0 || !line.options[0].startsWith(i?'右方':'左方')) throw Error('wrong damage')
            hits++
          }
        }
        const analysis=position(g)
        if (analysis) {
          if (/左边|右边|两边|[支只]军团/.test(analysis.options.join())) throw Error('commentary terminology')
          if (/活跃|休整/.test(analysis.options.join())) throw Error('routine state count')
          comments++
        }
        for(const e of g.recentEvents||[]) {
          if(e.sequence<=cursor) continue
          cursor=e.sequence
          const line=action(e,g)
          if(!line) continue
          if(events.has(e.sequence)||/未公开|对局进行中|undefined/.test(line.options.join())) throw Error('duplicate/private')
          if(e.type==='attack') attacks++
          events.add(e.sequence)
        }
        before=hp
      }
      const end=frames.at(-1).state
      const final=sceneCall('result',end).options[0]
      const secret={...end,players:end.players.map(p=>({...p,hand:[{instanceId:'sentinel'}]})),
        recentEvents:['draw','attack','enter','private-prompt','counter-set'].map((type,i)=>({
          type,sequence:i,playerIndex:0,text:'绝密',cards:[{instanceId:'sentinel',name:'绝密',cardId:'secret'}]}))}
      const redacted=safeDirectorView(secret)
      if(redacted.recentEvents.some(e=>action(e,redacted))) throw Error('secret')
      const board=rankingCall({kind:'players',title:'天梯排位榜',rows:[{username:'绝密'}]})
      if(board.options.some(s=>s.includes('绝密'))) throw Error('rank name')
      return {final,attacks,hits,comments,events:events.size,round:end.round}
    },frames)
    const end=frames.at(-1).state
    assert.equal(end.phase,'GameOver')
    assert.ok(result.final.endsWith((end.winner?'右方':'左方')+'拿下这一局。'))
    assert.equal(result.final.includes('投降'),end.winnerReason.endsWith('投降'))
    assert.equal(result.final.includes('血量归零'),end.winnerReason.endsWith('血量降至0'))
    console.log('Shadow',name,frames.length,JSON.stringify(result))
    assert.ok(result.attacks>0 && result.comments>0 && result.hits>0)
    assert.ok(result.events>result.attacks,'should cover deployments too')
  }
}

// Exercise the actual GamePage, popup, delay and safety controls. An optional
// paired local service uses the same requests and checks as the PCM fixture.
export async function verifyCommentary(page, origin, out) {
  const token=process.env.L12_CAST_CODE
  const requests=[]
  const url='http://127.0.0.1:18762/'
  let offline=false
  const mock=async route=>{
    if(offline) return route.abort()
    const req=route.request()
    const headers={'Access-Control-Allow-Origin':origin,'Access-Control-Allow-Headers':'X-L12-Code, Content-Type',
      'Access-Control-Allow-Methods':'POST','Access-Control-Allow-Private-Network':'true'}
    if(req.method()==='OPTIONS') return route.fulfill({status:204,headers})
    if(req.url().endsWith('/ready')) return route.fulfill({status:204,headers})
    return route.fulfill({status:200,headers,body:Buffer.alloc(48000,12)})
  }
  await page.route(url+'**',r=>{
    if(r.request().url().endsWith('/speak') && r.request().method()==='POST')
      requests.push(r.request().postDataJSON())
    return token?r.continue():mock(r)
  })
  await page.addInitScript(()=>{
    const sources=window.voiceSources=new Set()
    const original=AudioBufferSourceNode.prototype.start
    AudioBufferSourceNode.prototype.start=function(...args){
      if(this.buffer?.sampleRate===24000){
        sources.add(this)
        this.addEventListener('ended',()=>sources.delete(this))
        window.voiceSamples=(window.voiceSamples||0)+this.buffer.length
      }
      return original.apply(this,args)
    }
  })
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
  await page.waitForSelector('#desk')
  const popup=page.waitForEvent('popup')
  await page.keyboard.press('c')
  const desk=await popup
  await desk.setViewportSize({width:1000,height:700})
  await desk.locator('.mixer-open').click()
  const mode=label=>desk.getByRole('button',{name:label,exact:true})
  const speak=async()=>page.waitForFunction(()=>voiceSources.size>0)
  const silent=async()=>page.waitForFunction(()=>voiceSources.size===0)
  const cue=k=>page.evaluate(k=>fixture.cue(k),k)
  const paired=async()=>{
    await desk.getByLabel('本机配对码').fill(token||'0123456789ab')
    await mode('连接').click()
    await desk.waitForFunction(()=>!document.querySelector('.cast-modes button:last-child').disabled)
  }
  const preview=desk.locator('.cast-controls p')
  await mode('静默预览').click()
  await cue('instant')
  await preview.waitFor()
  assert.match(await preview.innerText(),/攻/)
  assert.equal(requests.length,0)
  await paired()
  await mode('播出').click()
  assert.ok(await desk.locator('.director-mixer').evaluate(d=>d.scrollWidth<=d.clientWidth+1))
  await desk.screenshot({path:path.join(out,'mixer.jpg'),quality:90})
  await cue('skip')
  await page.waitForTimeout(450)
  assert.equal(requests.length,0,'private faces and past events must stay silent')
  await cue('damage')
  await speak()
  assert.match(requests.at(-1)[0],/三点血量/)
  assert.ok(await page.evaluate(()=>voiceSources.size>0))
  await desk.keyboard.press('F8')
  await page.waitForSelector('.emergency')
  await silent()
  await cue('instant')
  await page.waitForTimeout(550)
  assert.equal(requests.length,1)
  await mode('完成').click()
  await desk.locator('.panic').click()
  await page.waitForSelector('#desk')
  await cue('instant')
  await speak()
  await desk.locator('header select').first().selectOption('5')
  await silent()
  await desk.locator('.mixer-open').click()
  await mode('静默预览').click()
  await page.waitForSelector('#desk',{timeout:8000})
  await cue('damage')
  await page.waitForTimeout(800)
  assert.doesNotMatch(await desk.locator('.cast-controls').innerText(),/两点血量|二点血量/)
  await preview.filter({hasText:/二点血量|两点血量/}).waitFor({timeout:8000})
  await mode('完成').click()
  await desk.locator('header select').first().selectOption('0')
  await page.waitForSelector('#desk')
  await desk.locator('.mixer-open').click()
  await mode('播出').click()
  const file=process.env.L12_FIXTURES
  if(file){
    const {frames}=JSON.parse(fs.readFileSync(file,'utf8'))
    const apply=i=>page.evaluate(state=>{fixture.l12State.game=state},frames[i].state)
    await apply(0)
    await page.waitForTimeout(550)
    if(!await desk.locator('.director-mixer').isVisible()) await desk.locator('.mixer-open').click()
    const start=requests.length
    await speak()
    assert.equal(requests.at(-1).length,2,'idle analysis offers two vetted variants')
    await page.waitForTimeout(450)
    await apply(1)
    await preview.filter({hasText:'宫廷魔术师'}).waitFor({state:'attached'})
    await speak()
    for(const [i,ms] of [[2,400],[3,1800],[4,2600],[5,1900],[6,250],[7,2300],[8,1950],[9,280],[10,3000],[11,2200]]){
      await apply(i)
      await page.waitForTimeout(ms)
    }
    const lines=requests.slice(start).flat().join(' ')
    for(const match of [/李靖/,/挡住/,/黑胡子/,/八点血量/,/投降/]) assert.match(lines,match)
    assert.doesNotMatch(lines,/未公开|血量归零|选择休整|左边|右边|两边|[支只]军团/)
    await silent()
    console.log('Presentation calls',JSON.stringify(requests.slice(start)))
  }
  if(!token) {
    await checkNarrator(page)
    await checkClashes(page)
    await shadowGames(page)
    await page.evaluate(()=>{
      fixture.l12State.game={...fixture.g,matchId:'new-local-table',recentEvents:[]}
    })
    await page.waitForSelector('#desk')
    if(!await desk.locator('.director-mixer').isVisible()) await desk.locator('.mixer-open').click()
    offline=true
    await page.evaluate(()=>{
      const game=fixture.l12State.game
      game.players[0].master.hp--
      game.revision++
    })
    await desk.getByText('语音中断',{exact:false}).waitFor()
    assert.equal(await mode('关闭').getAttribute('aria-pressed'),'true')
    assert.equal(await page.locator('#desk').count(),1)
    console.log('Voice loss leaves program on screen')
  }
  await mode('关闭').click()
  await silent()
  assert.ok(!await page.evaluate(t=>JSON.stringify(localStorage).includes(t),token||'0123456789ab'))
  assert.ok(await page.evaluate(()=>voiceSamples>0))
  console.log('Director commentary passed',token?'local':'fixture',requests.length)
}
