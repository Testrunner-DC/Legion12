import assert from 'node:assert/strict'

// Isolate real preparation with no fabricated course progress or game state.
export async function playPreparation({page, viewport, report, waitState, observe, tap, pause, guide, inspectGuide, readScene, choosePromptCard, capture}) {
  await page.evaluate(async()=>{if(!(await import('/src/l12/net.ts')).createTutorial('preparation'))throw Error('preparation not sent')})
  await waitState(s=>s.tutorial?.lessonId==='preparation'&&!s.pending,'direct preparation')
  let first=true
  const readings=[]
  for(let n=0;n<12;n++){
    const state=await waitState(s=>!s.pending,'current')
    if(state.phase==='Mulligan')break
    const p=state.prompts.find(p=>p.playerIndex===0)
    if(!p){await pause(250);continue}
    await readScene(viewport,'preparation-'+p.kind,readings)
    const control=page.locator('[data-tutorial-action="confirm-prompt"]').filter({visible:true}).first()
    if(p.kind==='initiative'){
      const text=await guide().innerText()
      assert.match(text,/立即提交/)
      const result=await choosePromptCard(p.promptId,viewport.width===667?'second':'first','initiative')
      assert(!result.confirmTouch)
      report.initiative={text,confirm:false,choice:viewport.width===667?'second':'first'}
    }else if(p.kind==='disaster-reveal'){
      await tap(control,'reveal')
    }else{
      const choices=page.locator('.l12-prompt-overlay:not(.minimized) [data-tutorial-choice]').filter({visible:true})
      const firstCard=choices.first(),lastCard=choices.last()
      if(first){
        first=false
        const minimize=page.getByRole('button',{name:'最小化教学说明'})
        await tap(minimize,'minimize tutorial')
        const restore=page.getByRole('button',{name:'展开教学说明'})
        await page.waitForFunction(()=>document.activeElement?.getAttribute('aria-label')==='展开教学说明')
        // On rotated touch screens the restore button replaces the full guide.
        // Wait for a stable hit target and use its centre.
        if(viewport.width<1000)await restore.tap()
        else await tap(restore,'restore tutorial')
        await guide().waitFor()
        assert.equal(await page.evaluate(()=>document.activeElement?.getAttribute('aria-label')),'最小化教学说明')
        const more=page.locator('.preparation-detail:visible')
        if(await more.count()){
          await tap(more,'show details')
          await capture('detail')
          await tap(more,'show goal')
        }
        if(viewport.width===844||viewport.width===390){
          await page.setViewportSize({width:viewport.height,height:viewport.width});await pause(600)
          await inspectGuide({width:viewport.height,height:viewport.width},'rotated')
          await page.setViewportSize(viewport);await pause(600)
        }
      }
      await inspectGuide(viewport,p.kind+' active')
      const nextPage=page.locator('.disaster-stage .draft-next:visible:enabled')
      const seen=new Set()
      const collect=async()=>{
        const before=seen.size
        for(const id of await choices.evaluateAll(nodes=>nodes.map(n=>n.dataset.tutorialChoice)))seen.add(id)
        assert(seen.size>before,'Each page must expose new tutorial choices')
      }
      await collect()
      for(const item of [firstCard,lastCard]){
        // The live last locator follows pagination. Exercise the last offered
        // instance even when only a fraction of the pool fits on the first page.
        if(item===lastCard){
          while(await nextPage.count()){
            await tap(nextPage,'next disaster page')
            await collect()
          }
          assert.deepEqual(seen,new Set(p.validChoices),'Every offered disaster is reachable')
        }
        await tap(item,'select edge')
        assert(await control.isEnabled(),'confirm enabled')
        await tap(item,'deselect')
        assert(await control.isDisabled(),'confirm disabled')
        await item.focus()
        assert(await item.evaluate(el=>el.contains(document.activeElement)),'keyboard focus')
      }
      await capture(p.kind+'-edge')
      await tap(lastCard,'last card')
      await tap(control,'confirm')
    }
    await waitState(s=>!s.pending&&!s.prompts.some(item=>item.promptId===p.promptId),'advance')
  }
  for(const kind of ['disaster-ban','disaster-reveal','disaster-pick'])assert(report.trialBounds.some(x=>x.label.includes(kind)),kind)
  assert.equal((await observe()).phase,'Mulligan')
  report.cases.push({readings,viewport})
}
