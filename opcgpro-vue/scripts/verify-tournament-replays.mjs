// Called from the guarded tournament acceptance run with a dedicated D/E cache and output.
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createServer } from 'vite'
import { chromium } from 'playwright'

const root = path.resolve(import.meta.dirname, '..')
const { L12_QA_OUT: out, L12_VITE_CACHE_DIR: cacheDir } = process.env
assert.ok(process.env.L12_REPLAY_GUARDED === '1' && [out,cacheDir].every(p=>p && path.isAbsolute(p)))
const base = fs.readFileSync(path.join(root,'scripts/capture-tournament-center-visual.mjs'),'utf8')
const fixture = base.split('const entry = String.raw`')[1].split('const router=createRouter')[0]
const entry = fixture + `
tournament.status='completed'
tournament.phase='completed'
tournament.registrationVisibility='public'
tournament.visibility='public'
const r=tournament.rounds[0]
r.matches.forEach((m,i)=>{m.status='completed';m.result=i%2?'player-b':'player-a'})
r.matches.push(match('m4',4,'p7','巴比伦',null,'轮空',{status:'completed',result:'bye'}))
r.status='completed'
tournament.rounds.unshift({...r,number:2,id:'prev',matches:[match('m5',1,'p4','海潮回声','p6','雨夜守望者',{status:'completed',result:'player-a'})]})
const router=createRouter({history:createMemoryHistory(),routes:[
  {path:'/battle/tournaments/:code',name:'tournament-detail',component:TournamentDetailPage},
  {path:'/battle/tournaments/:code/replays/:matchId',name:'tournament-replay',component:()=>import('/src/l12/ReplayPage.vue')},
  {path:'/records/:matchId',name:'match-replay',component:{template:'<div/>'}}
]})
await router.push('/battle/tournaments/L12-AUTUMN')
await router.isReady()
createApp({render:()=>h('div',{class:'site-shell'},[h('div',{class:'site-content'},[h(RouterView)])])}).use(router).mount('#app')
`
const server=await createServer({root,configLoader:'runner',cacheDir,server:{host:'127.0.0.1',port:0},
  plugins:[{name:'replay-fixture',resolveId(id){if(id==='/fixture.js')return id},load(id){if(id==='/fixture.js')return entry},
    configureServer(s){s.middlewares.use((req,res,next)=>{
      if(req.url!=='/fixture')return next()
      res.setHeader('Content-Type','text/html')
      res.end('<meta charset="utf-8"><div id="app"></div><script type="module" src="/fixture.js"></script>')
    })}}]})
let browser
try {
  await server.listen()
  browser=await chromium.launch({headless:true,channel:'chrome'})
  const page=await browser.newPage({viewport:{width:1440,height:900},serviceWorkers:'block'})
  page.setDefaultTimeout(11000)
  const errors=[]
  page.on('pageerror', e=>{errors.push(e.message);console.log(e.message)})
  let opens=0
  const roundGames=[
    {round:2,table:1,game:1,current:true,matchId:'older'},
    {round:3,table:1,game:1,current:false,matchId:'original'},
    {round:3,table:1,game:2,current:true,matchId:'second'},
    {round:3,table:2,game:1,current:true,matchId:null},
    {round:3,table:3,game:1,current:true,matchId:'other'},
  ]
  await page.route('**/*',async route=>{
    const u=new URL(route.request().url())
    if(u.pathname.endsWith('/replays')) return route.fulfill({json:roundGames})
    if(u.pathname.includes('/replays/')){
      opens++
      const matchId=u.pathname.split('/').pop()
      assert.equal(matchId,'second')
      const Players=['十二军团赛事组','北境观星者'].map((Name,PlayerIndex)=>({Name,PlayerIndex,Hp:8,MaxHp:8,Hand:[],Library:[],Field:[[null,null,null],[null,null,null]]}))
      const state={MatchId:matchId,Players,Phase:'Main',Round:1,ActivePlayer:0,Events:[]}
      return route.fulfill({json:{match:{matchId,commandCount:1,deck0:'',deck1:'',roomCode:'',endedUtc:'2026-12-21T00:00:00Z',player0:Players[0].Name,player1:Players[1].Name},
        items:[{sequence:1,playerIndex:0,revision:1,stateHash:'',accepted:true,command:{type:'authorityProgress'},state}],
        nextCursor:null,totalCommands:1,pageBytes:1024,limit:1,viewerPlayerIndex:-1}})
    }
    if(u.pathname.startsWith('/api/'))return route.fulfill({json:[]})
    return u.hostname==='127.0.0.1'?route.continue():route.abort()
  })
  await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/fixture')
  await page.getByRole('button',{name:'对局回放',exact:true}).click()
  const panel=page.locator('section.archive')
  await panel.getByText('4 局可观看').waitFor()
  assert.equal(opens,0)
  assert.equal(await panel.locator('.links a').count(),4)
  await panel.getByText('轮空，无对局').waitFor()
  await panel.getByText('回放不可用').waitFor()
  await panel.screenshot({path:path.join(out,'archive.png')})
  await panel.locator('select').selectOption('3')
  await panel.locator('input').fill('海潮')
  assert.equal(await panel.locator('.table').count(),1)
  await panel.locator('input').fill('1')
  await panel.getByText('重赛 1').click()
  await page.getByText(/赛事回放 · 观众视角/).waitFor()
  await page.getByRole('button',{name:'返回赛事回放'}).click()
  await panel.getByText('4 局可观看').waitFor()
  assert.equal(await panel.locator('select').inputValue(),'3')
  assert.equal(opens,1)
  assert.deepEqual(errors,[])
  console.log('PASS archive, rematch, bye, expired, round and player search, spectator player and return')
} finally {await browser?.close();await server.close()}
