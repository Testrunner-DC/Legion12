import assert from 'node:assert/strict'
import path from 'node:path'

// Dedicated local relay page, mocked room transport. Advance browser time at each cut.
export async function verifyRounds(page,origin,out) {
  await page.route('https://player.bilibili.com/**',r=>r.fulfill({contentType:'text/html',body:'<html></html>'}))
  await page.clock.install()
  const jump=ms=>page.clock.fastForward(ms)
  const totals=()=>page.evaluate(()=>[window.fixture.joins,window.fixture.left])
  for(const [seconds,revoke] of [[0,false],[5,false],[30,false],[60,false],[60,true]]) {
    await page.goto(origin+'/director-test?spectator=1&morale=6&active=3&relay=event')
    await page.waitForSelector('.table-card.selected')
    await page.evaluate(()=>{
      const f=window.fixture
      f.g.directorTable.round=1
      Object.assign(f.schedule.rounds[0].matches[0],{status:'running',canSpectate:true})
      f.update()
    })
    await page.waitForSelector('#desk')
    const popup=page.waitForEvent('popup')
    await page.keyboard.press('c')
    const studio=await popup
    try {
      await studio.waitForSelector('.seat')
      if(seconds) {
        await studio.locator('header select').selectOption(String(seconds))
        await page.waitForSelector('#desk',{state:'detached'})
        await jump(seconds*1000+200)
        await page.waitForSelector('#desk')
      }
      const queue=studio.getByLabel('预选下一桌',{exact:true})
      await queue.selectOption('m2')
      assert.deepEqual(await totals(),[1,0])
      await page.evaluate(()=>{
        const f=window.fixture
        Object.assign(f.l12State.game,{phase:'GameOver',winner:0,winnerReason:'主宰血量归零',battleDurationSeconds:755,
          battleReport:[{round:1,sides:[{played:3,masterDamage:2,legionDamage:5000},{played:2,masterDamage:1,legionDamage:3000}]}]})
        f.l12State.game.revision++
        f.schedule.rounds[0].matches[0].status='completed'
        f.update()
      })
      await jump(600)
      await page.evaluate(()=>{
        const f=window.fixture
        f.schedule.rounds[0].status='completed'
        f.schedule.rounds.push({status:'running',id:'r2',number:2,matches:[1,2].map(table=>({
          table,id:'next'+table,playerAAccountId:'a'+table,playerBAccountId:'b'+table,
          playerAName:'甲',playerBName:'乙',status:'running',canSpectate:true}))})
        f.update()
      })
      await queue.locator('[value="next2"]').waitFor({state:'attached'})
      assert.equal(await queue.inputValue(),'')
      await queue.selectOption('next2')
      assert.equal(await studio.locator('.next-seat').count(),2)
      assert.ok(await studio.locator('.next-seat').evaluateAll(seats=>seats.every(el=>el.scrollWidth<=el.clientWidth+1 && /0胜 0负/.test(el.innerText))))
      if(seconds===5) {
        await studio.waitForTimeout(190)
        await studio.screenshot({path:path.join(out,'next-table.jpg'),quality:90})
      }
      assert.deepEqual(await totals(),[1,0])
      assert.equal(await page.locator('.table-card,.report,.bracket').count(),0)
      if(revoke) {
        await page.evaluate(()=>{window.fixture.schedule.organizerAccountId='replacement';window.fixture.update()})
        await page.waitForSelector('#desk',{state:'detached'})
        await jump(77000)
        assert.equal(await page.locator('#desk,.slate,.table-card').count(),0)
        assert.deepEqual(await totals(),[1,1])
        continue
      }
      if(seconds) {
        assert.equal(await page.locator('.slate').count(),0)
        await jump(seconds*1000)
      }
      await jump(3400)
      await page.waitForSelector('.slate .metrics')
      assert.match(await page.locator('.slate').innerText(),/第 1 轮/)
      if(seconds===5) {
        await page.waitForTimeout(930)
        await page.screenshot({path:path.join(out,'round-tail.jpg'),quality:92})
      }
      if(seconds===30) {
        // Stale pick, same table id but new opponent at final readback.
        await page.evaluate(()=>{const f=window.fixture;f.schedule.rounds[1].matches[1].playerBAccountId='changed';f.schedule.version++})
      }
      await jump(10500)
      if(seconds===30) {
        await page.waitForSelector('.table-card')
        assert.deepEqual(await totals(),[1,1])
        assert.equal(await page.evaluate(()=>window.fixture.mode.directorTarget.value),'')
      } else {
        await page.waitForFunction(()=>window.fixture.l12State.game?.tournamentMatchId==='next2')
        assert.deepEqual(await totals(),[2,1])
      }
    } finally { if(!studio.isClosed()) await studio.close() }
  }
  // Two iframe failures must leave a usable brand screen, then retry without operator input.
  await page.goto(origin+'/director-test?spectator=1&morale=6&active=3&relay=event')
  await page.waitForSelector('.table-card.selected')
  await page.getByText('场间视频',{exact:true}).click()
  const embed='.intermission[data-status="embedded"] iframe'
  await page.waitForSelector(embed)
  await page.keyboard.press('f')
  await page.keyboard.press('F8')
  await page.waitForSelector('.emergency .standby')
  assert.equal(await page.locator('iframe,video,.break-controls').count(),0)
  await page.keyboard.press('Shift+F8')
  for(let i=0;i<2;i++){
    await page.waitForSelector(embed)
    await page.evaluate(()=>window.dispatchEvent(new Event('offline')))
    await page.waitForSelector('.intermission[data-status="unavailable"]')
    assert.equal(await page.locator('iframe,.intermission button').count(),0)
    await jump(8300)
  }
  await page.waitForSelector('.video-wait')
  await jump(31000)
  await page.waitForSelector(embed)
  assert.equal(await page.locator('.break-controls').count(),0)
  console.log('Director: embedded emergency cut, failed playlist fallback and automatic retry passed')
  console.log('Director: delayed end vs round change, queued table, changed pairing and immediate revocation passed')
}
