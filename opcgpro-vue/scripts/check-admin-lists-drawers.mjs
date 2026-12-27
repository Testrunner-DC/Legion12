import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
import { playerFixtures, checkPlayerQueues } from './admin-player-queue-fixtures.mjs'

const root = path.resolve(import.meta.dirname, '..')
const output = process.env.L12_QA_OUT
assert.ok(output && process.env.L12_VITE_CACHE_DIR)
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const entry = `
import { createApp, h, nextTick } from 'vue'
import { createRouter, createWebHistory, RouterView } from 'vue-router'
import Shell from '/src/l12/site/AdminPage.vue'
import accounts from '/src/l12/site/AdminAccountsPage.vue'
import detail from '/src/l12/site/AdminAccountDetailPage.vue'
import renames from '/src/l12/site/AdminUsernameChangeRequestsPanel.vue'
import commands from '/src/l12/site/AdminCommandsPage.vue'
import audit from '/src/l12/site/AdminAuditPage.vue'
import integrity from '/src/l12/site/AdminRankedIntegrityPanel.vue'
import bugs from '/src/l12/site/AdminBugsPage.vue'
import governance from '/src/l12/site/AdminMatchGovernancePanel.vue'
import { adminApi, authState, platformState } from '/src/l12/platform.ts'
import { l12State } from '/src/l12/net.ts'
import { adminSections } from '/src/l12/site/adminSections.ts'
import '/src/style.css'
const permissions = [...new Set([...adminSections.flatMap(s => s.permissions), 'admin.accounts.status.write', 'admin.accounts.roles.write', 'admin.sessions.read', 'admin.sessions.revoke','admin.bugs.write','admin.match-governance.write'])]
const actor = { id: 'admin-01', role: 'admin', permissions, permissionVersion: 1 }
platformState.account = { ...actor }
platformState.token = 'local-fixture'
authState.initialized = authState.verified = true
l12State.endpoint = 'wss://admin.invalid/ws'
const requests = []
const blank = { render: () => h('p','选择任务') }
const panels={'username-requests':renames,accounts,commands,audit,integrity,bugs,'match-governance':governance}
const children=adminSections.map(s=>({path:s.path==='/admin'?'':s.path.slice(7),component:panels[s.id]||blank,meta:{adminSection:s.id}}))
children.push({path:'users/accounts/:accountId',component:detail,meta:{adminSection:'accounts'}})
for(const path of ['users/bugs/:bugId','matches/archive/:matchId']) children.push({path,component:blank})
const router = createRouter({history:createWebHistory(),routes:[{path:'/admin',component:Shell,children},{path:'/me',component:blank}]})
const date='2026-12-12T00:10:00Z'
const many=(n,fn)=>Array.from({length:n},(_,i)=>fn(i+1))
function result(kind,q,fn) {
  requests.push({kind,...q})
  const total=q.search==='empty'?0:21
  return {...q,total,platformVersion:3,items:many(Math.min(10,total-(q.page-1)*10),i=>fn(i+(q.page-1)*10))}
}
${playerFixtures}
adminApi.accountsPage=async q=>({...result('accounts',q,i=>({deleted:q.deleted,id:'player-'+i,username:i===11?'LongName'.repeat(18):'用户 '+i,disabled:i===3,
  role:'player',permissions:[],permissionVersion:1,tournamentEligibilityStatus:'approved'})),activeCount:21,deletedCount:0})
const cmd=i=>({id:'operation-'+i,requestedAt:date,actorName:'合成操作者',type:'account.status',status:'executed',risk:'high'})
adminApi.commandsPage=async q=>result('commands',q,cmd)
adminApi.command=async id=>{
  requests.push({kind:'command',id})
  if (id==='operation-2'&&!window.failed) {window.failed=true; throw new Error('模拟失败')}
  return {...cmd(id.slice(10)),payload:{message:'payload-'+id}}
}
adminApi.bugsPage=async q=>result('bugs',q,i=>({id:'bug-'+i,title:'反馈 '+i,status:i===3?'closed':'new',priority:i===1?'critical':i===2?'high':'normal',createdAt:date}))
adminApi.bugDetail=async id=>{
  requests.push({kind:'bug',id})
  if (id==='bug-1') await new Promise(resolve=>{window.release=resolve})
  return {id,history:[{id,createdAt:date,comment:'evidence-'+id}]}
}
window.fetch=async input=>{
  const url=new URL(input,location.origin)
  const q=Object.fromEntries(url.searchParams)
  const kind=url.pathname.split('/').pop()
  requests.push({kind,...q})
  if (!['audit','integrity-audits','draw-requests','player-reports'].includes(kind)) return new Response(JSON.stringify({items:[]}))
  const items=many(50,i=>{
    const base={id:'event-'+i,matchId:'match-'+i,createdAt:date,requestedAt:date,modeId:'ranked',history:[]}
    if(kind==='audit')return {...base,actorId:'owner-'+i,actorName:'操作人',action:i===1?'director-grant':i===2?'director-revoke':i===3?'content-update':'ranked-ban-set',category:i===3?'content':'account',target:'用户 '+i,outcome:'succeeded'}
    if(kind==='integrity-audits')return {...base,signals:[{label:'需核对',code:'check'}],firstPlayer:'玩家甲',secondPlayer:'玩家乙',firstAccountId:'A'+i,
      secondAccountId:'B'+i,seasonId:'S1',durationMs:30000,meaningfulCommandCount:0,finalRound:1,effectiveDisposition:'review',enforcement:'none'}
    if(kind==='player-reports')return {...base,reporterName:'举报人 '+i,reportedName:'另一方',status:'reviewing',updatedAt:date}
    return {...base,requesterName:'申请人 '+i,responderName:'另一方',adminStatus:'new',adminNotes:'原备注 '+i,status:'accepted',roomCode:'ROOM-'+i}
  })
  return new Response(JSON.stringify({items,nextCursor:'more'}))
}
window.qa = {
  actor: platformState.account, requests, permissions: [...permissions], sections: adminSections,
  go: p => router.push(p), endpoint: v => {l12State.endpoint=v},
  storage: () => JSON.stringify([localStorage, sessionStorage]),
  input: async (selector, value) => {
    const el=document.querySelector(selector)
    el.value = value
    el.dispatchEvent(new Event('input',{bubbles:true}))
    await nextTick()
  },
}
const app = createApp({render:()=>h(RouterView)})
app.use(router)
await router.isReady()
app.mount('#app')
`
const server = await createServer({root, configLoader:'runner',cacheDir:process.env.L12_VITE_CACHE_DIR,
  server:{host:'127.0.0.1',port:0},plugins:[{
    name:'admin-lists-drawers',enforce:'pre',
    resolveId(id) { if (id === '/__lists.js') return id },
    load(id) { if (id === '/__lists.js') return entry },
    configureServer(vite) {
      vite.middlewares.use((req,res,next) => {
        if (req.url !== '/admin') return next()
        res.setHeader('Content-Type','text/html')
        res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><link rel="icon" href="data:,"><div id="app"></div><script type="module" src="/__lists.js"></script>')
      })
    }
  }] })
