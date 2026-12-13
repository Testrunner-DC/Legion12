import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const out = process.env.L12_QA_OUT
assert.ok(out && process.env.L12_VITE_CACHE_DIR, 'Set guarded QA and Vite directories before running')
fs.mkdirSync(out, { recursive: true })
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')

const entry = `
import { createApp, h } from 'vue'
import { createRouter, createWebHistory, RouterView } from 'vue-router'
import { adminApi, platformState, authState, tournamentApi } from '/src/l12/platform.ts'
import Workbench from '/src/l12/site/AdminWorkbenchPage.vue'
import Account from '/src/l12/site/AdminAccountDetailPage.vue'
import Audit from '/src/l12/site/AdminAuditPage.vue'
import Governance from '/src/l12/site/AdminMatchGovernancePanel.vue'
import Archive from '/src/l12/site/AdminMatchesPage.vue'
import Integrity from '/src/l12/site/AdminRankedIntegrityPanel.vue'
import Tournaments from '/src/l12/site/AdminTournamentWorkbench.vue'
import '/src/style.css'

const permissions=['admin.accounts.read','admin.matches.read','admin.audit.read','admin.runtime.read','releases.runtime.read',
  'admin.match-governance.read','tournaments.read','tournaments.manage']
platformState.account={id:'demo',username:'演示',role:'admin',permissions:[...permissions],permissionVersion:1}
platformState.token='fixture'
authState.verified=authState.initialized=true
const router=createRouter({history:createWebHistory(),routes:[
  {path:'/admin',component:Workbench},
  {path:'/admin/users/:section',component:{render:()=>null}},
  {path:'/admin/users/accounts/:accountId',component:Account},
  {path:'/admin/system/audit',component:Audit},
  {path:'/admin/system/releases',component:{render:()=>null}},
  {path:'/admin/matches/governance',component:Governance},
  {path:'/admin/matches/archive/:matchId?',component:Archive},
  {path:'/admin/matches/integrity',component:Integrity},
  {path:'/admin/matches/tournaments',component:Tournaments,props:{adminMode:true,embedded:true}},
]})
const date='2026-12-12T00:10:00Z'
const audit={actorId:'A',actorName:'操作员甲',action:'ranked-ban-set',category:'account',target:'account:B',outcome:'succeeded',reason:'仅在抽屉显示',createdAt:date}
const match=i=>({matchId:'m'+i,startedUtc:date,status:'completed',commandCount:1,players:[],
  modeId:i===1?'ranked':i===2?'tournament':'casual',durationSeconds:i<=2?60:3600})
window.calls=[]
window.qa={go:path=>router.push(path),state:platformState,restore:()=>platformState.account.permissions=[...permissions]}
window.fetch=async (input,init)=>{
  const url=new URL(input,location.origin)
  const q=Object.fromEntries(url.searchParams)
  window.calls.push({path:url.pathname,...q})
  const reply=(body,status=200)=>new Response(JSON.stringify(body),{status})
  if(url.pathname.includes('/data/'))return reply([])
  if(url.pathname.endsWith('/audit')){
    if(window.failure){window.failure=false;return reply({message:'合成读取失败'},400)}
    if(q.eventId==='missing')return reply({items:[]})
    if(q.actorId==='slow')await new Promise(resolve=>setTimeout(resolve,300))
    if(q.actorId==='legacy')return reply([audit])
    const id=q.eventId||q.actorId|| (q.after?'older':'first')
    return reply({items:[{...audit,id,actorName:q.actorId||audit.actorName,actorId:q.actorId||'A'}],nextCursor:q.after||q.eventId?null:'after-1'})
  }
  if(url.pathname.includes('match-governance')){
    const i=q.after?2:1
    return reply({items:[{id:'gov'+i,matchId:'m'+i,modeId:'ranked',requesterName:'申请人'+i,responderName:'对手',roomCode:'room',history:[],requestedAt:date,status:'accepted',adminStatus:'new'}],nextCursor:q.after?null:'after-1'})
  }
  if(url.pathname.endsWith('integrity-audits'))return reply({items:[]})
  return reply({items:[]})
}
adminApi.workbenchSummary=async()=>({sampledAt:date,pending:[],anomalies:[{id:'runtime',label:'服务运行状态',path:'/admin?runtime=1'}],
  recentActivities:[{label:'处理',id:'event-42',path:'/admin/system/audit?eventId=event-42',occurredAt:date}]})
adminApi.runtimeStatus=async()=>({observedAt:date,activeGameCount:3,onlineAccountCount:4,httpPerformance:{withinBudget:false,budgetFailures:['响应过慢'],sampleCount:80,windowSeconds:60,p95LatencyBand:'300 ms'}})
adminApi.account=async id=>({id,username:'对象乙',role:'player'})
adminApi.matches=async q=>({items:Array.from({length:q.cursor?2:50},(_,i)=>match((q.cursor?51:1)+i)),total:52,nextCursor:q.cursor?null:'cursor'})
adminApi.match=async id=>({summary:match(Number(id.slice(1))),coverage:{},participants:[]})
tournamentApi.list=async()=>({platformVersion:1,items:[{id:'t1',name:'测试赛事',code:'CODE',status:'completed',version:1,
  participants:[],referees:[],rounds:[{number:2,matches:[{id:'x1',table:4,playerAName:'甲',playerBName:'乙',recordedMatchId:'m3',result:'player-b',
  events:[{recordedMatchId:'m2',result:'player-a'}]}]}]}]})
const app=createApp({render:()=>h(RouterView)})
app.use(router)
await router.isReady()
app.mount('#app')
`

