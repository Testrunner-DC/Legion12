// Run after L12GeneratedStorage guards and initialization, like verify-director.mjs.
// Synthetic accounts and loopback-only HTTP / WebSocket routes. No live credentials.
import assert from 'node:assert/strict'
import { EventEmitter, once } from 'node:events'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const { L12_QA_OUT: out, L12_VITE_CACHE_DIR: cache } = process.env
assert.ok(process.env.L12_DIRECTOR_GUARDED === '1' && [out, cache].every(p => p && path.isAbsolute(p)))
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const backend = fs.readFileSync(path.join(root, '../服务端WebSocket/TwelveLegions/L12AdminControlPlane.cs'), 'utf8')
const keys = [...backend.matchAll(/\[L12Permission\.\w+\]\s*=\s*"([^"]+)"/g)].map(m => m[1]).sort()
assert.ok(keys.length >= 38)
const entry = `
import { createApp, h } from 'vue'
import { createRouter, createMemoryHistory, RouterView } from 'vue-router'
import Shell from '/src/l12/site/AdminPage.vue'
import Accounts from '/src/l12/site/AdminAccountsPage.vue'
import Watch from '/src/l12/site/PublicWatchPanel.vue'
import { platformState, authState, adminSample } from '/src/l12/platform.ts'
import { connect, l12State } from '/src/l12/net.ts'
import '/src/style.css'

const params = new URLSearchParams(location.search)
const actor = { id:'operator', username:'合成操作者', role:'admin', permissionVersion:1, permissions:${JSON.stringify(keys)} }
if (params.has('reader')) actor.permissions = ['admin.accounts.read']
if (params.has('writer')) actor.permissions = ['admin.accounts.read','admin.accounts.roles.write']
if (params.has('sample')) adminSample.revision = 'offline-sample'
if (params.has('watch')) Object.assign(actor, {role:'player',directorGranted:true})
platformState.account = actor
platformState.token = 'local-fixture'
l12State.endpoint = 'ws://' + location.host + '/ws'
authState.initialized = authState.verified = true
window.fixture = { platformState }
const router = createRouter({history:createMemoryHistory(), routes:[
  {path:'/admin',component:Shell,children:[
    {path:'users/accounts',component:Accounts,meta:{adminSection:'accounts'}},
    {path:'users/accounts/:id',component:{render:()=>null},meta:{adminSection:'accounts'}},
  ]},
  {path:'/me',component:{render:()=>null}}
]})
if (params.has('watch')) {
  localStorage.setItem('l12-auth-token',platformState.token)
  createApp({render:()=>h(Watch,{maintenance:false,ensureConnected:async()=>{await connect();return true}})}).mount('#app')
} else {
  await router.push('/admin/users/accounts')
  createApp({render:()=>h(RouterView)}).use(router).mount('#app')
}
`
const server = await createServer({root,configLoader:'runner',cacheDir:cache,server:{host:'127.0.0.1',port:0,hmr:false},
  plugins:[{name:'director-account-fixture',
    resolveId(id){if(id==='/account-fixture.js')return id},
    load(id){if(id==='/account-fixture.js')return entry},
    configureServer(s){s.middlewares.use((req,res,next)=>{
      if(!req.url.startsWith('/account-fixture?'))return next()
      res.setHeader('Content-Type','text/html;charset=utf-8')
      res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><div id="app"></div><script type="module" src="/account-fixture.js"></script>')
    })}
  }]})
const rows = Array.from({length:18},(_,index)=>({
  id:'p'+index, username:'合成'+index, role:index===0?'admin':'player', disabled:[4,5].includes(index),
  permissionVersion:index===6?undefined:7, permissions:index===0?keys:['sessions.read.own','tournaments.read'],
  directorGranted:index===0||index===5||index>=7, organizerOfTournament:index===2,
  tournamentEligibilityStatus:index===3?'approved':'none',
}))
const queries=[], writes=[], spectate=new EventEmitter(), errors=[]
let conflict=false
async function api(route, url) {
  const q=Object.fromEntries(url.searchParams)
  if(url.pathname.endsWith('/accounts/query')){
    queries.push(q)
    const items=rows.filter(r=>{
      const admin=r.role==='admin', full=admin||r.directorGranted
      const tournament=admin||r.tournamentEligibilityStatus==='approved'
      const own=!full&&(r.organizerOfTournament||tournament)
      const source=admin?'admin':full?'granted':own?'organizer':''
      return (!q.role||q.role===r.role)&&(!q.status||q.status===(r.disabled?'disabled':'active'))
        &&(!q.source||q.source===source)&&(!q.permission||r.permissions.includes(q.permission))
        &&(!q.search||r.username.includes(q.search))
        &&(!q.qualification||{tournament,director:full,organizer:own}[q.qualification])
    })
    const page=Math.min(Number(q.page),Math.max(1,Math.ceil(items.length/10)))
    return route.fulfill({json:{items:items.slice((page-1)*10,page*10),page,pageSize:10,total:items.length,
      activeCount:rows.length,deletedCount:0,permissionKeys:keys}})
  }
  if(url.pathname==='/api/admin/accounts/p1/director' && route.request().method()==='POST'){
    const body=route.request().postDataJSON()
    writes.push(body)
    const row=rows[1]
    if(conflict||row.permissionVersion!==body.expectedPermissionVersion){
      row.permissionVersion++
      return route.fulfill({status:409,json:{message:'账号状态已变化'}})
    }
    row.directorGranted=body.granted
    row.permissionVersion++
    return route.fulfill({json:row})
  }
  errors.push(url.pathname)
  return route.abort()
}

