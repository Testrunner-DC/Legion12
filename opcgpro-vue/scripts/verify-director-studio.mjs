import { verifyOrbs } from './verify-director-orbs.mjs'
import { verifyTransfers } from './verify-director-transfers.mjs'
import assert from 'node:assert/strict'
import path from 'node:path'

export async function verifyStudio(page,out) {
  const popup=page.waitForEvent('popup')
  await page.locator('.studio-open').click()
  const desk=await popup
  assert.equal(new URL(desk.url()).pathname,'/director-studio.html')
  desk.setDefaultTimeout(9000)
  await desk.setViewportSize({width:1200,height:780})
  await desk.waitForSelector('.studio .seat')
  assert.equal(await page.locator('.tools').count(),0)
  await desk.keyboard.press('1')
  await desk.waitForSelector('.take:disabled')
  await desk.waitForFunction(()=>document.querySelector('.view img')?.naturalWidth>0 && [...document.images].every(i=>i.naturalWidth>0))
  await desk.evaluate(()=>Promise.all([...document.images].map(img=>img.decode())))
  await desk.waitForTimeout(250)
  assert.equal(await page.locator('.hand-panel,.spot').count(),0)
  await desk.screenshot({path:path.join(out,'console.jpg'),quality:92})
  await desk.locator('.broadcast').first().click()
  await page.waitForSelector('.hand-panel')
  await desk.keyboard.press('Escape')
  await page.waitForSelector('.hand-panel',{state:'detached'})
  await desk.locator('.lookup-open').click()
  await desk.waitForSelector('.card-lookup section button')
  await desk.waitForTimeout(300)
  await desk.screenshot({path:path.join(out,'search.jpg'),quality:92})
  await desk.getByLabel('卡名或编号').fill('S01-0109')
  await desk.locator('.card-lookup section button').first().click()
  await desk.waitForSelector('.faces')
  await page.evaluate(()=>window.fixture.g.revision++)
  assert.equal(await page.locator('.spot').count(),0)
  await desk.locator('.take').click()
  await page.waitForSelector('.spot')
  await page.evaluate(()=>window.fixture.cue('counter'))
  await page.waitForTimeout(450)
  assert.equal(await page.locator('.spot').count(),1)
  await desk.screenshot({path:path.join(out,'lookup.jpg'),quality:92})
  await desk.keyboard.press('Escape')
  await page.waitForSelector('.spot',{state:'detached'})
  await desk.keyboard.press('q')
  await desk.locator('.take').click()
  await page.waitForSelector('.spot')
  assert.equal(await page.locator('.spot p').count(),0)
  await desk.keyboard.press('Escape')
  await page.waitForSelector('.spot',{state:'detached'})
  const click = text=>desk.getByRole('button',{name:text,exact:true}).click()
  await page.evaluate(()=>{
    const {g,directorTournament}=window.fixture
    g.tournamentId='intro-test'
    g.tournamentMatchId='match'
    directorTournament.value={id:g.tournamentId,visibility:'public',registrationVisibility:'public',rounds:[
      {number:2,matches:[],standings:[
        {accountId:'a',rank:1,wins:2,losses:0},{accountId:'b',rank:4,wins:1,losses:1}]},
      {number:3,matches:[{id:'match',status:'running',playerAName:'长河',playerAAccountId:'b',playerBName:'北辰',playerBAccountId:'a'}]}
    ]}
  })
  await click('即将开赛')
  await page.waitForSelector('.slate h1')
  await page.evaluate(()=>window.fixture.cue('counter'))
  assert.equal(await page.locator('#desk,.zone-card-movement,.attack-connection-layer').count(),0)
  assert.equal(await page.locator('.slate h1').innerText(),'即将开赛')
  assert.equal(await page.locator('.slate header').count(),0)
  assert.equal(await page.locator('.slate .competition').innerText(),'十二军团邀请赛')
  assert.match(await page.locator('.slate .round').innerText(),/第 3 轮/)
  assert.match(await page.locator('.slate article').first().innerText(),/第1名.*2胜 0负/)
  assert.match(await page.locator('.slate article').last().innerText(),/第4名.*1胜 1负/)
  await page.waitForTimeout(650)
  await page.screenshot({path:path.join(out,'intro.jpg'),quality:92})
  await click('返回现场')
  await page.waitForSelector('.slate',{state:'detached'})
  await page.evaluate(()=>{
    const {g,directorTournament}=window.fixture
    directorTournament.value=null
    delete g.tournamentId
    delete g.tournamentMatchId
  })
  await page.evaluate(()=>{
    const {g}=window.fixture
    const a=g.players[0].field[0][0], b=g.players[1].field[0][0]
    g.pendingDefense={combatId:'one',attackerPlayer:0,attackerInstanceId:a.instanceId,
      target:{type:'legion',instanceId:b.instanceId},stage:'DefenseChoice',attackValue:0}
    g.recentEvents.push({type:'attack',sequence:++g.revision,playerIndex:0,text:'进攻',cards:[a,b],
      playerCombat:{combatId:'one',eventKind:'attack',attackerInstanceId:a.instanceId,targetInstanceId:b.instanceId}})
  })
  await page.locator('.log').getByText(/→/).waitFor()
  await page.evaluate(()=>{
    const {g,cue}=window.fixture
    cue('counter')
    g.players[1].field[0][0].troops+=3000
  })
  await page.locator('.log').getByText('响应').waitFor()
  await page.waitForTimeout(380)
  await page.screenshot({path:path.join(out,'response.jpg'),quality:92})
  await page.locator('.log').getByText('兵力').waitFor()
  await page.waitForTimeout(390)
  assert.match(await page.locator('.log').innerText(),/3000.*→.*6000/)
  await page.evaluate(()=>{
    const {g}=window.fixture
    const a=g.players[0].field[0][0],b=g.players[1].field[0][0]
    g.pendingDefense=null
    g.recentEvents.push({type:'combat',sequence:++g.revision,playerIndex:0,text:'交战',cards:[a,b],
      playerCombat:{combatId:'one',eventKind:'combat',outcomeCode:'not-defeated',attackerInstanceId:a.instanceId,targetInstanceId:b.instanceId}})
  })
  await page.locator('.log').getByText(/未击破/).waitFor()
  await desk.keyboard.press('r')
  await desk.locator('.take').click()
  await page.waitForSelector('.spot.pair')
  await page.evaluate(()=>window.fixture.cue('counter'))
  await page.waitForTimeout(500)
  assert.ok(await page.locator('.spot.pair>div').evaluate(el=>el.scrollWidth<=el.clientWidth+1 && el.scrollHeight<=el.clientHeight+1 && el.innerText==='VS'))
  await page.screenshot({path:path.join(out,'manual-vs.jpg'),quality:92})
  await desk.keyboard.press('Escape')
  await page.waitForSelector('.spot',{state:'detached'})
  await click('标记前 10 秒')
  await click('战斗回放')
  await page.waitForSelector('.replay')
  await page.waitForTimeout(960)
  assert.equal(await page.locator('.hand-panel').count(),0)
  await page.screenshot({path:path.join(out,'replay.jpg'),quality:92})
  await page.evaluate(()=>{const g=window.fixture.g;g.players[1].field[0][0].troops-=3000;g.revision++})
  await click('返回现场')
  await page.waitForSelector('.replay',{state:'detached'})
  await click('播放标记')
  await page.waitForSelector('.replay')
  await desk.keyboard.press('Escape')
  await page.waitForSelector('.replay',{state:'detached'})
  await desk.locator('header select').selectOption('5')
  await page.waitForSelector('.standby')
  await page.evaluate(()=>window.fixture.g.revision++)
  await page.waitForTimeout(3100)
  assert.equal(await page.locator('#desk').count(),0)
  await page.waitForSelector('#desk')
  await desk.locator('header select').selectOption('0')
  await desk.close()
  await page.waitForTimeout(650)
  assert.equal(await page.locator('.tools').count(),0)
  await page.keyboard.press('f')
  await page.waitForSelector('#desk .tools')
  await page.evaluate(()=>{
    const {g}=window.fixture
    const c=g.players[0].field[0][0]
    g.recentEvents.push({sequence:++g.revision,type:'effect-result',playerIndex:0,cards:[c],
      text:'很长的规则说明'.repeat(45),effectResultStatus:'resolved',
      playerLogSemantic:{sourceInstanceId:c.instanceId,outcomeLabel:'抽取 1 张牌'}})
  })
  await page.locator('.log').getByText(/抽取 1 张牌/).waitFor()
  assert.doesNotMatch(await page.locator('.log').innerText(),/很长/)
  await page.evaluate(()=>window.fixture.g.recentEvents=[])
  console.log('Director: isolated preview, explicit take, 5s delay, popup close and unlock passed')
}