let browser
const failures=[], network=[], widths=[320,390,1280,1440]
try {
  await server.listen()
  browser = await chromium.launch({channel:'msedge',headless:true})
  const page = await browser.newPage()
  page.setDefaultTimeout(5500)
  page.on('pageerror',error=>{ failures.push(error.message); console.error(error.message) })
  page.on('console',msg=>{ if (msg.type()==='error') console.error(msg.text().slice(0,180)) })
  const origin='http://127.0.0.1:'+server.httpServer.address().port
  await page.route('**/*',route=>{
    const url=new URL(route.request().url())
    if(url.origin===origin && !url.pathname.startsWith('/api/')) return route.continue()
    network.push(url.pathname)
    return route.abort()
  })
  await page.goto(origin+'/admin')
  const btn=name=>page.getByRole('button',{name,exact:true})
  const go=p=>page.evaluate(path=>window.qa.go(path),p)
  const calls=()=>page.evaluate(()=>window.qa.requests)
  const storage=()=>page.evaluate(()=>window.qa.storage())
  const fit=()=>page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1 &&
    Array.from(document.querySelectorAll('#admin-tasks, dialog[open]')).every(el=>el.scrollWidth<=el.clientWidth+1))
  const initial=await storage()
  const cdp=await page.context().newCDPSession(page)
  const heap=async()=>{
    await cdp.send('HeapProfiler.collectGarbage')
    return (await cdp.send('Runtime.getHeapUsage')).usedSize
  }
  const measure=async(show,hide)=>{
    const samples=[]
    for(let i=0;i<5;i++){
      const base=await heap()
      await show()
      samples.push((await heap())-base)
      await hide()
    }
    return samples
  }
  const open=page.locator('dialog[open]')
  const heights={}, memory={}
  const wait=text=>page.getByText(text,{exact:false}).first().waitFor()
  const esc=async()=>{await page.keyboard.press('Escape'); await open.waitFor({state:'detached'})}
  const focus=el=>el.evaluate(node=>node===document.activeElement)
  const click=name=>btn(name).click()
  const count=async kind=>(await calls()).filter(r=>r.kind===kind).length
  const screenshot=async name=>page.screenshot({type:'jpeg',quality:65,path:path.join(output,name+'.jpg')})
  async function responsive(name){
    for (const width of widths) {
      await page.setViewportSize({width,height:900})
      assert.ok(await fit(),name+' overflow at '+width)
      if(width===320 && await open.count()) assert.equal((await open.boundingBox()).width,320)
    }
  }
  async function layout(name,selector){
    const rows=page.locator(selector)
    await rows.first().waitFor()
    await responsive(name)
    heights[name]=await rows.evaluateAll(list=>list.filter(el=>el.getBoundingClientRect().bottom<=900).length)
    await screenshot(name)
  }
  async function sample(name,show,hide) {
    await show(); await hide()
    const values=await measure(show,hide)
    memory[name]=values.sort((a,b)=>a-b)
  }
  await go('/admin/users/accounts')
  await layout('accounts','.account-row')
  const first=btn('查看 用户 1 player-1')
  assert.doesNotMatch(await page.locator('.account-row').first().innerText(),/已具备|权限/)
  await sample('columns',async()=>{await click('显示资质和权限数');assert.match(await page.locator('.account-row').first().innerText(),/已具备/)},()=>click('隐藏资质和权限数'))
  await sample('account',()=>first.click(),esc)
  assert.equal(await count('accounts'),1)
  await first.click()
  await responsive('account-drawer')
  assert.ok(await btn('上一条').isDisabled())
  await click('下一条')
  await open.locator('select').selectOption('admin')
  assert.ok(await open.locator('input').isDisabled())
  assert.ok(await btn('禁用').isDisabled())
  await page.keyboard.press('Escape')
  await click('继续编辑')
  assert.equal(await open.locator('select').inputValue(),'admin')
  await click('下一条')
  await click('放弃更改')
  await click('上一条')
  assert.equal(await open.locator('select').inputValue(),'player')
  await open.locator('input').fill('操作理由')
  assert.ok(await open.locator('select').isDisabled())
  await open.getByRole('button',{name:'禁用',exact:true}).click()
  const risk=page.locator('dialog.admin-risk-dialog')
  await risk.waitFor()
  assert.match(await risk.innerText(),/player-2/)
  await page.keyboard.press('Escape')
  await risk.waitFor({state:'detached'})
  await click('关闭')
  await click('放弃更改')
  assert.ok(await focus(first))
  await click('下一页')
  await btn('查看 用户 12 player-12').waitFor()
  await responsive('long-name')
  await btn('查看 用户 20 player-20').click()
  assert.ok(await btn('下一条').isDisabled())
  await esc()
  await page.locator('.accounts-page input[type=search]').fill('empty')
  await wait('没有符合条件的有效账号')
  assert.match(await page.locator('.admin-list-bar').innerText(),/匹配 0 条/)
  await click('搜索 · empty ×')
  await first.waitFor()
  assert.equal(await count('accounts'),4)
  await checkPlayerQueues({page,go,wait,btn,click,open,esc,focus,layout,responsive,screenshot,count,calls,sample})
  await go('/admin/system/commands')
  await layout('commands','.commands-page .row')
  assert.equal(await count('command'),0)
  await page.locator('.commands-page .row').first().click()
  await click('下一条')
  await wait('模拟失败')
  await click('重试')
  const rawCommand=async id=>{
    const fold=open.locator('details').filter({hasText:'请求与结果原始结构'})
    await fold.locator('summary').waitFor()
    assert.equal(await fold.locator('pre').isVisible(),false)
    await fold.locator('summary').click()
    await fold.locator('pre').filter({hasText:'payload-operation-'+id}).waitFor()
  }
  await rawCommand(2)
  assert.equal(await count('command'),3)
  await esc()
  await sample('command',async()=>{await page.locator('.commands-page .row').first().click(); await rawCommand(1)},esc)
  assert.equal(await count('command'),9)
  await page.locator('.commands-page select').selectOption('failed')
  await click('状态 · 失败 ×')
  assert.deepEqual((await calls()).filter(x=>x.kind==='commands').map(x=>x.status),['','failed',''])
  await go('/admin/system/audit')
  await layout('audit','.audit-page .entry')
  assert.match(await page.locator('.audit-page .entry').first().innerText(),/授予完全导播/)
  assert.match(await page.locator('.audit-page .entry').nth(1).innerText(),/撤销完全导播/)
  await sample('audit-columns',()=>click('显示类型'),()=>click('隐藏类型'))
  const auditHeading = page.locator('.audit-page dialog[open] h3').first()
  await page.locator('.audit-page .entry').first().click()
  assert.equal(await auditHeading.innerText(), '授予完全导播')
  assert.equal(await page.locator('.audit-page dialog[open] h3 + small').innerText(), 'account · director-grant')
  await esc()
  await page.locator('.audit-page .entry').nth(2).click()
  assert.equal(await auditHeading.innerText(), 'content · content-update')
  assert.equal(await page.locator('.audit-page dialog[open] h3 + small').count(), 0)
  await esc()
  await sample('audit',()=>page.locator('.entry').first().click(),esc)
  await sample('advanced',()=>click('高级筛选'),esc)
  await click('高级筛选')
  await page.getByPlaceholder('命令 ID').fill('X')
  await page.getByPlaceholder('关联 ID').fill('Y')
  assert.equal(await count('audit'),1)
  await click('应用筛选')
  const audits=async()=>(await calls()).filter(x=>x.kind==='audit')
  assert.equal((await audits()).length,2)
  assert.equal((await audits()).at(-1).commandId,'X')
  await click('命令 · X ×')
  assert.deepEqual((await audits()).at(-1),{kind:'audit',paged:'true',limit:'50',correlationId:'Y'})
  await page.locator('.entry').first().click()
  await click('下一条')
  assert.match(await open.innerText(),/event-2/)
  await responsive('audit-detail')
  await page.evaluate(()=>window.qa.actor.permissionVersion++)
  await open.waitFor({state:'detached'})
  assert.equal(await page.locator('.entry').count(),0)
  await go('/admin/matches/governance')
  await layout('governance','.records article')
  const draw=btn('查看申请与处理').first()
  await sample('governance',()=>draw.click(),esc)
  await draw.click()
  await open.locator('textarea').first().fill('修改草稿')
  await click('下一条')
  await click('继续编辑')
  assert.equal(await open.locator('textarea').first().inputValue(),'修改草稿')
  await page.evaluate(()=>{void window.qa.go('/admin/system/audit')})
  await click('继续编辑')
  assert.ok(page.url().endsWith('/governance'))
  await click('下一条')
  await click('放弃更改')
  assert.equal(await open.locator('textarea').first().inputValue(),'原备注 2')
  await click('上一条')
  assert.equal(await open.locator('textarea').first().inputValue(),'原备注 1')
  await responsive('governance-detail')
  await screenshot('drawer')
  await esc()
  assert.ok(await focus(draw))
  await click('玩家举报')
  await btn('查看举报与处理').first().click()
  await click('下一条')
  assert.match(await open.innerText(),/举报人 2/)
  await esc()
  assert.equal(await count('draw-requests'),1)
  assert.equal(await count('player-reports'),1)
  await go('/admin/matches/integrity')
  await layout('integrity','.integrity-row')
  await wait('本批已加载 50 条')
  assert.equal(await page.locator('.integrity-row').count(),10)
  await wait('有效操作 0')
  await click('仅需复核 ×')
  assert.equal(await count('integrity-audits'),2)
  await go('/admin/users/bugs')
  await layout('bugs','.bug-row')
  // Direct entry must resolve the shared palette without first visiting a game page.
  const art = await page.locator('.admin-page').evaluate(node => getComputedStyle(node).backgroundImage)
  assert.match(art, /url\(/, 'admin vault texture is missing')
  assert.match(await page.locator('.bugs-page .filters button').evaluate(n => getComputedStyle(n).backgroundImage), /gradient\(/)
  const history=btn('处理记录（按需读取）')
  const bugButtons=page.locator('.bug-row button')
  await bugButtons.first().waitFor()
  assert.equal(await bugButtons.count(),10)
  const bugPriority = await page.locator('.bug-row [data-priority]').evaluateAll(nodes => nodes.slice(0,2).map(n => {
    const style = getComputedStyle(n)
    return { color: style.color, weight: Number(style.fontWeight) }
  }))
  assert.notEqual(bugPriority[0].color, bugPriority[1].color)
  assert.ok(bugPriority[0].weight >= bugPriority[1].weight)
  const originalViewport = page.viewportSize()
  for (const [width,height] of [[620,345],[915,412]]) {
    await page.setViewportSize({width,height})
    const filters = await page.locator('.bugs-page .filters > *').evaluateAll(nodes => nodes.map(n => {
      const {top,left,right,width} = n.getBoundingClientRect()
      return {top,left,right,width}
    }))
    if (width === 620) {
      assert.ok(Math.abs(filters[1].width - filters[2].width) <= 1)
      assert.ok(Math.abs(filters[2].right - filters[0].right) <= 1)
    } else assert.ok(filters.every(f => Math.abs(f.top - filters[0].top) <= 1))
    assert.ok(await fit())
  }
  await page.setViewportSize(originalViewport)
  const statusColor = () => open.locator('.closure-state').evaluate(n => getComputedStyle(n).color)
  await bugButtons.nth(2).click()
  const closedColor = await statusColor()
  await esc()
  assert.ok(await focus(bugButtons.nth(2)))
  assert.equal(await page.locator('.bugs-page fieldset').count(),0)
  await bugButtons.first().click()
  await history.first().waitFor()
  assert.notEqual(await statusColor(), closedColor)
  assert.equal(await count('bug'),0)
  await history.first().click()
  await click('下一条')
  await wait('evidence-bug-2')
  await page.evaluate(()=>window.release())
  await responsive('bug-history')
  assert.equal(await count('bug'),2)
  assert.doesNotMatch(await open.innerText(),/evidence-bug-1/)
  await esc()
  await sample('bug',async()=>{await bugButtons.nth(1).click();await history.first().click();await wait('evidence-bug-2')},esc)
  assert.equal(await count('bug'),8)
  await bugButtons.nth(1).click();await history.first().click()
  await page.evaluate(()=>{window.qa.actor.id='other'})
  await open.waitFor({state:'detached'})
  assert.equal(await storage(),initial)
  console.log('screen rows',heights)
  assert.deepEqual(failures,[])
  assert.deepEqual(network,[])
  const result={widths,heights,memory,requests:(await calls()).length,storageDelta:0}
  console.log(JSON.stringify(result))
  fs.writeFileSync(path.join(output,'drawer-results.json'),JSON.stringify(result))
  for(const [name,values] of Object.entries(memory))assert.ok(values[2]<=256*1024,name+' retained bytes')
  for(const name of ['accounts','renames','audit','commands','governance','integrity','bugs'])assert.ok(heights[name]>=10,name+' first screen '+heights[name])
} finally {await browser?.close();await server.close()}