const server = await createServer({ root, configLoader: 'runner', cacheDir: process.env.L12_VITE_CACHE_DIR,
  server: { host: '127.0.0.1', port: 0 }, plugins: [{
    name: 'admin-history-fixture', enforce: 'pre',
    resolveId(id) {
      if (id === '/__admin_history__.js') return id
    },
    load(id) {
      if (id === '/__admin_history__.js') return entry
    },
    configureServer(vite) { vite.middlewares.use((req, res, next) => {
      if (!/^\/admin(?:\/|\?|$)/.test(req.url)) return next()
      res.setHeader('Content-Type', 'text/html')
      res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><link rel="icon" href="data:,"><div id="app"></div><script type="module" src="/__admin_history__.js"></script>')
    }) },
  }] })
let browser
const errors = []
const results = []
try {
  await server.listen()
  browser = await chromium.launch({ headless: true, channel: 'msedge' })
  const page = await browser.newPage()
  page.setDefaultTimeout(8000)
  page.on('pageerror', error => { errors.push(error.message); console.error(error.message) })
  page.on('console', message => { if (message.type() === 'error') console.error(message.text().slice(0, 300)) })
  const go = path => page.evaluate(path => window.qa.go(path), path)
  const button = name => page.getByRole('button', { name, exact: true })
  const wait = text => page.getByText(text, { exact: false }).first().waitFor()
  const click = text => button(text).click()
  const audits = () => page.evaluate(() => window.calls.filter(q => q.path.endsWith('/audit')))
  async function layout(name) {
    for (const width of [320, 390, 1280]) {
      await page.setViewportSize({ width, height: 850 })
      const overflow = await page.evaluate(() => [document.documentElement, ...document.querySelectorAll('dialog[open]')]
        .map(el => el.scrollWidth - el.clientWidth))
      assert.ok(overflow.every(value => value <= 1), name + ' overflow ' + width + ' ' + overflow)
      if (width !== 320 && !process.env.L12_QA_COMPACT) await page.screenshot({ path: path.join(out, name + '-' + width + '.png') })
    }
    results.push(name)
  }
  await page.goto('http://127.0.0.1:' + server.httpServer.address().port + '/admin')
  await page.getByText('服务运行状态').click()
  await wait('响应过慢')
  await layout('runtime')
  await page.keyboard.press('Escape')
  await page.locator('dialog').waitFor({ state: 'detached' })
  await page.evaluate(() => { window.qa.state.account.permissions = ['admin.runtime.read'] })
  await go('/admin?runtime=1')
  await wait('无运行状态读取权限')
  await page.keyboard.press('Escape')
  await page.locator('dialog').waitFor({ state: 'detached' })
  await page.evaluate(() => window.qa.restore())
  await page.locator('.activity-list a').click()
  await wait('指定审计记录')
  await page.locator('.entry').click()
  await wait('仅在抽屉显示')
  assert.equal((await audits()).at(-1).eventId, 'event-42')
  await layout('audit-drawer')
  await page.keyboard.press('Escape')
  await go('/admin/system/audit?eventId=missing')
  await wait('未找到该审计记录')
  assert.equal(await page.locator('.entry').count(), 0)
  const before = (await audits()).length
  await go('/admin/users/accounts/B?tab=audit')
  await wait('操作员甲')
  await wait('设置排位禁赛')
  assert.equal((await audits()).length, before + 1)
  assert.equal((await audits()).at(-1).targetAccountId, 'B')
  assert.equal(await page.getByText('仅在抽屉显示').count(), 0)
  await layout('account')
  await click('下一页')
  await wait('已到末尾')
  assert.equal((await audits()).at(-1).after, 'after-1')
  await click('该账号执行的操作')
  await wait('还有更多')
  const actor = (await audits()).at(-1)
  assert.ok(actor.actorId === 'B' && !actor.after && !actor.targetAccountId)
  await page.evaluate(() => { window.qa.state.account.permissions = ['admin.accounts.read'] })
  await wait('没有读取权限')
  const blocked = (await audits()).length
  assert.ok(await button('涉及该账号的处理').isDisabled())
  assert.equal((await audits()).length, blocked)
  assert.equal(await page.locator('.entry').count(), 0)
  await page.evaluate(() => window.qa.restore())
  await go('/admin/system/audit')
  await wait('还有更多')
  await page.evaluate(() => { window.failure = true })
  await click('下一页')
  await wait('合成读取失败')
  assert.equal(await page.locator('.entry').count(), 0)
  await click('重试')
  await wait('已到末尾')
  assert.equal((await audits()).at(-1).after, 'after-1')
  const actorInput = page.getByPlaceholder('操作者 ID')
  for (const value of ['legacy', 'slow', 'latest']) {
    await click('高级筛选')
    await actorInput.fill(value)
    await actorInput.press('Enter')
    if (value === 'legacy') await wait('未返回有效的分页结果')
  }
  await wait('latest')
  await page.waitForTimeout(380)
  assert.match(await page.locator('.entry').innerText(), /latest/)
  await layout('audit')
  await go('/admin/matches/governance')
  await page.locator('.filters input').fill('保留筛选')
  await click('查询')
  await click('下一页')
  await wait('申请人2')
  await layout('governance')
  await click('查看申请')
  await page.getByRole('link', { name: '完整性审计' }).click()
  await wait('未找到符合条件的指定排位对局')
  assert.doesNotMatch(decodeURI(page.url()), /保留筛选/)
  const exact = await page.evaluate(() => window.calls.findLast(q => q.path.endsWith('integrity-audits')))
  assert.ok(exact.matchId === 'm2' && !exact.reviewOnly)
  await layout('integrity')
  await page.goBack()
  await wait('申请人2')
  assert.equal(await page.locator('.filters input').inputValue(), '保留筛选')
  assert.equal(await page.locator('.marked').count(), 1)
  await click('查看申请')
  await page.getByRole('link', { name: '赛事桌次' }).click()
  await wait('第 2 轮 · 桌 4')
  await wait('A 方获胜')
  assert.equal(await page.locator('.registry').count(), 0)
  await layout('table')
  await go('/admin/matches/tournaments?matchId=unknown')
  await wait('未找到关联桌次')
  await go('/admin/matches/archive')
  await wait('已加载 50 条')
  assert.match(await page.locator('.metric-strip').innerText(), /1:00/)
  await click('下一页')
  await page.locator('.match-row').nth(3).click()
  await wait('m14')
  await page.getByRole('link', { name: '完整性审计' }).click()
  await wait('指定对局')
  await page.goBack()
  await page.locator('.match-row.selected').waitFor()
  assert.match(await page.locator('.match-row.selected').innerText(), /m14/)
  await click('加载更早记录')
  await wait('已加载 52 条')
  await page.locator('.match-row').nth(1).click()
  await page.getByRole('link', { name: '完整性审计' }).click()
  await wait('指定对局')
  await page.goBack()
  await wait('从第 6 页恢复')
  assert.match(await page.locator('.match-row.selected').innerText(), /m52/)
  assert.equal(await page.locator('.metric-strip').count(), 0)
  await layout('archive')
  await go('/admin/matches/governance')
  await page.locator('.filters input').fill('不可跨账号')
  await click('查询')
  await click('下一页')
  await click('查看申请')
  await page.getByRole('link', { name: '完整性审计' }).click()
  await page.evaluate(() => { window.qa.state.account.id = 'other' })
  await page.goBack()
  await wait('申请人1')
  assert.equal(await page.locator('.filters input').inputValue(), '')
  assert.deepEqual(errors, [])
  fs.writeFileSync(path.join(out, 'history.json'), JSON.stringify({ results, errors, widths: [320,390,1280] }))
  console.log('Admin history navigation, scope, permissions, local returns and drawer checks passed', results)
} finally { await browser?.close(); await server.close() }