// Keep the production relay host, schedule reader, Vue components and delayed output.
// Replace only room transport and the external player in this local browser harness.
export const relayMock={
  name:'director-test-relay',enforce:'pre',
  resolveId(id,from) {
    if(id==='../net' && /\/(DirectorRun\.vue|directorRanked\.ts)$/.test(from||''))return '\0relay-net'
  },
  load(id) {
    if(id!=='\0relay-net')return
    return `
      import {l12State} from '/src/l12/net.ts'
      export { l12State }
      export const connect=async()=>{}
      export function leaveRoom(){
        Object.assign(l12State,{spectating:false,director:false,game:null,room:null})
        window.fixture.left++
      }
      export async function listSpectatableRooms(mode,page){
        if(mode!=='rankedDirector'||page!==1)throw Error('unexpected directory')
        return {rows:window.fixture.ticket?[{mode:'ranked',ticket:window.fixture.ticket,players:window.fixture.g.players.map(p=>({name:p.name,masterId:p.master.masterId}))}]:[]}
      }
      function join(director,tournamentId,tournamentMatchId){
        window.fixture.joins++
        if(window.fixture.hold)return
        const roomCode=window.fixture.g.roomCode || 'QA001'
        const room={roomCode,tournamentId,tournamentMatchId,started:true,yourPlayerIndex:null,options:{matchModeId:tournamentId?'tournament':'ranked',spectating:'public'}}
        Object.assign(l12State,{spectating:true,director,room,game:{...window.fixture.g,roomCode,phase:'Main',tournamentId,tournamentMatchId}})
      }
      export function spectatePublicRoom(ticket,director){if(ticket==='best')join(director)}
      export function spectateTournamentMatch(id,match,director){join(director,id,match)}
    `
  },
}
export const relayEntry=`
import Relay from '/src/l12/game/DirectorRun.vue'
import * as mode from '/src/l12/game/directorMode.ts'
import { tournamentApi } from '/src/l12/platform.ts'
const relay=params.get('relay')
if(relay){
  Object.assign(l12State,{spectating:false,director:false,game:null,room:null})
  platformState.account={id:'host',role:relay==='ranked'?'admin':'player'}
  authState.verified=true
  const matches=[1,2].map(table=>({table,id:'m'+table,status:'waiting',canSpectate:false,playerAName:'北辰',playerBName:'长河',playerAAccountId:'a',playerBAccountId:'b'}))
  const schedule={id:'invite',organizerAccountId:'host',name:'十二军团邀请赛',code:'X',status:'running',version:1,rounds:[{id:'r1',number:1,status:'running',matches}]}
  tournamentApi.getByCode=async()=>structuredClone(schedule)
  Object.assign(window.fixture,{mode,schedule,joins:0,left:0,update:()=>{schedule.version++;window.dispatchEvent(new Event('l12-resource-tournaments'))}})
  if(relay==='ranked')mode.directorRanked.value=true
  else {mode.directorTarget.value='m1';mode.directorTournament.value=structuredClone(schedule)}
}
`
export async function verifyRelay(page,origin,out) {
  await verifyOrbs(page,origin,out)
  await verifyTransfers(page,origin,out)
  await verifyTurnEffects(page,origin,out)
  await page.route('https://player.bilibili.com/**',r=>r.fulfill({contentType:'text/html',body:'<html></html>'}))
  const muted = async()=>new URL(await page.locator('.break-video iframe').getAttribute('src')).searchParams.get('muted')
  for (const type of ['ranked','event']) {
    await page.goto(origin+'/director-test?spectator=1&morale=6&active=3&relay='+type)
    if (type==='ranked') {
      await page.waitForSelector('.break-head')
      assert.match(await page.locator('.break-head').innerText(),/天梯排位/)
      assert.equal(await muted(),'0')
      await page.getByText('静音重播',{exact:true}).click()
      assert.equal(await muted(),'1')
      await page.getByText('有声重播',{exact:true}).click()
      assert.equal(await muted(),'0')
      await page.evaluate(()=>window.fixture.ticket='best')
    } else {
      await page.waitForSelector('.table-card.selected')
      assert.equal(await page.evaluate(()=>window.fixture.joins),0)
      await page.getByText('场间视频',{exact:true}).click()
      await page.waitForSelector('.break-head')
      assert.equal(await muted(),'0')
      assert.match(await page.locator('.break-head').innerText(),/第 1 轮/)
      await page.evaluate(()=>{
        const f=window.fixture
        Object.assign(f.schedule.rounds[0].matches[0],{status:'running',canSpectate:true})
        f.update()
      })
    }
    await page.waitForSelector('#desk')
    await page.evaluate(()=>{
      const f=window.fixture
      f.ticket=''
      Object.assign(f.l12State.game,{phase:'GameOver',winner:0,winnerReason:'主宰血量归零',battleDurationSeconds:755,
        battleReport:[{round:1,sides:[{played:3,masterDamage:2,legionDamage:5000},{played:2,masterDamage:1,legionDamage:3000}]},
          {round:8,sides:[{played:6,masterDamage:6,legionDamage:12000},{played:4,masterDamage:2,legionDamage:9000}]}]})
      f.schedule.rounds[0].matches[0].status='completed'
      f.update()
    })
    await page.waitForSelector('.slate .metrics')
    await page.waitForTimeout(680)
    assert.match(await page.locator('.slate').innerText(),/12:35/)
    assert.match(await page.locator('.metrics').innerText(),/17000/)
    if(type==='event')await page.screenshot({path:path.join(out,'result.jpg'),quality:92})
    await page.waitForSelector(type==='ranked'?'.director-rankings':'.table-card',{timeout:14500})
    assert.deepEqual(await page.evaluate(()=>[window.fixture.joins,window.fixture.left]),[1,1])
    if(type==='event'){
      await page.locator('[data-match-id="m2"]').click()
      await page.waitForSelector('[data-match-id="m2"].selected')
      await page.evaluate(()=>{
        const f=window.fixture
        Object.assign(f.schedule,{visibility:'public',registrationVisibility:'public'})
        f.schedule.rounds[0].standings=['北辰','长河'].map((username,i)=>({username,accountId:'p'+i,rank:i+1,wins:1-i,losses:i,draws:0}))
        f.schedule.rounds[0].matches[0].result='player-a'
        f.schedule.rounds[0].status='completed'
        f.update()
      })
      await page.waitForSelector('.report .standing')
      await page.waitForTimeout(400)
      await page.screenshot({path:path.join(out,'round.jpg'),quality:92})
      await page.evaluate(()=>{
        const f=window.fixture
        f.schedule.rounds.push({id:'elim',number:2,status:'completed',stage:'elimination',
          matches:[{table:1,id:'final',sourceMatchIds:['m1'],status:'completed',result:'player-b',playerAName:'北辰',playerBName:'长河'}]})
        f.update()
      })
      await page.waitForSelector('.bracket aside')
      assert.match(await page.locator('.bracket aside').innerText(),/北辰 胜/)
      assert.match(await page.locator('.bracket strong').innerText(),/长河 胜/)
      await page.screenshot({path:path.join(out,'bracket.jpg'),quality:92})
      await page.getByRole('button',{name:'场间视频',exact:true}).click()
      await page.waitForSelector('.break-head')
      await page.evaluate(()=>{
        const f=window.fixture
        f.schedule.rounds.push({status:'running',id:'r3',number:3,matches:[{table:1,id:'next1',playerAAccountId:'a1',playerBAccountId:'b1',
          playerAName:'甲',playerBName:'乙',status:'waiting',canSpectate:false}]})
        f.update()
      })
      await page.waitForSelector('.table-card')
      assert.equal(await page.locator('.table-card.selected').count(),0)
      await page.evaluate(()=>{
        const f=window.fixture
        const r=f.schedule.rounds.at(-1)
        r.matches=[1,2].map(table=>({table,id:'next'+table,playerAAccountId:'a'+table,playerBAccountId:'b'+table,
          playerAName:'甲',playerBName:'乙',status:'running',canSpectate:true}))
        f.schedule.rounds[1].standings=['a1','b1','a2','b2'].map((accountId,i)=>({
          accountId,roundNumber:2,wins:i<2?0:1,losses:i<2?1:0,draws:0,byes:0,rank:4-i}))
        f.update()
      })
      await page.getByText(/秒后转播第 2 桌/).waitFor()
      await page.waitForSelector('#desk',{timeout:13000})
      assert.equal(await page.evaluate(()=>window.fixture.l12State.game.tournamentMatchId),'next2')
    }
    await page.evaluate(()=>window.fixture.authState.verified=false)
    await page.waitForSelector('.holding',{state:'detached'})
    assert.equal(await page.evaluate(()=>!!(window.fixture.mode.directorRanked.value||window.fixture.mode.directorTournament.value)),false)
  }
  console.log('Director: ranked and tournament relays, table standby, result hold, new round, auth loss passed')
}