let browser
try{
  await server.listen()
  const origin='http://127.0.0.1:'+server.httpServer.address().port
  browser=await chromium.launch({channel:process.env.L12_BROWSER_CHANNEL||'chrome', headless:true})
  const page=await browser.newPage({viewport:{width:1440,height:900},serviceWorkers:'block'})
  page.setDefaultTimeout(9000)
  page.on('pageerror',e=>{errors.push(e.message);console.error(e.message)})
  await page.route('**/*',route=>{
    const url=new URL(route.request().url())
    if(url.origin!==origin) return route.abort()
    if(url.pathname.startsWith('/api/'))return api(route,url)
    if(url.pathname.startsWith('/card-assets/'))return route.abort()
    return route.continue()
  })
  await page.routeWebSocket(/.*/,socket=>socket.onMessage(raw=>{
    const msg=JSON.parse(raw)
    const send=value=>socket.send(JSON.stringify(value))
    if(msg.type==='hello'){
      send({type:'session',accountId:'operator',sessionId:'fixture',name:'合成操作者'})
      send({type:'recoveryComplete'})
    }
    if(msg.type==='listSpectatableRooms') send({type:'spectatableRooms',requestId:msg.requestId,page:1,total:3,
      rows:['ranked','casual','friendly'].map(mode=>({mode,ticket:mode,round:2,spectators:1,
        players:['玩家甲','玩家乙'].map(name=>({name,masterName:'主宰',masterId:'S01-01M1'}))}))})
    if(msg.type==='spectatePublicRoom')spectate.emit('request',msg)
  }))
  const load=async params=>{await page.goto(origin+'/account-fixture?'+params);await page.locator('.account-row').first().waitFor()}
  const btn=name=>page.getByRole('button',{name,exact:true})
  const show=i=>btn('查看 合成'+i+' p'+i).click()
  const drawer=page.locator('dialog[aria-label="账号管理"]')
  const risk=page.locator('.admin-risk-dialog')
  const reason=drawer.getByLabel('操作理由')
  const close=()=>btn('关闭').click()
  const fit=async label=>assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1 &&
    [...document.querySelectorAll('.accounts-page,.account-row,dialog[open],.management,.filter-form')].every(e=>e.scrollWidth<=e.clientWidth+1)),label)
  const shot=async label=>{await fit(label);await page.screenshot({path:path.join(out,label+'.jpg'),quality:82})}
  const resize=width=>page.setViewportSize({width,height:width<500?844:900})
  await load('desktop')
  await shot('accounts-desktop')
  await show(0)
  assert.match(await drawer.innerText(),/管理员自带[\s\S]*公开好友房[\s\S]*独立授权/)
  assert.equal(await drawer.locator('.director-action').count(),0)
  await drawer.locator('summary').click()
  const names=await drawer.locator('.permissions li').allTextContents()
  assert.equal(names.length,keys.length)
  assert.ok(names.every(text=>/[\u4e00-\u9fff]/.test(text)))
  await close()
  await show(2)
  assert.match(await drawer.innerText(),/仅本人赛事[\s\S]*赛事主办者/)
  await close()
  await show(3)
  assert.match(await drawer.innerText(),/已具备[\s\S]*仅本人赛事[\s\S]*尚未主办/)
  await close()
  await show(4)
  assert.ok(await btn('授予完全导播').isDisabled())
  await close()
  await show(5)
  assert.ok(await btn('撤销完全导播').isEnabled())
  await close()
  await show(6)
  assert.ok(await btn('授予完全导播').isDisabled())
  await close()
  await show(1)
  await drawer.locator('select').selectOption('admin')
  assert.ok(await btn('授予完全导播').isDisabled())
  assert.match(await drawer.innerText(),/无导播资格/)
  await drawer.locator('select').selectOption('player')
  await btn('授予完全导播').click()
  assert.match(await drawer.innerText(),/请填写操作理由/)
  assert.equal(await risk.count(),0)
  assert.equal(await reason.getAttribute('maxlength'),'500')
  await reason.fill('  转播安排  ')
  await btn('授予完全导播').click()
  assert.match(await risk.innerText(),/合成1[\s\S]*转播安排[\s\S]*双方手牌[\s\S]*公开好友房[\s\S]*不能导播本人对局/)
  await btn('取消').click()
  assert.equal(writes.length,0)
  await btn('授予完全导播').click()
  await btn('确认授予').click()
  await btn('撤销完全导播').waitFor()
  assert.deepEqual(writes,[{granted:true,reason:'转播安排',expectedPermissionVersion:7}])
  assert.match(await drawer.innerText(),/独立授权[\s\S]*版本 8/)
  assert.match(await drawer.innerText(),/公开排位、公开休闲和公开好友房/)
  assert.equal(await reason.inputValue(),'')
  await shot('director-granted')
  await close()
  for(const [label,key,value] of [['管理员','role','admin'],['赛事资质','qualification','tournament'],
    ['仅本人赛事','qualification','organizer'],['完全导播','qualification','director']]){
    await btn(label).click()
    await page.locator('.account-row').first().waitFor()
    assert.equal(queries.at(-1)[key],value)
  }
  await btn('下一页').click()
  await page.locator('.account-row').first().waitFor()
  assert.equal(queries.at(-1).page,'2')
  assert.equal(queries.at(-1).qualification,'director')
  await page.locator('.toolbar input').fill('合成')
  await page.locator('.account-row').first().waitFor()
  assert.equal(queries.at(-1).page,'1')
  await btn('更多筛选').click()
  const form=page.locator('.filter-form')
  await form.getByLabel(/^长期身份/).selectOption('player')
  await form.getByLabel(/^导播来源/).selectOption('granted')
  await form.getByLabel(/^账号状态/).selectOption('active')
  await form.getByLabel('查找身份权限').fill('不存在的权限')
  assert.ok(await btn('应用筛选').isDisabled())
  await form.getByLabel('查找身份权限').fill('本人会话')
  assert.equal(await form.locator('select[size] option').count(),3)
  await form.getByLabel('查找身份权限').fill('sessions.read.own')
  await form.locator('select[size]').selectOption('sessions.read.own')
  await shot('account-filters-desktop')
  for(const w of [320,390]){await resize(w);await shot('account-filters-'+w)}
  await btn('应用筛选').click()
  await btn('查看 合成1 p1').waitFor()
  assert.deepEqual(queries.at(-1),{page:'1',pageSize:'10',deleted:'false',search:'合成',role:'player',
    source:'granted',status:'active',qualification:'director',permission:'sessions.read.own'})
  await shot('accounts-mobile')
  await show(1)
  await shot('director-mobile')
  await resize(320)
  await shot('director-small')
  await resize(390)
  await reason.fill('转播结束')
  await btn('撤销完全导播').click()
  await fit('mobile confirmation')
  await btn('确认撤销').click()
  await page.getByText(/已撤销.*已不在当前页/).waitFor()
  assert.deepEqual(writes.at(-1),{granted:false,reason:'转播结束',expectedPermissionVersion:8})
  assert.equal(await btn('查看 合成1 p1').count(),0)
  await load('reader')
  await show(1)
  assert.equal(await drawer.locator('.director-action').count(),0)
  await load('sample')
  assert.equal(queries.at(-1).sampleRevision,'offline-sample')
  await show(1)
  assert.equal(await drawer.locator('.director-action').count(),0)
  await load('writer')
  await show(1)
  await reason.fill('测试冲突')
  await btn('授予完全导播').click()
  conflict=true
  await btn('确认授予').click()
  await risk.getByText(/版本冲突/).waitFor()
  assert.equal(await btn('确认授予').count(),0)
  await close()
  await show(1)
  assert.match(await drawer.innerText(),/版本 10/)
  assert.equal(writes.length,3)
  await page.goto(origin+'/account-fixture?watch')
  const hint=page.getByText(/导播需要桌面布局/)
  await hint.waitFor()
  assert.equal(await btn('导播').count(),0)
  await fit('narrow watch')
  await page.evaluate(()=>Object.assign(window.fixture.platformState.account,{directorGranted:false,tournamentEligibilityStatus:'approved'}))
  await hint.waitFor({state:'detached'})
  await resize(1440)
  assert.equal(await btn('导播').count(),0)
  const friendly={type:'spectatePublicRoom',ticket:'friendly',director:true}
  for (const role of ['player','admin']) {
    if (role==='admin') await page.goto(origin+'/account-fixture?watch')
    await page.evaluate(role=>Object.assign(window.fixture.platformState.account,{
      role,directorGranted:role==='player',tournamentEligibilityStatus:'none',
    }),role)
    await btn('导播').nth(2).waitFor()
    assert.equal(await btn('导播').count(),3)
    const [[request]]=await Promise.all([
      once(spectate,'request',{signal:AbortSignal.timeout(5000)}),
      btn('导播').nth(2).click(),
    ])
    assert.deepEqual(request,friendly)
  }
  assert.deepEqual(errors,[])
  console.log('PASS synthetic account queries, '+keys.length+' named permissions, draft isolation, versioned grant/revoke, conflict, sample, 320/390/1440, public watch gates')
}finally{await browser?.close();await server.close()}
