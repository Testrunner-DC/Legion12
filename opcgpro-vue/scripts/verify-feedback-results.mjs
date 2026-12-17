import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
import { writeFileSync, mkdirSync } from 'node:fs'
import path from 'node:path'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const output = process.env.L12_QA_OUT
const cacheDir = process.env.L12_QA_CACHE
assert(output && cacheDir, 'Run with storage-checked L12_QA_OUT and L12_QA_CACHE')
mkdirSync(output, { recursive: true })
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const fixture = `
import { createApp, h, ref } from 'vue'
import { createRouter, createMemoryHistory } from 'vue-router'
import Feedback from '/src/l12/site/GlobalBugFeedback.vue'
import Report from '/src/l12/site/TournamentReport.vue'
import { feedbackScene, sceneNote, locationQuery, locateFrame } from '/src/l12/site/feedbackScene.ts'
import { tournamentReport, awardCopy } from '/src/l12/site/tournamentReport.ts'
import { openBugFeedbackFromSettings } from '/src/l12/site/bugFeedbackEntry.ts'
import { decodeDeckCode } from '/src/l12/deckCodeCodec.ts'
const router = createRouter({history:createMemoryHistory(),routes:[
 {name:'tournament-detail',path:'/battle/tournaments/:code',component:{}},
 {name:'sandbox',path:'/sandbox',component:{}},
]})
await router.push('/battle/tournaments/A');await router.isReady()
const card = {cardId:'S01-0001', instanceId:'a',name:'合成军团', effectText:'公开效果'}
const secret = {...card,cardId:'hidden-card',hidden:true,name:'绝不外发',instanceId:'b'}
const game = {matchId:'match-fixture', roomCode:'test', revision:19, round:4, phase:'Main', you:0,
 players:[{field:[[card,secret,null]]}],recentEvents:[{sequence:17,text:'公开事件',cards:[card,secret]}]}
const list = {masterId:'S01-0001',cardIds:['S01-0002','S01-0002'],moraleIds:['S01-0003'],specialIds:[]}
const original = {code:'A',name:'测试杯',format:'swiss-cut',status:'completed',registrationVisibility:'public',
 rules:{deckVisibility:'after'}, masterUsage:[{masterId:list.masterId,players:2,advanced:1}],
 participants:[{name:'选手甲',finish:{stage:'final',finalRank:1},awardList:list},
 {name:'选手乙',finish:{stage:'final',finalRank:2}},{name:'未定名次',finish:{stage:'eliminated',fieldSize:4}}],
 rounds:[{number:3,status:'completed',stage:'elimination',matches:[{status:'completed',playerAName:'选手甲',playerBName:'选手乙',result:'player-a',recordedMatchId:'绝不外发'}]}]}
const data=ref(original)
const scene=feedbackScene(game,6,[{step:2,round:2,activePlayer:1}])
Object.defineProperty(navigator,'clipboard',{value:{writeText:async text=>{window.copied=text}}})
window.qa = {
 check:()=>[
   !JSON.stringify(scene).includes('绝不外发'),scene.cards.length===1,
   locationQuery(sceneNote(scene,0,[])).at==='7',locationQuery(sceneNote(scene,17,[])).locate==='event',
   locationQuery(sceneNote(feedbackScene(game),0,[])).at==='19',
   locationQuery(sceneNote(scene,0,[],3)).at==='3',!locationQuery('【定位 · 事件 -3】'),
   locateFrame({state:{Events:[{Sequence:17}]}},'event',17),
   !locateFrame({state:{events:[{sequence:18}]}},'event',17),
   locateFrame({revision:19,accepted:true},'revision',19),
   !locateFrame({revision:19,accepted:false},'revision',19),
   !tournamentReport({...original,status:'running'}),!tournamentReport({...original,registrationVisibility:'staff'}),
   !tournamentReport({...original,rules:{deckVisibility:'private'}}).places[0].list,
   tournamentReport(original).places.length===2,!tournamentReport(original).text.includes('绝不外发'),
   awardCopy(list,1).cardIds!==list.cardIds,
 ],
 decode:()=>decodeDeckCode(window.copied).cardIds,
 revoke:()=>{data.value={...original,participants:original.participants.map(p=>({...p,awardList:undefined}))}},
}
createApp({render:()=>h('main',[h('button',{onClick:()=>openBugFeedbackFromSettings(()=>{},null,null,scene)},'反馈'),
 h(Feedback),h(Report,{code:'A',source:data.value})])}).use(router).mount('#app')
`
const stubs = {
  platform: "export const platformState={account:{id:'owner',username:'合成选手'},token:'local'};export const publicTournamentApi={};export const submitBug=async value=>{window.sent=value;return {id:'test'}}",
  decks: "export const loadDeckCatalog=async()=>[{id:'S01-0001',nameZh:'合成主宰'}]",
  net: "export const l12State={};export const captureBugClientDiagnostic=async()=>({})",
  mobileViewport: "export const landscapeTeleportTarget=()=>document.body",
}
const server = await createServer({root,configLoader:'runner',cacheDir,optimizeDeps:{noDiscovery:true,include:['vue','vue-router']},logLevel:'error',server:{host:'127.0.0.1',port:0},
 plugins:[{name:'report-fixtures',enforce:'pre',
  resolveId(id,importer){
    if(id==='/__exercise.js') return id
    const name=id.split('/').at(-1)
    if(importer && /(?:GlobalBugFeedback|TournamentReport)\.vue/.test(importer) && Object.hasOwn(stubs,name))return '/__stub_'+name+'.js'
  },
  load(id){if(id==='/__exercise.js')return fixture;if(id.startsWith('/__stub_'))return stubs[id.slice(8,-3)]},
  configureServer(vite){vite.middlewares.use((req,res,next)=>{
    if(req.url!=='/__exercise')return next()
    res.setHeader('Content-Type','text/html;charset=utf-8')
    res.end('<meta name="viewport" content="width=device-width"><style>body{background:#0c141e;font:15px Microsoft YaHei,sans-serif}button,textarea,select{font:inherit}</style><div id="app"></div><script type="module" src="/__exercise.js"></script>')
  })}
 }]})