// Jump across quiet periods, keeping the real Vue lifecycle and browser timers at each boundary.
export async function verifyRelaySoak(page,origin,out) {
  await verifyPlaylist(page,origin,out)
  await page.clock.install()
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3&relay=ranked')
  await page.waitForSelector('.director-rankings')
  await page.clock.fastForward(5500)
  await page.waitForSelector('.break-head')
  const jump=ms=>page.clock.fastForward(ms)
  const totals=()=>page.evaluate(()=>[window.fixture.joins,window.fixture.left])
  for(let i=0;i<12;i++){
    await jump(300000)
    assert.equal(await page.locator('.break-video iframe').count(),1)
    await page.evaluate(i=>{
      window.fixture.g.matchId='soak-'+i
      window.fixture.g.players[0].name='测试选手 '+i
      window.fixture.ticket='best'
    },i)
    await jump(5000)
    await page.waitForSelector('#desk')
    assert.ok((await page.locator('#desk').innerText()).includes('测试选手 '+i))
    await page.evaluate(()=>{window.fixture.ticket=''})
    await jump(900000)
    if(i%3===0){
      await page.evaluate(()=>{window.fixture.l12State.status='offline'})
      await page.waitForSelector('.standby')
      assert.equal(await page.locator('#desk,.slate,.replay,.break-video').count(),0)
      await jump(15000)
      await page.evaluate(()=>{window.fixture.l12State.status='online'})
      await page.waitForSelector('#desk')
    }
    await jump(600000)
    assert.deepEqual(await totals(),[i+1,i])
    await page.evaluate(()=>Object.assign(window.fixture.l12State.game,{phase:'GameOver',winner:0}))
    await jump(2000)
    await page.waitForSelector('.slate .metrics')
    await jump(9000)
    await page.waitForSelector('.director-rankings')
    assert.equal(await page.locator('.break-video').count(),0)
    await jump(5400)
    await page.waitForSelector('.break-head')
    await jump(1000)
    assert.deepEqual(await totals(),[i+1,i+1])
    await page.waitForSelector('#desk,.slate,.replay',{state:'detached'})
  }
  // Single-item playlists must create a new iframe on every cycle.
  await page.evaluate(()=>localStorage.setItem('l12.director.videos.v1.host',JSON.stringify([
    {link:'BV1g8kpzgEY3',title:'单片循环',tag:'教学片',duration:'00:03'}
  ])))
  await page.reload()
  await page.waitForSelector('.director-rankings')
  await jump(5500)
  await page.waitForSelector('.intermission[data-status=embedded]')
  const first=await page.locator('.break-video iframe').elementHandle()
  await jump(3500)
  await page.waitForSelector('.intermission[data-status=embedded]')
  assert.ok(await first.evaluate(el=>!el.isConnected))
  await page.evaluate(()=>{window.fixture.ticket='best';window.fixture.g.matchId='early'})
  await jump(4600)
  await page.waitForSelector('#desk')
  await page.evaluate(()=>{
    const f=window.fixture
    f.g.matchId='next-early'
    window.gaps=[]
    new MutationObserver(()=>{ if(document.querySelector('.director-rankings,.break-video'))window.gaps.push('interstitial') })
      .observe(document.body,{childList:true,subtree:true})
    Object.assign(f.l12State.game,{phase:'GameOver',winner:1})
  })
  await jump(9700)
  await page.waitForFunction(()=>window.fixture.l12State.game?.matchId==='next-early' && document.querySelector('#desk'))
  assert.deepEqual(await page.evaluate(()=>window.gaps),[])
  assert.deepEqual(await totals(),[2,1])
  await page.evaluate(()=>window.fixture.authState.verified=false)
  await jump(60000)
  assert.equal(await page.locator('.holding,.break-video,#desk').count(),0)
  assert.deepEqual(await totals(),[2,2])
  console.log('Director: accelerated 6h relay boundaries, 12 joins and exits, 4 disconnects and no stale results passed')
}

