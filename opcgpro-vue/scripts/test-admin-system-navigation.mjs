import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
import path from 'node:path'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const entry = `
import { createApp, h } from 'vue'
import { createRouter, createMemoryHistory, RouterView } from 'vue-router'
import { platformState, authState, hasPermission } from '/src/l12/platform.ts'
import { visibleAdminSections } from '/src/l12/site/adminSections.ts'
import Storage from '/src/l12/site/AdminServerStoragePanel.vue'
import Security from '/src/l12/site/AdminSecurityPage.vue'
import Commands from '/src/l12/site/AdminCommandsPage.vue'
import Audit from '/src/l12/site/AdminAuditPage.vue'
import '/src/style.css'
platformState.token = 'synthetic'
platformState.account = { id:'synthetic', username:'管理员', role:'admin', permissions:['admin.security.read'] }
authState.initialized = authState.verified = true
const router = createRouter({ history:createMemoryHistory(), routes:[
  { path:'/', component:Storage }, { path:'/security', component:Security },
  { path:'/admin/system/commands', component:Commands, props:route=>({ commandId:route.query.commandId }) },
  { path:'/admin/system/audit', component:Audit },
] })
window.qa = {
  goto: url => router.push(url),
  permissions: permissions => {
    platformState.account.permissions = permissions
    return visibleAdminSections(hasPermission).some(item => item.id==='storage')
  },
}
createApp({ render:()=>h('main',{class:'admin-page'},h(RouterView)) }).use(router).mount('#app')
`
const server = await createServer({ root, configLoader:'runner', server:{host:'127.0.0.1',port:0},plugins:[{
  name:'admin-system-qa',
  resolveId(id){ if(id==='/__system_qa__.js') return id },
  load(id){ if(id==='/__system_qa__.js') return entry },
  configureServer(vite){ vite.middlewares.use((req,res,next)=>{
    if(req.url!=='/__system_qa__')return next()
    res.setHeader('Content-Type','text/html')
    res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><div id="app"></div><script type="module" src="/__system_qa__.js"></script>')
  })},
}] })
let browser
try {
  await server.listen()
  browser = await chromium.launch({ channel:'msedge', headless:true })
  const page = await browser.newPage({ viewport:{width:390,height:844} })
  page.setDefaultTimeout(9000)
  const calls=[], errors=[]
  const observedAt='2026-10-01T00:20:02Z'
  let storageFails=false
  page.on('pageerror', error=>errors.push(error.message))
  await page.route('**/*',async route=>{
    const req=route.request(),url=new URL(req.url()), key=url.pathname
    if(url.hostname!=='127.0.0.1')return route.abort()
    if(!key.startsWith('/api/'))return route.continue()
    calls.push({key,query:Object.fromEntries(url.searchParams),method:req.method()})
    if(key.endsWith('/server-storage'))return storageFails ? route.fulfill({status:503,json:{message:'采样异常'}}) : route.fulfill({json:{
      observedAt,cachedFrom:observedAt,stale:true,unavailableSourceCount:2,sampleState:'partial',health:'warning',
      thresholds:{warningPercent:80,criticalPercent:90,source:'策略'},trend:[],conclusion:'合成容量',
      volumes:[{id:'v1',label:'合成卷',totalBytes:100,usedBytes:81,freeBytes:19}],
      categories:[{id:'a',volumeId:'v1',label:'分类',state:'ok',bytes:15},{id:'b',state:'timeout',bytes:4,label:'旧样本'}],
    }})
    if(key.endsWith('/runtime/status'))return route.fulfill({json:{observedAt,serviceVersion:'qa-runtime-precision',httpPerformance:{sampleSufficient:false}}})
    if(key.endsWith('/security/status'))return route.fulfill({json:{platformVersion:7,alerts:[{code:'qa-alarm',message:'审计提醒',count:1}],mfa:{},auditArchiveSegments:1}})
    if(key.endsWith('/security/audit-archives'))return route.fulfill({json:req.method()==='GET'?[{id:'qa-archive',eventCount:8,createdAt:observedAt}]:{applied:false,eligibleEvents:8}})
    if(key.endsWith('/commands/cmd-1'))return route.fulfill({json:{id:'cmd-1',status:'executed',correlationId:'qa-key',actorName:'甲',resultMessage:'合成结果'}})
    if(key.endsWith('/audit'))return route.fulfill({json:{items:[{id:'qa-event',actorId:'a',commandId:'cmd-1',correlationId:'qa-key',action:'合成审计',createdAt:observedAt}]}})
    return route.fulfill({status:404,json:{message:'unexpected'}})
  })
  await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__system_qa__')
  const btn=name=>page.getByRole('button',{name,exact:true})
  const dialog=page.getByRole('dialog')
  const wait=text=>page.getByText(text,{exact:false}).first().waitFor()
  const callCount=key=>calls.filter(c=>c.key.endsWith(key)).length
  const grants=roles=>page.evaluate(permissions=>window.qa.permissions(permissions),roles)
  await wait('不可用来源 2')
  await wait('读取未能及时完成')
  assert.equal(callCount('/runtime/status'),0)
  await btn('占用分类 · 2 项').click()
  await wait('占合成卷 15%')
  await wait('读取超时')
  await btn('关闭').click()
  storageFails=true
  await page.locator('.header-actions button').last().click()
  await wait('以下为 UTC 2026-10-01')
  await wait('上次容量结论')
  assert.equal(await grants(['admin.runtime.read']),false)
  assert.equal(await grants(['admin.runtime.read','releases.runtime.read']),true)
  await wait('qa-runtime-precision')
  assert.equal(callCount('/server-storage'),2)
  assert.equal(await page.getByText('合成容量').count(),0)
  await grants(['admin.security.read','admin.audit.read','admin.commands.read','admin.audit.archive'])
  await page.evaluate(()=>window.qa.goto('/security'))
  await wait('审计提醒')
  assert.equal(await page.getByText('qa-archive').count(),0)
  await btn('归档历史').click()
  await wait('qa-archive')
  await btn('关闭').click()
  await btn('归档预演与执行').click()
  assert.equal(await btn('2. 执行').isDisabled(),true)
  await btn('1. 预演').click()
  await wait('本次涉及 8 条')
  await btn('2. 执行').click()
  await btn('确认执行归档').waitFor()
  await btn('取消').click()
  assert.equal(calls.filter(x=>x.method!=='GET').length,1)
  await page.evaluate(()=>window.qa.goto('/admin/system/commands?commandId=cmd-1'))
  await wait('合成结果')
  await dialog.getByText('按命令追溯').click()
  await wait('合成审计')
  assert.equal(calls.at(-1).query.commandId,'cmd-1')
  await btn('高级筛选').click()
  await dialog.getByLabel('目标账号 ID').fill('qa-target')
  await dialog.getByLabel(/起始时间/).fill('2026-01-02T00:00')
  await dialog.getByLabel(/截止时间/).fill('2026-01-01T00:00')
  assert.equal(await btn('应用筛选').isDisabled(),true)
  await dialog.getByLabel(/截止时间/).fill('2026-01-03T00:00')
  await btn('应用筛选').click()
  await wait('合成审计')
  assert.equal(calls.at(-1).query.targetAccountId,'qa-target')
  assert.equal(calls.at(-1).query.fromUtc,'2026-01-02T00:00Z')
  await page.locator('.audit-line.entry').first().click()
  await dialog.getByText('查看操作结果').click()
  await wait('合成结果')
  assert.equal(callCount('/commands/cmd-1'),2)
  assert.deepEqual(errors,[])
  console.log('K01/K03/K04 synthetic navigation passed',calls.length)
} finally { await browser?.close(); await server.close() }
