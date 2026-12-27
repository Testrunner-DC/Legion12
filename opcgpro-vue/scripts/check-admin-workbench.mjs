import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname,'..')
const out = process.env.L12_QA_OUT
const cacheDir = process.env.L12_VITE_CACHE_DIR
assert(out && cacheDir, 'Use guarded acceptance and Vite cache roots')
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')

// Reuse the same synthetic records and real route components as the full responsive check.
function fixture(file, start, end) {
  const source = fs.readFileSync(new URL(file, import.meta.url),'utf8').replaceAll('\r\n','\n')
  const marker = 'const ' + start + ' = `\n'
  const index = source.indexOf(marker)
  const until = source.indexOf(end || '\n`\n',index + marker.length)
  assert(index >= 0 && until > index, file + ' ' + start)
  return source.slice(index + marker.length,until)
}
const full = './verify-admin-responsive-full.mjs'
const entry = [
  fixture('./verify-profile-admin-responsive.mjs','entry','const mode=new URLSearchParams'),
  fixture(full,'extraMocks'), `
const api=platform.adminApi
const actor=platform.platformState.account
const original={...api}
const traces=window.traces=[]
window.qa={actor,all:[...actor.permissions],mode:'normal'}
api.workbenchSummary=async()=>{
  traces.push('summary')
  if(window.qa.mode==='slow')await new Promise(resolve=>{window.qa.resume=resolve})
  if(window.qa.mode==='failed')throw new Error('模拟服务超时')
  const result=await original.workbenchSummary()
  const count=window.qa.mode==='empty'?0:13
  result.pending[0].count=count
  result.pending[0].severity=count?'attention':'ok'
  if(window.qa.mode==='partial'){
    Object.assign(result.pending[0],{id:'bugs-unavailable',count:null,severity:'unavailable'})
    result.unavailableSections.push('bugs')
  }
  result.pending.push({id:'renames',label:'改名审核',count:0,severity:'ok',path:'/admin/users/renames'})
  result.anomalies.push({id:'security',label:'安全告警',detail:'2 项需要检查',severity:'warning',path:'/admin/system/security'},
    {id:'runtime',kind:'runtime',label:'服务运行状态',detail:'3 场进行中',severity:'ok',path:'/admin?runtime=1'})
  return result
}
// The cards route now opens on the balance overview before the card table.
api.balanceOverview=async scope=>{
  const environment={matches:0,samples:0,firstWins:0,firstSamples:0,distinctPlayers:0,knownPlayerSamples:0,identifiedMasters:0,timedMatches:0}
  const outcomes={visible:0,eligible:0,selected:0,draws:0,unfinished:0,insufficient:0,invalid:0,excluded:scope.excludeOutcomes,
    beforeSamples:0,afterSamples:0,beforeWins:0,afterWins:0,interrupted:0,selectedInterrupted:0,
    reasons:{normal:0,surrender:0,'operation-timeout':0,'total-timeout':0,'disconnect-timeout':0,other:0,unknown:0}}
  return {generated:new Date().toISOString(),scheduled:!!scope.latest,through:scope.to,snapshot:'offline-empty',minimum:Math.max(30,scope.minimumSample),
    total:0,alertCount:0,handCount:0,carriedCount:0,masters:[],matchups:[],cards:[],environment,outcomes,
    versionScope:{appliedEffectVersion:'sample-v1',environment:{matches:0,samples:0,versions:1},groups:[]}}
}
api.globalAnalytics=async()=>{
  traces.push('analytics')
  const result=await original.globalAnalytics()
  const last=result.days.at(-1)
  Object.assign(last,{sampleMinutes:0,averageOnline:0,peakOnline:0,peakOnlineAt:null,dailyActiveUsers:0})
  return result
}
api.bugsPage=async q=>{
  traces.push({...q})
  const row=(await api.bugs())[0]
  const total=q.status==='unfinished'?13:16
  return {page:q.page,pageSize:10,total,platformVersion:5,items:Array.from({length:Math.min(total-(q.page-1)*10,10)},(_,i)=>({...row,id:'Bug-'+((q.page-1)*10+i)}))}
}
api.usernameChangeRequests=async q=>{
  if(window.qa.mode==='failed')throw new Error('模拟队列错误')
  if(window.qa.mode==='empty')return []
  return original.usernameChangeRequests(q)
}
api.serverStorage=async()=>{
  const result=await original.serverStorage()
  result.cachedFrom=result.observedAt
  result.stale=true
  return result
}
api.accountsPage=async q=>({...qaPage(qaAccounts.filter(a=>!!a.deleted===!!q.deleted),q),activeCount:qaAccounts.length,deletedCount:0})
api.getContent=async key=>{
  if(window.qa.mode==='failed')throw new Error('模拟内容错误')
  const result=await original.getContent(key)
  if(key==='rules.center'||key==='rules.rulings')Object.assign(result,{draftValue:'',publishedValue:''})
  return result
}
api.siteMediaPolicies=async()=>[]
platform.tournamentEligibilityApi.pending=async()=>[]
for(const key of ['auditArchives','releaseRuns']){
  api[key]=async()=>{
    if(window.qa.mode==='failed')throw new Error('模拟分区错误')
    return original[key]()
  }
}
const fallback=window.fetch
window.fetch=async(input,init)=>{
  const url=new URL(typeof input==='string'?input:input.url,location.href)
  const handlers={'/api/admin/v1/audit':api.audit,'/api/admin/match-governance/draw-requests':governance.matchGovernanceAdminApi.drawRequests,
    '/api/admin/ranked/integrity-audits':api.rankedIntegrityAudits}
  if(handlers[url.pathname])return new Response(JSON.stringify({items:await handlers[url.pathname]()}))
  if(url.pathname.includes('/ranked/integrity/'))return new Response(JSON.stringify({items:[]}))
  return fallback(input,init)
}
window.paths=(await import('/src/l12/site/adminSections.ts')).adminSections.map(item=>item.path)
`, fixture(full,'imports')
].join('\n')
const server=await createServer({root,cacheDir,configLoader:'runner',server:{host:'127.0.0.1',port:0},plugins:[{
  name:'admin-first-screen',enforce:'pre',resolveId(id){if(id==='/__work.js')return id},load(id){if(id==='/__work.js')return entry},
  configureServer(vite){vite.middlewares.use((req,res,next)=>{
    if(req.url!=='/__work')return next()
    res.setHeader('Content-Type','text/html')
    res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><link rel="icon" href="data:,"><div id="app"></div><script type="module" src="/__work.js"></script>')
  })}
}]})
let browser
const widths=[320,390,1280,1440], errors=[], calls=[], checks=[]
try{
  await server.listen()
  const origin='http://127.0.0.1:'+server.httpServer.address().port
  browser=await chromium.launch({headless:true,channel:'msedge'})
  const page=await browser.newPage({viewport:{width:1440,height:900}})
  page.setDefaultTimeout(6000)
  page.on('pageerror',err=>{errors.push(err.message);console.error(err.stack?.slice(0,420))})
  await page.route('**/*',route=>{
    const url=new URL(route.request().url())
    if(url.origin===origin && !url.pathname.startsWith('/api/'))return route.continue()
    calls.push(url.pathname)
    return route.abort()
  })
  const go=p=>page.evaluate(p=>window.__qaRouter.push(p),p)
  const mode=m=>page.evaluate(m=>{window.qa.mode=m},m)
  const text=t=>page.locator('.admin-content').getByText(t,{exact:false}).first().waitFor()
  const click=t=>page.getByRole('button',{name:t,exact:true}).first().click()
  const traces=()=>page.evaluate(()=>window.traces)
  const storage=()=>page.evaluate(()=>JSON.stringify([localStorage,sessionStorage]))
  const shot=name=>page.screenshot({type:'jpeg',quality:66,path:path.join(out,name+'.jpg')})
  await page.goto(origin+'/__work')
  await text('待处理事项')
  const initial=await storage()
  assert.deepEqual(await traces(),['summary'])
  const signal=page.locator('.signal')
  assert.match(await signal.first().innerText(),/安全告警/)
  assert.match(await signal.last().innerText(),/不可用/)
  assert.equal(await page.locator('.module-grid,.workbench .metric-switch').count(),0)
  assert.match(await page.locator('.queues').innerText(),/0 条/)
  await shot('workbench')
  await page.locator('.queues a').first().click()
  await text('当前匹配 13 条')
  await click('下一页')
  assert.equal(await page.locator('.bug-row').count(),3)
  await click('清除阶段 ×')
  await page.waitForFunction(()=>window.traces.length===4)
  assert.deepEqual((await traces()).slice(1).map(q=>[q.status,q.page,q.includeDetails]),[['unfinished',1,false],['unfinished',2,false],['',1,false]])
  await go('/admin')
  await mode('failed');await click('刷新摘要');await text('上次成功采样')
  await mode('empty');await click('重试')
  await page.waitForFunction(()=>document.querySelectorAll('.queues strong').length===2 && !document.querySelector('.queues').innerText.includes('13'))
  await mode('partial');await click('刷新摘要')
  const unavailable=page.locator('.queues a[data-state=unavailable]')
  await unavailable.waitFor()
  assert.match(await unavailable.getAttribute('href'),/status=unfinished/)
  assert.doesNotMatch(await unavailable.innerText(),/0 条/)
  await mode('slow');await click('刷新摘要')
  await page.waitForFunction(()=>!!window.qa.resume)
  await page.evaluate(()=>{window.qa.actor.permissions=['admin.analytics.read'];window.qa.resume()})
  await text('没有工作台摘要读取权限')
  assert.equal(await page.locator('.signal,.queues,.activity-list').count(),0)
  await page.evaluate(()=>{window.qa.mode='normal';window.qa.actor.permissions=window.qa.all})
  await text('待处理事项')
  const cdp=await page.context().newCDPSession(page)
  const heap=async()=>{
    await cdp.send('HeapProfiler.collectGarbage')
    return (await cdp.send('Runtime.getHeapUsage')).usedSize
  }
  // Hold the same operator and navigation tree throughout. The prior denial case
  // also destroys the rest of the admin menu, so it is not a comparable baseline.
  const retained=[]
  for(let i=0;i<6;i++){
    await page.evaluate(()=>{window.qa.mode='failed';window.qa.actor.permissionVersion=(window.qa.actor.permissionVersion||0)+1})
    await text('模拟服务超时')
    assert.equal(await page.locator('.queues').count(),0)
    const before=await heap()
    await mode('normal');await click('重试')
    await text('待处理事项')
    if(i)retained.push(await heap()-before)
  }
  const median=[...retained].sort((a,b)=>a-b)[2]
  console.log('summary retained bytes, median',retained,median)
  await page.locator('.normal a').click()
  await page.getByRole('dialog').getByText('请求性能在预算内').waitFor()
  await page.keyboard.press('Escape')
  await page.getByRole('dialog').waitFor({state:'hidden'})
  assert.match(await page.locator('.activity-list a').getAttribute('href'),/eventId=audit-1/)
  await page.locator('.workbench a[href="/admin/operations/global"]').click()
  await text('DAU趋势');await text('无样本')
  assert.equal(await page.locator('.global-data .metric-switch button').count(),11)
  assert.match(await page.locator('.metric-grid b').first().innerText(),/^0 /)
  await click('最高在线');await text('最高在线趋势')
  assert.equal(await page.locator('.bars article').last().getAttribute('data-missing'),'true')
  assert.equal(await page.locator('.history .row').count(),0)
  await click('逐日明细')
  assert.match(await page.locator('.history .row').nth(1).innerText(),/无样本/)
  await page.keyboard.press('Escape')
  await mode('failed');await go('/admin/system/security')
  await text('审计归档读取失败');await text('活跃管理员')
  await mode('normal');await click('重试');await click('归档历史');await text('暂无归档记录');await page.keyboard.press('Escape')
  await mode('failed');await go('/admin/system/releases')
  await text('发布记录读取失败');await text('环境与执行能力')
  await mode('normal');await click('重试');await text('本发布台账暂无记录')
  await mode('failed');await go('/admin/users/renames');await text('模拟队列错误')
  assert.equal(await page.locator('.username-request-admin .empty').count(),0)
  await mode('empty');await click('重试');await text('暂无符合')
  const stateBytes=[]
  for(let i=0;i<6;i++){
    await mode('empty');await click('刷新');await text('暂无符合')
    const before=await heap()
    await mode('failed');await click('刷新');await text('模拟队列错误')
    if(i)stateBytes.push(await heap()-before)
  }
  console.log('error state retained bytes',stateBytes)
  assert.ok([...stateBytes].sort((a,b)=>a-b)[2]<256*1024)
  for (const [route, selector] of [['site','.site-content-nav'],['rules','.workspace-tabs']]) {
    await mode('failed');await go('/admin/content/'+route);await text('模拟内容错误')
    assert.equal(await page.locator(selector).count(),0)
    await mode('normal');await click('重试');await page.locator(selector).waitFor()
  }
  await go('/admin/system/storage')
  await text('本次读取未能及时完成')
  await go('/admin')
  assert.equal(await storage(),initial)
  const routes=await page.evaluate(()=>window.paths)
  assert.equal(new Set(routes).size,20)
  const system = new Set([
    '/admin/system/releases', '/admin/system/security', '/admin/system/storage',
    '/admin/system/commands', '/admin/system/audit',
  ])
  assert.deepEqual(routes.filter(path => system.has(path)).sort(), [...system].sort())
  const insights = new Set([
    '/admin/operations/global', '/admin/operations/cards', '/admin/matches/integrity',
    '/admin/operations/config', '/admin/matches/tournaments',
  ])
  assert.deepEqual(routes.filter(path => insights.has(path)).sort(), [...insights].sort())
  const tools = new Set([
    '/admin/content/site', '/admin/content/rules', '/admin/content/effects',
    '/admin/content/alternate-arts', '/admin/matches/archive', '/admin/matches/governance',
  ])
  assert.deepEqual(routes.filter(path => tools.has(path)).sort(), [...tools].sort())
  for (const route of routes) {
    await go(route)
    await page.locator('.admin-content > :first-child').waitFor()
    await page.waitForTimeout(route.endsWith('/cards')?640:125)
    const status=await page.locator('.admin-content').innerText()
    console.log(route,status.slice(0,62).replaceAll('\n',' '))
    assert.ok(status.trim().length>3 && !status.includes('当前账号无权查看此任务'),route)
    for(const width of widths){
      await page.setViewportSize({width,height:width===320?568:width===390?844:900})
      const result=await page.evaluate(()=>{
        const main=document.querySelector('.admin-content'),doc=document.documentElement
        return {extra:Math.max(doc.scrollWidth-innerWidth,main.scrollWidth-main.clientWidth),
          texture:getComputedStyle(document.body,'::before').display,
          alerts:[...main.querySelectorAll('[role=alert]')].filter(el=>el.getClientRects().length).map(el=>el.innerText.slice(0,70))}
      })
      // Check both entry and exit so the next section can't inherit the tools theme.
      assert.equal(await page.locator('.admin-page.admin-system').count(), Number(system.has(route)), route)
      assert.equal(await page.locator('.admin-page.admin-insights').count(), Number(insights.has(route)), route)
      assert.equal(await page.locator('.admin-page.admin-tools').count(), Number(tools.has(route)), route)
      checks.push({route,width,...result})
      if(result.extra>1||result.alerts.length)console.log('review',route,width,result)
      if(route==='/admin'&&width===320)await shot('workbench-mobile')
    }
    if (route === '/admin/content/alternate-arts') {
      const refresh = page.locator('.alternate-admin > header > button')
      for (const width of [850, 851, 915, 1001, 1024]) {
        await page.setViewportSize({ width, height: 720 })
        const layout = await refresh.evaluate(button => {
          const range = document.createRange()
          range.selectNodeContents(button)
          const rows = new Set([...range.getClientRects()].map(box => Math.round(box.top)))
          return { lines: rows.size, height: button.offsetHeight, clipped: button.scrollWidth > button.clientWidth }
        })
        assert.equal(layout.lines, 1, 'Gallery refresh wraps at ' + width)
        assert.ok(!layout.clipped && layout.height >= 40 && layout.height <= 52, 'Gallery refresh size at ' + width)
      }
    }
  }
  assert.equal(await storage(),initial)
  await go('/admin')
  await page.setViewportSize({width:320,height:568})
  const toggle=page.locator('.admin-mobile-navigation')
  await toggle.focus()
  await page.keyboard.press('Enter')
  await page.locator('#admin-tasks input:focus').waitFor()
  await page.keyboard.type('a'.repeat(48))
  await page.getByText('未找到可用任务').waitFor()
  await page.keyboard.press('Escape')
  await page.locator('button.admin-mobile-navigation:focus').waitFor()
  const report={checks,errors,calls:[...new Set(calls)],storageDelta:0,retained,median,stateBytes}
  fs.writeFileSync(path.join(out,'screens.json'),JSON.stringify(report))
  assert.ok(median<256*1024)
  assert.deepEqual(errors,[])
  assert.deepEqual(calls,[])
  assert.equal(checks.filter(item=>item.extra>1||item.texture!=='none'||item.alerts.length).length,0)
  console.log('20 admin routes and 80 screen checks passed')
}finally{await browser?.close();await server.close()}
