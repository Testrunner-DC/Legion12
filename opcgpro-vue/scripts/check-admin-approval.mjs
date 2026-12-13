import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const output = process.env.L12_QA_OUT
assert.ok(output && process.env.L12_VITE_CACHE_DIR)
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const entry = `
import { createApp, h, nextTick } from 'vue'
import { createRouter, createWebHistory, RouterView } from 'vue-router'
import Shell from '/src/l12/site/AdminPage.vue'
import Detail from '/src/l12/site/AdminAccountDetailPage.vue'
import Releases from '/src/l12/site/AdminReleasesPage.vue'
import { adminApi, authState, platformState } from '/src/l12/platform.ts'
import { l12State } from '/src/l12/net.ts'
import { adminSections } from '/src/l12/site/adminSections.ts'
import '/src/style.css'
const permissions = [...new Set([...adminSections.flatMap(s => s.permissions), 'admin.accounts.status.write', 'releases.execute'])]
const actor = { id: 'admin-01', role: 'admin', permissions, permissionVersion: 1 }
platformState.account = { ...actor }
platformState.token = 'local-fixture'
authState.initialized = authState.verified = true
l12State.endpoint = 'wss://admin.invalid/ws'
const requests = []
const blank = { render: () => h('p','选择任务') }
const children = adminSections.map(s => ({path:s.path === '/admin' ? '' : s.path.slice(7),
  component:s.id === 'releases' ? Releases : blank, meta:{adminSection:s.id}}))
children.push({path:'users/accounts/:accountId',component:Detail,meta:{adminSection:'accounts'}})
const router = createRouter({history:createWebHistory(),routes:[{path:'/admin',component:Shell,children},{path:'/me',component:blank}]})
adminApi.account = async id => ({ id,username:'同名测试账号',role:'player',permissionVersion:8 })
adminApi.accountRankedRestriction = async id => ({accountId:id,version:4})
adminApi.setAccountStatus = async (...args) => {
  requests.push(args)
  await new Promise(resolve => setTimeout(resolve, 60))
  if (window.failure) throw Object.assign(new Error('本地模拟'), {status:window.failure})
  return {}
}
adminApi.releaseArtifacts = async () => [{id:'build-A',commit:'12345678',environments:['staging','test']}]
adminApi.releaseRuns = async () => []
adminApi.releaseEnvironments = async () => ['staging','test'].map(environment => ({
  environment,version:3,adapterConfigured:true,state:'ready',health:{},webSocket:{} }))
adminApi.deployRelease = async (...args) => {
  requests.push(args)
  return { applied:false,plan:{steps:[]}}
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
    name:'admin-approval-test',enforce:'pre',
    resolveId(id) { if (id === '/__approval.js') return id },
    load(id) { if (id === '/__approval.js') return entry },
    configureServer(vite) {
      vite.middlewares.use((req,res,next) => {
        if (req.url !== '/admin') return next()
        res.setHeader('Content-Type','text/html')
        res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><link rel="icon" href="data:,"><div id="app"></div><script type="module" src="/__approval.js"></script>')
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
  const nav=page.locator('#admin-tasks'), mobile=page.locator('.admin-mobile-navigation')
  const search=nav.getByRole('searchbox'), dialog=page.locator('dialog.admin-risk-dialog')
  const btn=name=>page.getByRole('button',{name,exact:true})
  const go=p=>page.evaluate(path=>window.qa.go(path),p)
  const calls=()=>page.evaluate(()=>window.qa.requests)
  const storage=()=>page.evaluate(()=>window.qa.storage())
  const fit=()=>page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1 &&
    Array.from(document.querySelectorAll('#admin-tasks, dialog[open]')).every(el=>el.scrollWidth<=el.clientWidth+1))
  const shot=name=>page.screenshot({path:path.join(output,name+'.png')})
  await nav.waitFor()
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
  const paths=await nav.locator('a').evaluateAll(links=>links.map(el=>el.getAttribute('href')))
  assert.equal(new Set(paths).size,20)
  assert.equal(await nav.locator('nav').count(),9)
  const routerSource=fs.readFileSync(path.join(root,'src/router/index.ts'),'utf8')
  for(const item of await page.evaluate(()=>window.qa.sections)){
    const child = item.path.slice(7)
    assert.ok(routerSource.split('\n').some(line=>line.includes("path: '"+child) && line.includes("adminSection: '"+item.id+"'")),item.id)
  }
  for(const width of widths){
    await page.setViewportSize({width,height:850})
    if(width<850) { await mobile.click(); assert.ok(await search.evaluate(el=>el===document.activeElement)) }
    await search.fill('不存在的任务')
    assert.equal(await nav.locator('a').count(),0)
    await search.fill('数据分析')
    assert.equal(await nav.locator('a').count(),3)
    assert.ok(await fit())
    if(width===390) await shot('nav-390')
    await page.keyboard.press('Escape')
    if(width<850){
      assert.ok(await mobile.evaluate(el=>el===document.activeElement))
      await mobile.click()
    }
    await search.fill('卡牌数据')
    await page.keyboard.press('Tab')
    await page.keyboard.press('Enter')
    await page.waitForURL('**/admin/operations/cards')
    if(width<850) await mobile.click()
    assert.equal(await nav.locator('[aria-current="page"]').textContent().then(t=>t.trim()),'卡牌数据')
    if(width===1280) await shot('nav-1280')
    await go('/admin')
  }
  const filterBytes=await measure(()=>search.fill('账号'),()=>search.fill(''))
  await page.evaluate(()=>window.qa.actor.permissions=['admin.analytics.read'])
  assert.equal(await nav.locator('nav').count(),2)
  assert.equal(await nav.locator('a').count(),3)
  await go('/admin/users/accounts')
  await page.getByText('当前账号无权查看',{exact:false}).waitFor()
  await page.evaluate(()=>window.qa.actor.permissions=window.qa.permissions.slice())
  assert.deepEqual(await calls(),[])
  assert.equal(await storage(),initial)
  const detail='/admin/users/accounts/person-A?tab=access'
  await go(detail)
  const reason=page.getByPlaceholder('状态变更会写入审计')
  const open=async()=>{ await reason.fill('复核通过'); await btn('禁用账号').click(); await dialog.waitFor() }
  const closed=()=>dialog.waitFor({state:'detached'})
  for(const width of widths){
    await page.setViewportSize({width,height:850})
    await open()
    for(const text of ['同名测试账号','person-A','admin.invalid','复核通过','本地影响摘要']) assert.ok((await dialog.textContent()).includes(text))
    assert.ok(await fit(), 'dialog '+width)
    if(width===390 || width===1280) await shot('confirm-'+width)
    await page.keyboard.press('Escape'); await closed()
    assert.ok(await btn('禁用账号').evaluate(el=>el===document.activeElement))
  }
  const confirmBytes=await measure(open,async()=>{await page.keyboard.press('Escape');await closed()})
  await open()
  await page.evaluate(async()=>{
    const field='[placeholder="状态变更会写入审计"]'
    await window.qa.input(field,'已更改')
    await window.qa.input(field,'复核通过')
  })
  assert.equal(await btn('确认禁用').count(),0)
  await btn('关闭').click()
  await open()
  await go(detail.replace('person-A','person-B'))
  await closed()
  await open()
  assert.ok((await dialog.textContent()).includes('person-B'))
  await page.evaluate(()=>{ const a=window.qa.actor; a.permissionVersion++; a.permissionVersion-- })
  await closed()
  await open()
  await page.evaluate(()=>{ window.qa.endpoint('wss://second.invalid/ws');window.qa.endpoint('wss://admin.invalid/ws') })
  await closed()
  await open()
  await page.evaluate(()=>window.qa.actor.permissions=['admin.accounts.read'])
  await closed()
  assert.equal(await btn('禁用账号').count(),0)
  assert.equal(await btn('设置排位禁赛').count(),0)
  await page.evaluate(()=>window.qa.actor.permissions=window.qa.permissions.slice())
  assert.deepEqual(await calls(),[])
  let attempts=0
  for(const [code,expected] of [[403,'拒绝'],[409,'版本冲突'],[504,'结果未知'],[0,'身份']]){
    await page.evaluate(code=>{window.failure=code},code)
    await open()
    await btn('确认禁用').evaluate(el=>{el.click();el.click()})
    if(code){
      await dialog.getByRole('alert').waitFor()
      assert.ok((await dialog.textContent()).includes(expected))
      assert.equal(await btn('确认禁用').count(),0)
      await btn('关闭').click()
    }
    await closed()
    const list=await calls()
    assert.equal(list.length,++attempts)
    assert.deepEqual(list.at(-1),['person-B',true,'复核通过',8])
  }
  await page.getByText('账号状态已更新并写入审计').waitFor()
  await go('/admin/system/releases')
  await page.locator('.compose textarea').fill('本地预演')
  await btn('1. 预演').click()
  await btn('2. 执行发布').waitFor()
  await page.evaluate(()=>{const a=window.qa.actor; a.permissionVersion++;a.permissionVersion--})
  assert.ok(await btn('2. 执行发布').isDisabled())
  await btn('1. 预演').click()
  await btn('2. 执行发布').click()
  assert.ok((await dialog.textContent()).includes('服务端预览'))
  await page.evaluate(()=>{
    const env=document.querySelector('.compose select')
    for(const v of ['test','staging']){env.value=v;env.dispatchEvent(new Event('change',{bubbles:true}))}
  })
  assert.equal(await btn('确认执行发布').count(),0)
  await btn('关闭').click()
  assert.ok(await btn('2. 执行发布').isDisabled())
  assert.deepEqual((await calls()).slice(attempts),Array(2).fill(['build-A','staging',3,true,'本地预演']))
  assert.equal(await storage(),initial)
  assert.deepEqual(network,[])
  assert.deepEqual(failures,[])
  console.log(JSON.stringify({filterBytes,confirmBytes,widths,paths:paths.length,groups:9,attempts,preview:2,network,failures}))
} finally {
  await browser?.close()
  await server.close()
}