async function verifyPlaylist(page,origin,out){
  const url=origin+'/director-test?spectator=1&morale=6&active=3&relay=ranked'
  await page.goto(url)
  await page.waitForSelector('.break-head')
  const popup=page.waitForEvent('popup')
  await page.keyboard.press('c')
  const desk=await popup
  const open=()=>desk.locator('.playlist-open').click()
  const button=name=>desk.getByRole('button',{name,exact:true}).click()
  const src=()=>page.locator('.break-video iframe').getAttribute('src')
  const removeAll=async()=>{
    while(await desk.locator('.plist-row').count())
      await desk.getByRole('button',{name:'移除',exact:true}).first().click()
  }
  await desk.setViewportSize({width:1100,height:750})
  await open()
  assert.equal(await page.locator('.playlist,.playlist-open').count(),0)
  await button('＋ 添加链接')
  const row=desk.locator('.plist-row').last()
  await row.getByLabel('视频链接').fill('https://example.org/watch')
  await button('保存片单')
  await desk.locator('.playlist [role=alert]').waitFor()
  await row.getByLabel('视频链接').fill('https://www.bilibili.com/video/BV1pdsB61Eap/?p=2&spm_id_from=123')
  await row.getByLabel('播出标题').fill('第二分集')
  await row.getByLabel('B 站片长').fill('03:10')
  await row.getByRole('button',{name:'下一条'}).click()
  await row.getByRole('button',{name:'上移'}).click()
  assert.equal(await desk.locator('.playlist-status span').last().innerText(),'第二分集')
  await desk.screenshot({path:path.join(out,'playlist.jpg'),quality:94})
  const before=await page.locator('.break-video iframe').elementHandle()
  await button('保存片单')
  await desk.locator('.playlist').waitFor({state:'hidden'})
  assert.ok(await before.evaluate(el=>el===document.querySelector('.break-video iframe')))
  await button('切至下一条')
  await page.locator('.break-title').getByText('第二分集').waitFor()
  assert.match(await src(),/BV1pdsB61Eap&p=2&autoplay=1.*muted=0/)
  assert.ok(!(await src()).includes('spm'))
  await open()
  await removeAll()
  await button('＋ 添加链接')
  await row.getByLabel('视频链接').fill('https://www.bilibili.com/video/BV1g8kpzgEY3/?p=3')
  await button('保存片单')
  await desk.getByRole('alert').filter({hasText:/片长/}).waitFor()
  await row.getByLabel('视频链接').fill('BV1g8kpzgEY3')
  await row.getByLabel('播出标题').fill('自定义教学')
  await button('保存片单')
  await button('切至下一条')
  await page.getByText('自定义教学',{exact:true}).waitFor()
  await desk.getByRole('status').filter({hasText:/按片长切换/}).waitFor()
  await desk.close()
  await page.goto(url)
  await page.getByText('自定义教学',{exact:true}).waitFor()
  const again=page.waitForEvent('popup')
  await page.keyboard.press('c')
  const reopened=await again
  await reopened.locator('.playlist-open').click()
  await reopened.getByRole('button',{name:'移除',exact:true}).click()
  await reopened.getByRole('button',{name:'保存片单',exact:true}).click()
  await reopened.getByRole('button',{name:'结束播放',exact:true}).click()
  await page.waitForSelector('.director-rankings')
  await reopened.locator('.playlist-open').click()
  await reopened.getByRole('button',{name:'恢复默认'}).click()
  await reopened.getByRole('button',{name:'保存片单'}).click()
  await page.waitForSelector('.break-video iframe')
  await reopened.close()
  console.log('Director: private playlist add, invalid link, reorder, cue, no on-air reload, Bilibili part, persistence, empty and reset passed')
}
async function verifyTurnEffects(page,origin,out){
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3')
  await page.waitForSelector('#desk')
  await page.evaluate(()=>{
    const {g,sample}=window.fixture
    const [left,right]=g.players
    left.faction='otherworld'
    left.master.masterName='亚瑟王'
    left.master.statusIcons=['shield']
    left.temporaryMorale=2
    left.specialZones={runes:2,trials:[{trialProgress:4,trialCompleted:false,hidden:true}],trialLevel:4,godPower:[]}
    right.specialZones={runes:0,canopicTrack:['0216','0217','0218','0219','0220'].map((id,i)=>({...sample(id),completed:i<3})),trials:[],godPower:[]}
    g.revision++
  })
  await page.waitForSelector('.director-runes')
  await page.waitForTimeout(1100)
  assert.equal(await page.locator('.director-runes .lit').count(),2)
  assert.equal(await page.locator('.director-canopic .lit').count(),3)
  assert.equal(await page.locator('.director-temp').innerText(),'+2')
  const check=async side=>{
    const dims=await page.evaluate(side=>{
      const glow=document.querySelector('.turn-field.active')
      const mat=document.querySelector('.l12-player-mat.side-'+side)
      return [getComputedStyle(glow).opacity,glow.getBoundingClientRect().x,mat.getBoundingClientRect().x]
    },side)
    assert.equal(dims[0],'0.4')
    assert.ok(Math.abs(dims[1]-dims[2])<2)
  }
  await check('my')
  await page.screenshot({path:path.join(out,'turn-40-left.jpg'),quality:94})
  await page.evaluate(()=>{
    const {g}=window.fixture
    g.activePlayer=1
    const p=g.players[0]
    p.specialZones=undefined
    p.faction='olympus'
    p.morale.forEach((m,i)=>{m.isGodPower=i<3;m.tapped=i>=2})
    g.revision++
  })
  await page.waitForTimeout(1100)
  await check('opponent')
  assert.match(await page.locator('.director-divine').innerText(),/2\s*\/3/)
  await page.screenshot({path:path.join(out,'turn-40-right.jpg'),quality:94})
  console.log('Director: 40% turn effect on both sides, three runes, five relic markers and god power passed')
}
