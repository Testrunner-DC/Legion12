import assert from 'node:assert/strict'
import path from 'node:path'

// Run on a fresh page, with the same local relay mock and guarded output directory.
export async function verifyRecovery(page,origin,out) {
  await page.route('https://player.bilibili.com/**',r=>r.fulfill({contentType:'text/html',body:'<html></html>'}))
  await page.clock.install()
  const jump=ms=>page.clock.fastForward(ms)
  const go=type=>page.goto(origin+'/director-test?spectator=1&morale=6&active=3&relay='+type)
  const totals=()=>page.evaluate(()=>[window.fixture.joins,window.fixture.left])
  const hidden=async()=>{
    assert.equal(await page.locator('#desk,.slate,.replay').count(),0)
    assert.doesNotMatch(await page.locator('body').innerText(),/接入超时|正在重试|重新选桌|内部消息/)
  }
  await go('event')
  await page.waitForSelector('.table-card.selected')
  await page.keyboard.press('f')
  await page.waitForSelector('.screen.clean')
  await page.evaluate(()=>{
    const f=window.fixture
    f.hold=true
    Object.assign(f.schedule.rounds[0].matches[0],{status:'running',canSpectate:true})
    f.update()
  })
  await page.waitForFunction(()=>window.fixture.joins===1)
  await jump(15000)
  assert.deepEqual(await totals(),[1,1])
  await hidden()
  // A stale observer envelope after a timed-out request must be drained before retry.
  await page.evaluate(()=>{
    const {g,l12State}=window.fixture
    const seat={roomCode:g.roomCode,tournamentId:'invite',tournamentMatchId:'m1'}
    Object.assign(l12State,{room:{...seat,started:true,yourPlayerIndex:null},game:{...g,...seat},
      director:true,spectating:true,notice:'内部消息'})
  })
  assert.deepEqual(await totals(),[1,2])
  await hidden()
  await page.screenshot({path:path.join(out,'recovery.jpg'),quality:90})
  await page.evaluate(()=>window.fixture.hold=false)
  await jump(5000)
  await page.waitForSelector('#desk')
  await page.evaluate(()=>{window.fixture.l12State.game.tournamentMatchId='m2'})
  await hidden()
  assert.deepEqual(await totals(),[2,3])
  await jump(5000)
  await page.waitForSelector('#desk')
  await page.evaluate(()=>{window.fixture.l12State.status='offline'})
  await page.waitForSelector('.standby')
  await hidden()
  await page.evaluate(()=>Object.assign(window.fixture.l12State,
    {room:null,game:null,director:false,spectating:false,status:'online'}))
  await page.waitForSelector('#desk')
  assert.deepEqual(await totals(),[4,3])
  await page.evaluate(()=>{window.fixture.l12State.room.roomCode='OTHER'})
  await hidden()
  await jump(5000)
  await page.waitForSelector('#desk')
  await page.evaluate(()=>{
    const f=window.fixture
    f.schedule.organizerAccountId='replacement'
    f.update()
  })
  await page.waitForSelector('#desk',{state:'detached'})
  assert.equal(await page.evaluate(()=>window.fixture.mode.directorTournament.value),null)
  await go('ranked')
  await page.waitForSelector('.director-rankings')
  await page.keyboard.press('f')
  await page.evaluate(()=>window.fixture.ticket='best')
  await jump(5000)
  await page.waitForSelector('#desk')
  // roomClosed has already detached us. Never let a fresh ticket replay the same match.
  await page.evaluate(()=>Object.assign(window.fixture.l12State,
    {room:null,game:null,director:false,spectating:false}))
  await hidden()
  // The first follow-up happens immediately after detachment, before the next poll.
  await page.waitForFunction(()=>window.fixture.joins===2 && window.fixture.left===1)
  await hidden()
  assert.deepEqual(await totals(),[2,1])
  await page.evaluate(()=>window.fixture.g.matchId='ranked-2')
  await jump(5000)
  await page.waitForSelector('#desk')
  await page.evaluate(()=>window.fixture.l12State.game.matchId='other')
  await hidden()
  await page.evaluate(()=>window.fixture.platformState.account.role='player')
  await page.waitForSelector('.holding',{state:'detached'})
  await page.evaluate(()=>window.fixture.platformState.account.role='admin')
  await jump(60000)
  assert.equal(await page.locator('.holding,#desk').count(),0)
  assert.equal(await page.evaluate(()=>window.fixture.mode.directorRanked.value),false)
  console.log('Director: timeout, late replies, wrong table/room, reconnect, closure, duplicate ranked game and permissions passed')
}
