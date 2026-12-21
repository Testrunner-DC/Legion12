import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'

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
            if(i===-1 || hp[i]<=0 || !line.options[0].startsWith(i?'右边':'左边')) throw Error('wrong damage')
            hits++
          }
        }
        if(position(g)) comments++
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
    assert.ok(result.final.endsWith((end.winner?'右边':'左边')+'拿下这一局。'))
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
    assert.doesNotMatch(lines,/未公开|血量归零|选择休整/)
    await silent()
    console.log('Presentation calls',JSON.stringify(requests.slice(start)))
  }
  if(!token) {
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