let browser
try {
 await server.listen()
 browser=await chromium.launch({channel:'msedge',headless:true})
 const results=[]
 for(const width of [320,390,1280]){
  const page=await browser.newPage({viewport:{width,height:850}})
  page.setDefaultTimeout(6500)
  const errors=[]
  page.on('pageerror',e=>{console.error(e.message);errors.push(e.message)})
  await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__exercise')
  await page.getByText('赛事战报',{exact:true}).waitFor()
  const checks=await page.evaluate(()=>window.qa.check())
  assert(checks.every(Boolean),JSON.stringify(checks))
  await page.getByText('合成主宰 · 获奖牌库').click()
  await page.getByText(/主宰使用率/).click()
  await page.getByText('复制战报与链接').click()
  assert.match(await page.evaluate(()=>window.copied),/选手甲[\s\S]*晋级1人[\s\S]*report=1/)
  await page.getByText('复制牌库码').click()
  assert.deepEqual(await page.evaluate(()=>window.qa.decode()),['S01-0002','S01-0002'])
  assert.match(await page.locator('a').getAttribute('href'),/sandbox\?award=A&rank=1/)
  assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth))
  await page.screenshot({path:path.join(output,'report-'+width+'.png')})
  await page.evaluate(()=>window.qa.revoke())
  await page.locator('.places a').waitFor({state:'detached'})
  await page.getByText('反馈',{exact:true}).click()
  const modal=page.getByRole('dialog')
  await modal.locator('summary').click()
  await modal.getByRole('checkbox').check()
  await modal.locator('select').first().selectOption('3')
  assert.equal(await modal.getByRole('checkbox').count(),0)
  await modal.locator('select').first().selectOption('0')
  await modal.locator('select').last().selectOption('17')
  await modal.locator('summary').click()
  await modal.getByRole('checkbox').check()
  await modal.locator('textarea').first().fill('实际结果')
  await modal.locator('textarea').nth(1).fill('期望内容')
  assert(await modal.evaluate(el=>el.scrollWidth<=el.clientWidth+1))
  assert(await modal.locator('.quote span').evaluate(el=>el.clientWidth>120))
  await modal.evaluate(el=>{el.scrollTop=0})
  await page.screenshot({path:path.join(output,'feedback-'+width+'.png')})
  await modal.getByText('提交反馈',{exact:true}).click()
  const sent=await page.evaluate(()=>window.sent)
  assert.equal(sent.matchId,'match-fixture')
  assert.match(sent.description,/事件 17[\s\S]*公开效果[\s\S]*实际结果[\s\S]*期望内容/)
  assert(!JSON.stringify(sent).includes('绝不外发'))
  assert.deepEqual(errors,[])
  results.push({width,checks:checks.length,submitted:true,withdrawn:true})
  await page.close()
 }
 writeFileSync(path.join(output,'result.json'),JSON.stringify(results))
 console.log(results)
}finally{await browser?.close();await server.close()}
