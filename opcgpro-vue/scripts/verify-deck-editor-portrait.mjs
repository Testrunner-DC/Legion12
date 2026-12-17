import fs from 'node:fs'
import path from 'node:path'
import crypto from 'node:crypto'
import { createRequire } from 'node:module'
import { execFileSync } from 'node:child_process'
import { createServer } from 'vite'

const front=path.resolve(import.meta.dirname,'..'),repo=path.dirname(front),assets='D:/L12-assets/published/current'
const out=process.env.L12_E4_OUTPUT || path.join('D:/GPT/Legion12/artifacts/e4-portrait-implementation-20261004',new Date().toISOString().replace(/[:.]/g,'-'))
fs.mkdirSync(out,{recursive:true})
const hash=value=>crypto.createHash('sha256').update(value).digest('hex')
const watched=['src/l12/labTrial.ts','src/l12/site/ProfilePage.vue','src/l12/DeckCostCurve.vue','src/l12/DeckVersionCompare.vue','src/l12/DeckLab.vue','src/l12/deckStatistics.ts','src/App.vue','src/router/index.ts','src/l12/L12DeckEditor.vue','src/l12/deckEditorViewport.ts','src/l12/mobileViewport.ts','src/l12/mobileViewport.css','src/l12/decks.ts','src/l12/site/deckEditorDraft.ts','src/l12/site/PublicDeckContentEditor.vue','src/l12/SingleCardPicker.vue','src/l12/CardChoiceField.vue','src/l12/CardImage.vue','src/l12/site/deckShare.ts','src/l12/GamePage.vue','src/l12/game/GameBoard.vue','src/l12/site/SandboxPage.vue','src/l12/site/SiteShell.vue','src/l12/CardArchive.vue','src/l12/ReplayPage.vue']
const fingerprints=()=>Object.fromEntries(watched.map(f=>[f,hash(fs.readFileSync(path.join(front,f)))]))
watched.push('src/l12/site/siteUiStateScope.ts')
watched.push('src/l12/site/uiSystem.css', 'src/l12/site/GlobalBugFeedback.vue', 'src/l12/site/FriendRequestNotifications.vue', 'src/l12/site/RankedIntegrityNotice.vue')
const {chromium}=createRequire(path.join(front,'package.json'))(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
const report={startedAt:new Date().toISOString(),commit:execFileSync('git',['rev-parse','HEAD'],{cwd:repo,encoding:'utf8'}).trim(),sourceBefore:fingerprints(),profiles:[],keyboards:[],resize:[],extras:[],accounts:[],routeHosts:[],errors:[],failures:[],skipped:[],external:[],apiWrites:[],localStubWrites:[],localTelemetryRequests:[],limitations:['Browser simulation only; actual iOS Safari + WeChat IME is not verified.','Synthetic account and local preset; no production data or network writes.','Owned alternate-art fixture proves selection/persistence, not a real uploaded asset or server grant.','Deferred saves/publications use local route/API stubs; they verify real component guards, not server grant or production writes.','Actual route-host regression uses a synthetic board and unchanged mobile replay block; it is not a full battle/replay acceptance.']}
const entry=`
import {createApp,h} from 'vue'
import {createRouter,createMemoryHistory} from 'vue-router'
import App from '/src/App.vue'
import Editor from '/src/l12/L12DeckEditor.vue'
import Game from '/src/l12/GamePage.vue'
import Sandbox from '/src/l12/site/SandboxPage.vue'
import Profile from '/src/l12/site/ProfilePage.vue'
import {playerApi,rankedApi} from '/src/l12/platform.ts'
import Archive from '/src/l12/CardArchive.vue'
import Replay from '/src/l12/ReplayPage.vue'
import {l12State} from '/src/l12/net.ts'
import {loadOfficialPresetDecks,saveDeck} from '/src/l12/decks.ts'
import {platformState,authState,alternateArtApi,publicDeckApi} from '/src/l12/platform.ts'
import {audioPreferences,syncAudioStore} from '/src/l12/audioPreferences.ts'
import '/src/style.css'
const preset=(await loadOfficialPresetDecks()).find(p=>p.cardIds.length>=40)
platformState.account={id:'e4-acceptance',username:'E4合成账号',role:'player',createdAt:'2026-10-04',publicHistory:false};platformState.token='';authState.verified=false
const featureFixture=new URLSearchParams(location.search).has('features')
alternateArtApi.mine=async()=>featureFixture?[{id:'e4-owned-art',artCode:'E4-OWNED',baseCardId:preset.masterId,displayName:'已授权合成卡面',mediaAssetId:'e4-synthetic',imageUrl:'',thumbnailUrl:'',cardImageId:preset.masterId,active:true,createdAt:'2026-10-04',updatedAt:'2026-10-04'}]:[]
const decks={};for(let i=1;i<=18;i++){const name='E4验收长牌库名 '+String(i).padStart(2,'0');decks[name]={...preset,name,id:'e4-deck-'+i,revision:1,updatedAt:'2026-10-04T00:00:00Z'}}
const first=Object.values(decks)[0];if(featureFixture){first.publicationId='e4-public';first.publicationVersion=1}
publicDeckApi.get=async()=>({id:'e4-public',publicCode:'e4code',ownerId:'e4-acceptance',deck:first,details:{guide:{buildIdea:'合成指南',opening:'',keyCards:'',commonSequence:'',substitutions:''},matchups:[],contentRevision:1}})
publicDeckApi.list=async()=>[await publicDeckApi.get()]
if(!localStorage.getItem('l12-custom-decks-v1:e4-acceptance'))localStorage.setItem('l12-custom-decks-v1:e4-acceptance',JSON.stringify(decks))
const labMode=new URLSearchParams(location.search).has('lab')
if(labMode){
 platformState.account=null
 const saved=await saveDeck({...first,id:undefined,revision:undefined})
 first.id=saved.id
}
if(new URLSearchParams(location.search).has('study')){
 platformState.token='synthetic-study'
 authState.verified=true
 first.revision=2
 window.studyDeck={id:first.id,revision:2,masterId:first.masterId,name:first.name,updatedAt:first.updatedAt,cardIds:first.cardIds,moraleIds:first.moraleIds,specialIds:first.specialIds||[]}
 const line={wins:3,losses:1,games:4,draws:0,firstGames:2,firstWins:2,secondGames:2,secondWins:1}
 const ranked={...line,wins:1,games:2,firstGames:1,firstWins:1,secondGames:1,secondWins:0}
 playerApi.statistics=async range=>({range,overall:line,ranked,masters:[],decks:[{name:'命运之轮',masterName:'测试主宰',masterId:first.masterId,overall:line,ranked}]})
 rankedApi.overview=async()=>{throw Error('未提供合成赛季')}
}
const marker={render:()=>h('main',{id:'e4-returned'},'已返回我的牌库')}
const player=index=>({playerIndex:index,name:'E4合成棋盘 '+index,deckName:'',faction:'otherworld',master:{masterId:preset.masterId,masterName:'E4主宰',hp:8,maxHp:8},libraryCount:20,hand:[],handCount:0,morale:[],field:[[null,null,null],[null,null,null]],graveyard:[],graveyardCount:0,resolving:[],specialZones:{runes:0,trialLevel:0,godPower:[],trials:[]},mulliganDone:true})
const mountBattle=()=>{l12State.game={matchId:'e4-isolated-host',roomCode:'E4',you:0,revision:1,activePlayer:0,firstPlayer:0,diceWinner:0,initiativeRolls:[4,2],phase:'Main',round:2,turnSerial:2,disasterMode:'none',disasterValue:0,prompts:[],effectStack:[],players:[player(0),player(1)],recentEvents:[],legalAttackTargets:{},stateHash:'e4-synthetic'}}
const router=createRouter({history:createMemoryHistory(),routes:[{path:'/deck-editor',component:Editor,meta:{immersive:true,landscapeCanvas:true,editorAdaptiveCanvas:true}},{path:'/decks',component:marker,meta:{immersive:true}},{path:'/decks/:deckId',name:'public-deck-detail',component:marker,meta:{immersive:true}},{path:'/game',component:Game,meta:{immersive:true,landscapeCanvas:true}},{path:'/me',component:Profile},{path:'/sandbox',name:'sandbox',component:Sandbox,meta:{landscapeCanvas:true}},{path:'/cards',component:Archive},{path:'/battle/records/replay/json',name:'json-replay',component:Replay,meta:{immersive:true,replay:true}}]})
await router.push('/deck-editor?deckId='+encodeURIComponent(first.id)+'&returnTo='+encodeURIComponent('/decks?tab=mine'))
createApp(App).use(router).mount('#app');window.__e4={router,audioPreferences,syncAudioStore,platformState,alternateArtApi,publicDeckApi,preset,first,mountBattle,l12State}
`
report.fixtureHash=hash(entry);report.scriptHash=hash(fs.readFileSync(import.meta.filename))
const server=await createServer({root:front,configLoader:'runner',cacheDir:process.env.L12_VITE_CACHE_DIR || 'D:/GPT/Legion12/cache/e4-implementation/vite',server:{host:'127.0.0.1',port:0},plugins:[{name:'e4-isolated-acceptance',resolveId(id){if(id==='/__e4__.js')return id},load(id){if(id==='/__e4__.js')return entry},configureServer(v){v.middlewares.use((req,res,next)=>{if(new URL(req.url||'/','http://fixture').pathname==='/__e4__'){res.setHeader('Content-Type','text/html');res.end('<!doctype html><html lang="zh"><head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover"></head><body><div id="app"></div><script type="module" src="/__e4__.js"></script></body></html>');return}next()})}}]})
let browser
const pause=ms=>new Promise(resolve=>setTimeout(resolve,ms))
function check(value,message){if(!value)throw Error(message)}
async function task(result,name,action){try{result.tasks.push({name,passed:true,value:await action()})}catch(error){if(error.code==='E4_UNSUPPORTED_CAPABILITY'){result.tasks.push({name,passed:null,status:'not-verified',error:error.message});report.skipped.push({profile:result.name,name,error:error.message});report.limitations.push(error.message)}else{result.tasks.push({name,passed:false,error:error.message});report.failures.push({profile:result.name,name,error:error.message})}}}
async function hitTap(locator) {
 await locator.scrollIntoViewIfNeeded()
 check(await locator.evaluate(n=>{const r=n.getBoundingClientRect(),hit=document.elementFromPoint(r.x+r.width/2,r.y+r.height/2);return !!hit&&(hit===n||n.contains(hit))}),'Visible navigation button is covered at its touch point')
 await locator.tap()
}
async function navigationSweep() {
 report.navigation=[]
 for(const [width,height] of [[320,568],[390,844],[768,1024],[667,375],[844,390],[1366,768]])for(const features of [false,true]) {
  const {page,context}=await open(width,height,'medium',features),r={name:'navigation-'+width+'x'+height+'-'+(features?'published':'private'),tasks:[]};report.navigation.push(r)
  const mobile=await page.locator('.deck-mobile-nav button').first().isVisible()
  const outer=(name)=>page.locator('.deck-mobile-nav button').filter({hasText:name})
  const inner=(name)=>page.locator('.workspace-tabs button').filter({hasText:new RegExp('^'+name+'$')})
  const insights=()=>mobile?outer('统计 / 起手'):inner('统计')
  await task(r,'pool-to-stats-has-real-touch-target-and-result',async()=>{await hitTap(insights());check(await page.locator('[data-editor-workspace="stats"]').isVisible(),'Stats button accepted touch but did not reveal statistics');return {mobileNavigation:mobile}})
  await task(r,'stats-to-opening-hand-and-redraw',async()=>{await hitTap(inner('起手'));await hitTap(page.getByRole('button',{name:'重新试抽',exact:true}));check(await page.locator('[data-editor-workspace="hand"]').isVisible(),'Opening hand tab did not reveal content');check(await page.locator('.editor-opening-hand article').count()===6,'Opening hand must show six copies')})
  await task(r,'deep-scroll-and-inner-tab-round-trip',async()=>{const grid=page.locator('.deck-builder-grid');await grid.evaluate(n=>n.scrollTo(0,n.scrollHeight));await hitTap(inner('统计'));check(await page.locator('[data-editor-workspace="stats"]').isVisible(),'Scrolled statistics tab has no result');await hitTap(inner('起手'));check(await page.locator('[data-editor-workspace="hand"]').isVisible(),'Scrolled opening tab has no result')})
  if(mobile)await task(r,'deck-list-to-insights-retains-real-hand-tab',async()=>{await hitTap(outer(/^牌表/));check(await page.locator('.deck-list').isVisible(),'Deck list button has no result');await hitTap(insights());check(await page.locator('[data-editor-workspace="hand"]').isVisible(),'Returning to insights lost selected hand workspace')})
  if(features) {
   await task(r,'published-content-to-insights-restores-statistics',async()=>{await hitTap(mobile?outer('公开内容'):inner('公开内容'));await page.locator('.public-content-editor textarea').first().fill('页签切换保留指南');await page.locator('.public-content-editor textarea').first().blur();await hitTap(insights());check(await page.locator('[data-editor-workspace="stats"]').isVisible(),'Published content kept active after touching statistics/opening entry');check(!await page.locator('.public-content-editor').isVisible(),'Public content remained visible under statistics entry')})
   if(mobile)await task(r,'published-content-via-deck-list-to-insights',async()=>{await hitTap(outer('公开内容'));await hitTap(outer(/^牌表/));await hitTap(insights());check(await page.locator('[data-editor-workspace="stats"]').isVisible(),'Deck-list round trip retained unrelated public workspace')})
   await task(r,'return-to-public-content-retains-unsaved-guide',async()=>{await hitTap(mobile?outer('公开内容'):inner('公开内容'));check(await page.locator('.public-content-editor textarea').first().inputValue()==='页签切换保留指南','Navigation lost unsaved public guide');await hitTap(insights())})
  }
  await task(r,'close-saved-dialog-does-not-block-tab-touch',async()=>{const triggers=page.locator('.mobile-saved-decks-nav-trigger,.mobile-saved-decks-side-trigger');if(!await triggers.first().isVisible()&&!await triggers.last().isVisible())return {desktopInlineSavedList:true};await hitTap(inner('统计'));await hitTap(await visible(page,'.mobile-saved-decks-nav-trigger,.mobile-saved-decks-side-trigger'));await page.getByRole('button',{name:'关闭已保存牌库',exact:true}).tap();check(!await page.locator('.builder-modal-mask').count(),'Closed dialog left a click-blocking mask');await hitTap(insights());check(await page.locator('[data-editor-workspace="stats"]').isVisible(),'Dialog close left statistics entry unresponsive')})
  await task(r,'repeated-touch-navigation-finishes-on-selected-pane',async()=>{for(let i=0;i<3;i++){await hitTap(mobile?outer(/^牌库$/):inner('牌库'));await hitTap(insights());check(await page.locator('[data-editor-workspace="stats"]').isVisible(),'Repeated touches failed to activate statistics');await hitTap(inner('起手'));check(await page.locator('[data-editor-workspace="hand"]').isVisible(),'Repeated touches failed to activate opening hand')}return {roundTrips:3}})
  await shot(page,r.name+'-hand');await context.close()
 }
}
async function geometry(page){return page.evaluate(()=>{
 const rect=n=>{const r=n.getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height}}
 const grid=document.querySelector('.deck-builder-grid'),input=document.querySelector('.deck-builder-topbar input')
 const shell=document.querySelector('.deck-builder-shell')
 return {compatMode:document.compatMode,root:{...document.documentElement.dataset},shell:shell?rect(shell):null,name:input?.value,bodyWidth:document.documentElement.scrollWidth,clientWidth:document.documentElement.clientWidth,grid:grid?{...rect(grid),scrollHeight:grid.scrollHeight,clientHeight:grid.clientHeight,scrollWidth:grid.scrollWidth,clientWidth:grid.clientWidth}:null,portrait:document.querySelector('.portrait-editor')!==null}
})}
async function open(width,height,cardSize='medium',features=false){
 const context=await browser.newContext({viewport:{width,height},hasTouch:true,isMobile:width<1000})
 await context.addInitScript(cardSize=>localStorage.setItem('l12-audio-preferences-v1',JSON.stringify({musicEnabled:false,sfxEnabled:false,mobileLayout:'auto',cardSize,animation:'off'})),cardSize)
 const page=await context.newPage();page.setDefaultTimeout(5000);page.on('pageerror',e=>report.errors.push(e.stack));await page.routeWebSocket(/.*/,ws=>ws.close())
 await page.route('**/*',async route=>{
  const u=new URL(route.request().url()),method=route.request().method()
  if(u.hostname!=='127.0.0.1'){report.external.push(u.origin);return route.abort()}
  if(process.argv.includes('--study') && method==='GET' && u.pathname.startsWith('/api/decks/')){
   const deck=await page.evaluate(()=>window.studyDeck)
   if(u.pathname.endsWith('/summaries')){
    const {id,name,masterId,revision,updatedAt}=deck
    const item={id,name,masterId,revision,updatedAt,publicationId:null,publicationVersion:null,legal:true,legalityReason:null,counts:{main:deck.cardIds.length,uncountedMain:0,morale:deck.moraleIds.length,special:0,bench:0}}
    return route.fulfill({json:{items:[item],total:1,page:1,pageSize:30,generation:1,permissionVersion:1,policyVersion:1,catalogVersion:'A'.repeat(64),facets:{masters:[{masterId,count:1}],legal:1,illegal:0}}})
   }
   const prior={...deck,name:'此前保存版本',revision:1}
   if(u.pathname.endsWith('/history'))return route.fulfill({json:[{name:prior.name,revision:1,updatedAt:prior.updatedAt}]})
   return route.fulfill({json:u.pathname.endsWith('/history/1')?prior:deck})
  }
  if(u.pathname.startsWith('/api/')){if(u.pathname==='/api/telemetry/page-view'&&method==='POST'){report.localTelemetryRequests.push({path:u.pathname,method});return route.fulfill({status:204})}if(!['GET','HEAD'].includes(method)){report.apiWrites.push({path:u.pathname,method});return route.abort()}if(u.pathname.includes('effective-policy'))return route.fulfill({json:{cardRestrictions:[],ranked:{},season:{}}});if(u.pathname==='/api/friends/overview')return route.fulfill({json:{friends:[],requests:[],blocked:[]}});if(u.pathname.includes('notifications'))return route.fulfill({json:{items:[],nextCursor:null}});return route.fulfill({json:[]})}
  if(u.pathname.startsWith('/card-assets/')){const target=path.resolve(assets,decodeURIComponent(u.pathname.slice(13)));if(!target.startsWith(path.resolve(assets)+path.sep)||!fs.existsSync(target))return route.abort();return route.fulfill({path:target})}
  return route.continue()
 })
 await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__e4__'+(process.argv.includes('--study')?'?study=1':process.argv.includes('--deck-lab')?'?lab=1':features?'?features=1':''));await page.locator('.deck-builder-grid').waitFor();await pause(150)
 return {page,context}
}
async function more(page){const button=page.locator('.more-actions-trigger');if(await button.isVisible()&&!await page.locator('.secondary-actions.open').isVisible())await button.tap()}
async function visible(page,selector){const loc=page.locator(selector);for(let i=0;i<await loc.count();i++)if(await loc.nth(i).isVisible())return loc.nth(i);throw Error('No visible '+selector)}
async function shot(page,name){await page.screenshot({path:path.join(out,name+'.png')})}
async function switchAccount(page,id){await page.evaluate(id=>{const p=window.__e4.platformState;p.token='e4-local-token-'+id;p.account={...p.account,id,username:'E4合成 '+id}},id)}
async function currentDraft(page, account) {
  const result = await page.waitForFunction(async id => {
    const { readTransactionalDeckDrafts, transactionalDraftScope } = await import('/src/l12/site/deckEditorDraft.ts')
    return (await readTransactionalDeckDrafts(transactionalDraftScope(id)))[0]?.draft
  }, account)
  return result.jsonValue()
}
async function ownedArtDraft(page) {
  await page.evaluate(() => { window.__e4.platformState.token = 'e4-local-token-e4-acceptance' })
  await page.locator('.catalog-tabs button').first().tap()
  await page.locator('.deck-card').filter({hasText:'E4-OWNED'}).first().locator('.card-image').tap()
  const trigger = page.locator('.alternate-art-selector .choice-open:visible')
  const picker = page.locator('.single-card-picker')
  for (const id of ['e4-owned-art', '', 'e4-owned-art']) {
    await trigger.tap()
    await picker.waitFor()
    check(await picker.locator('.single-card-result-card').count() === 2, 'Only owned and original art allowed')
    await picker.locator('.single-card-result-card[data-choice-id="' + id + '"] .single-card-image').tap()
    await picker.waitFor({state:'hidden'})
    check(await trigger.getAttribute('data-choice-id') === id, 'Art ID changed')
    check(await trigger.evaluate(n => n === document.activeElement), 'Art trigger lost focus')
  }
  await trigger.tap()
  await page.keyboard.press('Escape')
  await trigger.waitFor()
  check(await trigger.getAttribute('data-choice-id') === 'e4-owned-art', 'Cancel changed art')
  if (await page.locator('.mobile-card-detail').isVisible()) await page.getByRole('button',{name:'关闭卡牌详情',exact:true}).tap()
  await more(page)
  await page.getByRole('button',{name:'暂存草稿',exact:true}).tap()
  const draft = await currentDraft(page, 'e4-acceptance')
  check(Object.values(draft.deck.alternateArtSelections).includes('e4-owned-art'), 'Owned art missing from draft')
  if (await page.locator('.secondary-actions.open').isVisible()) await page.locator('.more-actions-trigger').tap()
  return {ownedOptions:1,localDraftOnly:true}
}
async function accountRaces(artOnly=false){
 {
  const {page,context}=await open(390,844,'medium',true),r={name:'account-art-out-of-order',tasks:[]};report.accounts.push(r)
  await task(r,'old-grant-response-never-crosses-account',async()=>{
   await page.evaluate(()=>{window.__grantRequests=[];window.__e4.alternateArtApi.mine=()=>new Promise(resolve=>window.__grantRequests.push({id:window.__e4.platformState.account.id,resolve}))})
   await switchAccount(page,'e4-second')
   await page.waitForFunction(() => window.__grantRequests.length === 1)
   await switchAccount(page,'e4-acceptance')
   await page.waitForFunction(() => window.__grantRequests.length === 2)
   await page.evaluate(()=>{const base={id:'e4-current-art',artCode:'E4-CURRENT',baseCardId:window.__e4.preset.masterId,displayName:'当前授权',cardImageId:window.__e4.preset.masterId,active:true};window.__grantRequests[1].resolve([base]);window.__grantRequests[0].resolve([{...base,id:'e4-stale-art'}])})
   await page.locator('.catalog-tabs button').first().tap();await page.locator('.deck-card').filter({hasText:'E4-CURRENT'}).first().locator('.card-image').tap();await page.locator('.mobile-card-detail .alternate-art-selector .choice-open').tap();const selector=page.locator('.single-card-picker');await selector.waitFor();check(await selector.locator('.single-card-result-card[data-choice-id="e4-current-art"]').count()===1,'Latest account grant missing');check(await selector.locator('.single-card-result-card[data-choice-id="e4-stale-art"]').count()===0,'Stale account grant leaked');await selector.getByRole('button',{name:'关闭',exact:true}).tap();await page.getByRole('button',{name:'关闭卡牌详情',exact:true}).tap()
   await page.evaluate(()=>{window.__e4.alternateArtApi.mine=async()=>[]});await switchAccount(page,'e4-second');await page.locator('.catalog-tabs button').first().tap();await page.locator('.deck-card .card-image').first().tap();check(await page.locator('.mobile-card-detail .alternate-art-selector').count()===0,'New account retains old grants');await page.getByRole('button',{name:'关闭卡牌详情',exact:true}).tap();await more(page);await page.getByRole('button',{name:'暂存草稿',exact:true}).tap();const draft=await currentDraft(page,'e4-second');check(Object.keys(draft.deck.alternateArtSelections??{}).length===0&&draft.baseDeckId===null,'New account draft contains previous identity/art');return {staleGrantRejected:true,secondAccountIsolated:true}
  });await context.close()
 }
 if (artOnly) return
 for(const boundary of ['account','document']){
  const {page,context}=await open(390,844),r={name:'deferred-save-'+boundary,tasks:[]};report.accounts.push(r)
  await task(r,'late-save-does-not-rebind-editor',async()=>{
   let release,startedResolve;const gate=new Promise(resolve=>release=resolve),started=new Promise(resolve=>startedResolve=resolve)
   await page.route('**/api/decks/by-id/**',async route=>{const body=route.request().postDataJSON();report.localStubWrites.push({scenario:r.name,path:new URL(route.request().url()).pathname,method:route.request().method()});startedResolve();await gate;await route.fulfill({json:{...body.deck,revision:2}})})
   await page.evaluate(()=>{window.__e4.platformState.token='e4-local-token-e4-acceptance'});await page.locator('.deck-builder-topbar input').fill('E4延迟保存');await page.getByRole('button',{name:'保存牌库',exact:true}).tap();await Promise.race([started,pause(7000).then(()=>{throw Error('Save did not reach local stub')})])
   if(boundary==='account')await switchAccount(page,'e4-second');else{await more(page);page.once('dialog',d=>d.accept());await page.getByRole('button',{name:'新建牌库',exact:true}).tap()}
   const before={name:await page.locator('.deck-builder-topbar input').inputValue(),notice:await page.locator('.deck-operation-notice').textContent(),route:await page.evaluate(()=>window.__e4.router.currentRoute.value.fullPath)};release();await page.getByRole('button',{name:'保存牌库',exact:true}).waitFor();await pause(60)
   check(await page.locator('.deck-builder-topbar input').inputValue()===before.name,'Late save replaced new name');check(await page.locator('.deck-operation-notice').textContent()===before.notice,'Late save replaced new notice');check(await page.evaluate(()=>window.__e4.router.currentRoute.value.fullPath)===before.route,'Late save replaced route');await more(page);await page.getByRole('button',{name:'暂存草稿',exact:true}).tap();const owner=boundary==='account'?'e4-second':'e4-acceptance';const draft=await page.evaluate(owner=>JSON.parse(localStorage.getItem('l12:deck-editor-draft:v1:account%3A'+owner)),owner);check(draft.baseDeckId===null,'Late save bound old deck ID to new document');return {boundary,before,identityIsolated:true}
  });await context.close()
 }
 {
  const {page,context}=await open(390,844),r={name:'deferred-publication-account',tasks:[]};report.accounts.push(r)
  await task(r,'late-publication-does-not-start-new-account-save',async()=>{
   let writes=0;await page.route('**/api/decks/by-id/**',async route=>{writes++;const body=route.request().postDataJSON();report.localStubWrites.push({scenario:r.name,path:new URL(route.request().url()).pathname,method:route.request().method()});await route.fulfill({json:{...body.deck,revision:2}})})
   await page.evaluate(()=>{window.__e4.platformState.token='e4-local-token-e4-acceptance';window.__publishPending=false;window.__e4.publicDeckApi.publish=async saved=>{window.__publishPending=true;await new Promise(resolve=>window.__resolvePublish=resolve);return{id:'e4-new-public',publicCode:'e4new',deck:{...saved,publicationId:'e4-new-public',publicationVersion:1}}}})
   await more(page);await page.getByRole('button',{name:'公开牌库',exact:true}).tap();await page.waitForFunction(()=>window.__publishPending===true);await switchAccount(page,'e4-second');const before=await page.locator('.deck-operation-notice').textContent();await page.evaluate(()=>window.__resolvePublish());await page.getByRole('button',{name:'保存牌库',exact:true}).waitFor();await pause(60);check(writes===1,'Old publish issued follow-up save under new account');check(await page.locator('.deck-operation-notice').textContent()===before,'Old publication changed new account notice');check(await page.locator('.deck-builder-topbar input').inputValue()==='新牌库','Old publication rebound deck');return {localStubWrites:writes,followUpSaveBlocked:true}
  });await context.close()
 }
 {
  const {page,context}=await open(390,844,'medium',true),r={name:'deferred-public-guide-document',tasks:[]};report.accounts.push(r)
  await task(r,'unmounted-guide-does-not-report-old-save-on-new-deck',async()=>{
   await page.locator('.deck-mobile-nav button').filter({hasText:'公开内容'}).tap();await page.locator('.public-content-editor textarea').first().fill('旧牌库延迟指南');await page.evaluate(()=>{window.__e4.publicDeckApi.updateContent=async(_id,guide,matchups)=>{window.__guidePending=true;await new Promise(resolve=>window.__resolveGuide=resolve);return {guide,matchups,contentRevision:2,contentUpdatedAt:'2026-10-04T00:00:00Z'}}});await page.getByRole('button',{name:'保存公开内容',exact:true}).tap();await page.waitForFunction(()=>window.__guidePending===true);await more(page);page.once('dialog',d=>d.accept());await page.getByRole('button',{name:'新建牌库',exact:true}).tap();const before=await page.locator('.deck-operation-notice').textContent();await page.evaluate(()=>window.__resolveGuide());await pause(80);check(await page.locator('.deck-operation-notice').textContent()===before,'Old guide save emitted success into new deck');check(await page.locator('.deck-builder-topbar input').inputValue()==='新牌库','Old guide rebound new deck');return {oldGuideEmissionRejected:true,serverWrite:false}
  });await context.close()
 }
}
try{
 await server.listen();browser=await chromium.launch({headless:true,channel:'msedge'})
 if (process.argv.includes('--study')) {
  for (const [width,height] of [[1440,900],[390,844]]) {
   const {page,context}=await open(width,height)
   const r={name:'study-'+width,tasks:[]}
   report.extras.push(r)
   const mobile=await page.locator('.deck-mobile-nav').isVisible()
   const name=page.locator('.deck-builder-topbar input').first()
   await task(r,'archived-version-restore-undo',async()=>{
    if(mobile)await page.locator('.deck-mobile-nav button').filter({hasText:/^牌表/}).click()
    check((await name.inputValue()).includes('E4'),'not loaded: '+await page.locator('#deck-feedback').innerText())
    await page.getByText('版本对比',{exact:true}).click()
    await page.locator('.versions select').selectOption('1')
    await page.locator('.versions td').filter({hasText:'此前保存版本'}).waitFor()
    await shot(page,'history-'+width)
    await page.getByText('恢复到基准').click()
    check(await name.inputValue()==='此前保存版本','old version missing')
    await page.locator('.history-tools button').first().click()
    check((await name.inputValue()).includes('E4'),'undo archived version failed')
   })
   await task(r,'lab-to-sandbox',async()=>{
    if(mobile)await page.locator('.deck-mobile-nav button').filter({hasText:'统计 / 起手'}).click()
    await page.locator('.workspace-tabs button').filter({hasText:'起手'}).click()
    await page.locator('.deck-lab .choice-open').last().click()
    const items=page.locator('.single-card-result-card')
    await items.first().waitFor()
    const index=await items.evaluateAll(cards=>cards.findIndex(c=>!window.studyDeck.cardIds.includes(c.dataset.choiceId)))
    await items.nth(index).getByText('选择',{exact:true}).click()
    await page.getByText('A 换 B',{exact:true}).click()
    await name.fill('离开前的原稿')
    await page.getByText('带入测试沙盒',{exact:true}).click()
    await page.locator('#player-label').filter({hasText:'试配副本'}).waitFor()
    check((await page.locator('#player-status').innerText()).includes('符合沙盒构筑规则'),'invalid trial')
    check(await page.evaluate(()=>Object.keys(window.__e4.router.currentRoute.value.query).join()==='lab'),'trial leaked into URL')
    await page.evaluate(()=>window.dispatchEvent(new Event('l12-deck-cache-changed')))
    check((await page.locator('#player-label').innerText()).includes('试配副本'),'trial replaced on cache refresh')
    check((await page.locator('#player-status').innerText()).includes('符合沙盒构筑规则'),'trial unavailable on cache refresh')
    await shot(page,'trial-'+width)
   })
   await task(r,'profile-rates-and-search',async()=>{
    await page.evaluate(()=>window.__e4.router.push('/me'))
    const box=page.locator('.deck-performance')
    await box.waitFor()
    check(await box.locator('strong').innerText()==='75.0%','overall rate')
    await box.getByLabel('仅排位').check()
    check(await box.locator('strong').innerText()==='50.0%','ranked rate')
    await box.locator('input[type=search]').fill('不存在')
    check(await box.locator('.deck-result').count()===0,'irrelevant deck')
    await box.locator('input[type=search]').fill('测试主宰')
    await box.locator('.deck-result').waitFor()
    check(await box.evaluate(el=>el.scrollWidth<=el.clientWidth+1),'deck stats overflow')
    await box.scrollIntoViewIfNeeded()
    await shot(page,'rates-'+width)
   })
   await context.close()
  }
 } else if (process.argv.includes('--deck-lab')) {
  for (const [width,height] of [[1440,900],[390,844]]) {
   const {page,context}=await open(width,height)
   const result={name:'lab-'+width,tasks:[]}
   report.extras.push(result)
   const tools=page.locator('.history-tools')
   const mobile=await page.locator('.deck-mobile-nav').isVisible()
   const deck=async()=>{if(mobile)await page.locator('.deck-mobile-nav button').filter({hasText:/^牌表/}).click()}
   const insights=async()=>{if(mobile)await page.locator('.deck-mobile-nav button').filter({hasText:'统计 / 起手'}).click()}
   const tab=name=>page.locator('.workspace-tabs button').filter({hasText:name}).click()
   const action=name=>tools.getByRole('button',{name,exact:true})
   const version=page.locator('.versions')
   const name=page.locator('.deck-builder-topbar input').first()
   await task(result,'undo-redo-branch-mark-restore',async()=>{
    await deck()
    await page.waitForFunction(()=>document.querySelector('.deck-builder-topbar input')?.value.includes('E4'))
    const original=await name.inputValue()
    check(original.includes('E4'),'fixture did not load: '+original)
    check(await action('撤销').isDisabled(),'load generated history')
    await name.fill('第一版')
    await action('版本对比').click()
    check((await version.innerText()).includes(original),'missing opening name')
    await version.getByText('标记当前版本').click()
    await page.keyboard.press('Escape')
    check(!await version.isVisible(),'Escape did not close comparison')
    await name.fill('第二版')
    await action('撤销').click()
    check(await name.inputValue()==='第一版','undo did not restore name')
    await page.keyboard.press('Control+Shift+z')
    check(await name.inputValue()==='第二版','redo did not restore name')
    await action('版本对比').click()
    await version.getByText('恢复到基准').click()
    check(await name.inputValue()==='第一版','mark restore failed')
    await page.keyboard.press('Control+z')
    check(await name.inputValue()==='第二版','restore not undoable')
    await name.fill('分支')
    check(await action('重做').isDisabled(),'redo survived branch')
   })
   await task(result,'statistics-to-pool',async()=>{
    await insights();await tab('统计/代表')
    await page.locator('.deck-cost-curve button').nth(7).click()
    check(await page.locator('.catalog-filter-bar label').filter({hasText:/^费用/}).locator('select').inputValue()==='7','wrong cost')
    await insights();await tab('统计/代表')
    await page.locator('.deck-cost-curve button').last().click()
    check(await page.locator('.catalog-filter-bar label').filter({hasText:/^费用/}).locator('select').inputValue()==='8+','wrong high cost')
    await insights();await tab('统计/代表')
    await page.locator('.stats-columns .stat-filter').first().click()
    check(await page.locator('.catalog-filter-bar label').filter({hasText:'类型'}).locator('select').inputValue()!=='all','wrong type')
   })
   await task(result,'odds-and-swaps',async()=>{
    await insights();await tab('起手')
    const lab=page.locator('.deck-lab')
    await lab.locator('table').waitFor()
    await lab.locator('.choice-open').last().click()
    const items=page.locator('.single-card-result-card')
    await items.first().waitFor()
    const index=await items.evaluateAll(cards=>cards.findIndex(c=>!window.__e4.preset.cardIds.includes(c.dataset.choiceId)))
    check(index>=0,'no outside card')
    await items.nth(index).getByText('选择',{exact:true}).click()
    await lab.getByText('A 换 B',{exact:true}).click()
    const values=await lab.locator('tbody tr').first().locator('td').allTextContents()
    check(values.length===3&&values[1]!==values[2],'swap odds not updated')
    check(await lab.evaluate(el=>el.scrollWidth<=el.clientWidth+1),'lab overflow')
    await lab.scrollIntoViewIfNeeded()
    await shot(page,'lab-'+width)
    await lab.getByText('应用配比').click()
    await deck()
    await action('版本对比').click()
    check((await version.innerText()).includes('主牌 · '),'swap missing in comparison')
    await version.getByText('关闭').click()
    await action('撤销').click()
    await action('版本对比').click()
    check(!(await version.innerText()).includes('主牌 · '),'swap split over history')
    await version.getByText('关闭').click()
    return values
   })
   await task(result,'save-baseline-and-master-change',async()=>{
    await page.getByRole('button',{name:'保存牌库',exact:true}).click()
    await page.waitForFunction(()=>document.querySelector('#deck-feedback')?.innerText.includes('已保存'))
    await action('版本对比').click()
    await version.locator('select').selectOption('saved')
    check((await version.innerText()).includes('与基准一致'),'wrong saved version')
    await version.getByText('关闭').click()
    if(mobile)await page.locator('.deck-mobile-nav button').filter({hasText:'牌库'}).click()
    else await tab('牌库')
    await page.locator('.catalog-tabs button').first().click()
    const masters=page.locator('.deck-card-grid .deck-card')
    const otherIndex=await masters.evaluateAll(items=>{
      const current=items.find(item=>item.classList.contains('chosen'))?.querySelector('small')?.textContent.split(' · ').pop()
      return items.findIndex(item=>item.querySelector('small').textContent.split(' · ').pop()!==current)
    })
    check(otherIndex>=0,'no different master')
    await masters.nth(otherIndex).locator('.choose-special').click()
    await deck()
    await action('版本对比').click()
    await version.locator('select').selectOption('saved')
    check((await version.innerText()).includes('主宰')&&(await version.innerText()).includes('主牌 · '),'no composite change')
    await version.getByText('关闭').click()
    await action('撤销').click()
    check((await page.locator('#deck-feedback').innerText()).includes('已保存'),'undo did not restore clean status')
    await action('版本对比').click()
    await version.locator('select').selectOption('saved')
    check((await version.innerText()).includes('与基准一致'),'master undo lost edits')
    await version.getByText('关闭').click()
   })
   await task(result,'account-isolation',async()=>{
    await switchAccount(page,'new-owner')
    await page.waitForFunction(()=>document.querySelector('.deck-builder-topbar input')?.value==='新牌库')
    await deck()
    check(await action('撤销').isDisabled()&&await action('重做').isDisabled(),'history crossed accounts')
   })
   await context.close()
  }
 } else if (process.argv.includes('--art-picker')) {
  await accountRaces(true)
  for (const [width,height] of [[320,568],[390,844],[768,1024],[1440,900]]) {
   const {page,context}=await open(width,height,'medium',true)
   const r={name:'art-'+width,tasks:[]}
   report.extras.push(r)
   await task(r,'owned-art-local-draft-preserves-permission',()=>ownedArtDraft(page))
   await context.close()
  }
 } else {
 await navigationSweep()
 if(process.env.L12_E4_NAV_ONLY==='1') {
  if(report.failures.length)throw Error('Navigation sweep failed; see named failing tasks')
 } else {
 const sizes=process.env.L12_E4_QUICK==='1'?[[320,568],[390,844],[768,1024],[844,390],[1920,1080]]:[[320,568],[360,640],[390,844],[430,932],[768,1024],[667,375],[844,390],[1024,768],[1366,768],[1920,1080],[820,1000],[821,1000]]
 for(const [width,height] of sizes)for(const cardSize of (process.env.L12_E4_QUICK==='1'?['medium']:['small','medium','large'])){
  const {page,context}=await open(width,height,cardSize),result={name:width+'x'+height+'-'+cardSize,tasks:[],initial:await geometry(page)};report.profiles.push(result)
  const portrait=width<=820&&height>=width*1.05
  await task(result,'route-policy-and-containment',async()=>{check(result.initial.compatMode==='CSS1Compat','Fixture differs from production standard mode');check(result.initial.portrait===portrait,'Incorrect editor mode');check(result.initial.bodyWidth<=result.initial.clientWidth+1,'Body horizontal overflow');if(portrait){check(result.initial.root.l12Viewport===undefined,'Portrait still rotates');check(result.initial.grid.scrollWidth<=result.initial.grid.clientWidth+1,'Main horizontal overflow');const columns=await page.locator('.deck-card-grid').evaluate(n=>getComputedStyle(n).gridTemplateColumns.split(' ').length);check(columns===(width<600?2:cardSize==='small'?4:cardSize==='large'?2:3),'Portrait card-size preference columns mismatch')}return result.initial})
  await shot(page,result.name+'-baseline')
  if(portrait)await task(result,'pane-round-trip-restores-deep-scroll',async()=>{
   const grid=page.locator('.deck-builder-grid');await grid.evaluate(n=>n.scrollTo(0,Math.min(1000,n.scrollHeight-n.clientHeight)));const poolTop=await grid.evaluate(n=>n.scrollTop);check(poolTop>100,'Fixture not deeply scrolled');await page.locator('.deck-mobile-nav button').filter({hasText:/^牌表/}).tap();await grid.evaluate(n=>n.scrollTo(0,120));const deckTop=await grid.evaluate(n=>n.scrollTop);await page.locator('.deck-mobile-nav button').filter({hasText:/^牌库$/}).tap();await pause(30);check(Math.abs(await grid.evaluate(n=>n.scrollTop)-poolTop)<1,'Returning to pool lost scroll position');await page.locator('.deck-mobile-nav button').filter({hasText:/^牌表/}).tap();await pause(30);check(Math.abs(await grid.evaluate(n=>n.scrollTop)-deckTop)<1,'Returning to deck list lost scroll position');await page.locator('.deck-mobile-nav button').filter({hasText:/^牌库$/}).tap();await grid.evaluate(n=>n.scrollTo(0,0));return {poolTop,deckTop}
  })
  if(portrait)await task(result,'touch-scroll-without-horizontal-drift',async()=>{
   const grid=page.locator('.deck-builder-grid'),before=await grid.evaluate(n=>({top:n.scrollTop,left:n.scrollLeft})),box=await grid.boundingBox(),cdp=await context.newCDPSession(page)
   const x=box.x+box.width*.55,from=box.y+box.height*.85,to=box.y+box.height*.2
   await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x,y:from}]});for(let i=1;i<=8;i++){await cdp.send('Input.dispatchTouchEvent',{type:'touchMove',touchPoints:[{x,y:from+(to-from)*i/8}]});await pause(20)}await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});await pause(120)
   const after=await grid.evaluate(n=>({top:n.scrollTop,left:n.scrollLeft}));check(after.top>before.top+20,'Touch gesture did not scroll content');check(after.left===before.left,'Touch gesture shifted content horizontally');await grid.evaluate(n=>n.scrollTo(0,0));await cdp.detach();return {before,after}
  })
  await task(result,'filter-and-count-controls',async()=>{await page.locator('.catalog-tabs button').nth(1).tap();const q=page.locator('.filter-search input');await q.fill('黑胡子蒂奇');await q.blur();const card=page.locator('.deck-card[data-card-id="S01-0001"]');await card.waitFor();const before=Number(await card.locator('.pool-count-controls strong').textContent());await card.getByRole('button',{name:'增加一张',exact:true}).tap();check(Number(await card.locator('.pool-count-controls strong').textContent())===before+1,'Add mismatch');await card.getByRole('button',{name:'减少一张',exact:true}).tap();check(Number(await card.locator('.pool-count-controls strong').textContent())===before,'Remove mismatch');return {before}})
  await task(result,'detail-and-complete-card-image',async()=>{const card=page.locator('.deck-card[data-card-id="S01-0001"]');const image=card.locator('.card-image img');const values=await image.evaluate(n=>({naturalWidth:n.naturalWidth,naturalHeight:n.naturalHeight,fit:getComputedStyle(n).objectFit,ratio:n.clientWidth/n.clientHeight}));check(values.naturalWidth>0,'Image not decoded');if(portrait)check(values.fit==='contain','Portrait image crops');await card.locator('.card-image').tap();if(await page.locator('.mobile-card-detail').isVisible()){await page.getByRole('button',{name:'关闭卡牌详情',exact:true}).tap()}return values})
  await task(result,'bench-stats-opening-hand-and-extra',async()=>{
   const taskNavigation=await page.locator('.deck-mobile-nav button').first().isVisible()
   const card=page.locator('.deck-card[data-card-id="S01-0001"]');await card.getByRole('button',{name:'加入备选区',exact:true}).tap()
   if(taskNavigation)await page.locator('.deck-mobile-nav button').filter({hasText:/^牌表/}).tap()
   const bench=page.locator('[data-deck-section="bench"]');if(!await bench.locator('.deck-zone-body').isVisible())await bench.locator('header button').tap();check(await bench.locator('.deck-entry-row').count()===1,'Bench entry missing');await bench.getByRole('button',{name:'移出备选区',exact:true}).tap();check(await bench.locator('.deck-entry-row').count()===0,'Bench removal failed')
   if(taskNavigation)await page.locator('.deck-mobile-nav button').filter({hasText:'统计 / 起手'}).tap();else await page.locator('.workspace-tabs button').filter({hasText:'统计'}).tap()
   check(await page.locator('[data-editor-workspace="stats"]').isVisible(),'Stats unreachable');await page.locator('.workspace-tabs button').filter({hasText:'起手'}).tap();await page.getByRole('button',{name:'重新试抽',exact:true}).tap();check(await page.locator('.editor-opening-hand article').count()===6,'Opening hand missing copies')
   if(taskNavigation)await page.locator('.deck-mobile-nav button').filter({hasText:/^牌库$/}).tap();else await page.locator('.workspace-tabs button').filter({hasText:'牌库'}).tap()
   await page.locator('.catalog-tabs button').nth(2).tap();check(await page.locator('.catalog-tabs button').nth(2).getAttribute('class')==='active','Extra tab inaccessible');await page.locator('.catalog-tabs button').nth(1).tap();return {benchRoundTrip:true,handCopies:6,extraTab:true}
  })
  await task(result,'draft-refresh-and-stable-id',async()=>{await page.locator('.deck-builder-topbar input').fill('E4未保存编辑');await page.locator('.deck-builder-topbar input').blur();await more(page);await page.getByRole('button',{name:'暂存草稿',exact:true}).tap();const raw=await page.evaluate(()=>localStorage.getItem('l12:deck-editor-draft:v1:account%3Ae4-acceptance'));check(!!raw,'Draft missing');check(JSON.parse(raw).baseDeckId==='e4-deck-1','Stable ID lost from draft');await page.reload();await page.locator('.deck-builder-grid').waitFor();await more(page);await page.getByRole('button',{name:'恢复草稿',exact:true}).tap();check(await page.locator('.deck-builder-topbar input').inputValue()==='E4未保存编辑','Draft restore mismatch');if(await page.locator('.secondary-actions.open').isVisible())await page.locator('.more-actions-trigger').tap();await page.locator('.deck-builder-topbar input').fill('E4继续未保存编辑');await page.locator('.deck-builder-topbar input').blur();return {localOnly:true}})
  await task(result,'saved-deck-last-item-and-leave-guard',async()=>{const trigger=page.locator('.mobile-saved-decks-nav-trigger,.mobile-saved-decks-side-trigger');if(await trigger.first().isVisible()||await trigger.last().isVisible()){await (await visible(page,'.mobile-saved-decks-nav-trigger,.mobile-saved-decks-side-trigger')).tap();const dialog=page.locator('.mobile-saved-decks-dialog'),box=await dialog.boundingBox();check(box.x>=-1&&box.y>=-1&&box.x+box.width<=width+1&&box.y+box.height<=height+1,'Dialog outside viewport');await page.keyboard.press('Shift+Tab');check(await page.evaluate(()=>document.querySelector('.mobile-saved-decks-dialog')?.contains(document.activeElement)),'Focus escaped modal');await shot(page,result.name+'-saved');const last=page.locator('.mobile-saved-decks-list>button').last();await last.scrollIntoViewIfNeeded();let guarded=false;page.once('dialog',async d=>{guarded=true;await d.dismiss()});await last.tap();check(guarded,'Switch bypasses unsaved guard');check(await page.locator('.deck-builder-topbar input').inputValue()==='E4继续未保存编辑','Declining guard lost edits');await page.getByRole('button',{name:'关闭已保存牌库',exact:true}).tap();return {box,guarded}}return {desktopSavedRows:await page.locator('.saved-list article').count()}})
  await task(result,'return-to-mine',async()=>{page.once('dialog',d=>d.accept());await page.locator('.back-button').tap();await page.locator('#e4-returned').waitFor();const fullPath=await page.evaluate(()=>window.__e4.router.currentRoute.value.fullPath);check(fullPath==='/decks?tab=mine','Return target wrong');return fullPath})
  await context.close()
 }
 await accountRaces()
 for(const model of ['visual-only','visual-offset','layout-resize']){
  const {page,context}=await open(390,844),r={name:model,tasks:[]};report.keyboards.push(r)
  await task(r,'keyboard-blur-does-not-remount-or-rotate',async()=>{
   await page.locator('.deck-builder-topbar input').fill('键盘候选模型');await page.evaluate(()=>{window.__editorNode=document.querySelector('.deck-builder-shell')})
   if(model==='layout-resize')await page.setViewportSize({width:390,height:360});else await page.evaluate(model=>{const original=window.visualViewport;window.__visual=original;const proxy=new Proxy(original,{get(t,k){if(k==='height')return 360;if(k==='offsetTop')return model==='visual-offset'?72:0;const v=Reflect.get(t,k,t);return typeof v==='function'?v.bind(t):v}});Object.defineProperty(window,'visualViewport',{configurable:true,get:()=>proxy});original.dispatchEvent(new Event('resize'))},model)
   await pause(80);await page.locator('.deck-builder-topbar input').blur();await pause(80);r.reduced=await geometry(page);check(r.reduced.portrait,'Keyboard blur changed mode');check(r.reduced.name==='键盘候选模型','Keyboard edit lost');check(await page.evaluate(()=>window.__editorNode===document.querySelector('.deck-builder-shell')),'Editor remounted')
   const top=model==='visual-offset'?72:0;check(Math.abs(r.reduced.shell.y-top)<1&&Math.abs(r.reduced.shell.height-360)<1,'Editor does not follow visible keyboard viewport')
   await page.locator('.mobile-saved-decks-nav-trigger').tap();const modal=await page.locator('.mobile-saved-decks-dialog').boundingBox();check(modal.y>=top-1&&modal.y+modal.height<=top+361,'Modal outside keyboard visual viewport');await shot(page,'keyboard-'+model+'-saved');await page.getByRole('button',{name:'关闭已保存牌库',exact:true}).tap()
   if(model==='layout-resize')await page.setViewportSize({width:390,height:844});else await page.evaluate(()=>{Object.defineProperty(window,'visualViewport',{configurable:true,get:()=>window.__visual});window.__visual.dispatchEvent(new Event('resize'))})
   await pause(80);return {beforeAndAfterSameNode:true,ime:'Not real IME'}
  });await shot(page,'keyboard-'+model);await context.close()
 }
 const {page,context}=await open(390,844),r={name:'resize-and-battle-isolation',tasks:[]};report.resize.push(r)
 await task(r,'continuous-resize-same-editor',async()=>{await page.locator('.deck-builder-topbar input').fill('方向切换保留');await page.locator('.deck-builder-topbar input').blur();await page.evaluate(()=>{window.__editorNode=document.querySelector('.deck-builder-shell')});const observations=[];for(const [width,height] of [[844,390],[819,1000],[820,1000],[821,1000],[820,860],[820,861],[768,1024],[390,844]]){await page.setViewportSize({width,height});await pause(70);const state=await geometry(page);check(state.name==='方向切换保留','Resize lost name');check(state.portrait===(width<=820&&height>=width*1.05),'Live threshold mismatched');check(await page.evaluate(()=>window.__editorNode===document.querySelector('.deck-builder-shell')),'Resize remounted editor');observations.push({width,height,...state})}return observations})
 await task(r,'actual-preference-switch-keeps-editor-instance',async()=>{const observations=[];for(const mobileLayout of ['off','on','auto']){await page.evaluate(mobileLayout=>window.__e4.platformState.account.audioPreferences={...window.__e4.audioPreferences,mobileLayout},mobileLayout);await pause(80);const state=await geometry(page);check(state.portrait===(mobileLayout!=='off'),'Live editor preference ignored');check(state.name==='方向切换保留'&&await page.evaluate(()=>window.__editorNode===document.querySelector('.deck-builder-shell')),'Preference change remounted/lost editor');observations.push({mobileLayout,...state})}return observations})
 await task(r,'game-keeps-original-landscape',async()=>{page.once('dialog',d=>d.accept());await page.evaluate(()=>{window.__e4.mountBattle();return window.__e4.router.push('/game')});await page.locator('.game-page').waitFor();await pause(100);const root=await page.evaluate(()=>({...document.documentElement.dataset}));check(root.l12Viewport==='landscape'&&root.l12Rotated==='true','Battle portrait policy changed');return root});await context.close()
 for(const [width,height] of [[390,844],[1920,1080]]){
  const {page,context}=await open(width,height),r={name:'actual-route-hosts-'+width+'x'+height,tasks:[]};report.routeHosts.push(r)
  await task(r,'editor-leaves-no-policy-on-real-site-shell',async()=>{await page.evaluate(()=>window.__e4.router.push('/cards'));await page.locator('.site-shell .card-archive').waitFor();const root=await page.evaluate(()=>({...document.documentElement.dataset}));check(root.l12EditorPortrait===undefined&&root.l12Viewport===undefined,'Editor viewport leaked into ordinary page');check(await page.locator('.l12-route-surface .site-shell').count()===1,'Ordinary SiteShell missing');return root})
  await task(r,'real-sandbox-host-keeps-landscape',async()=>{await page.evaluate(()=>window.__e4.router.push('/sandbox'));await page.locator('.sandbox-page').waitFor();const root=await page.evaluate(()=>({...document.documentElement.dataset}));check(root.l12Viewport==='landscape'&&root.l12EditorPortrait===undefined,'Sandbox policy changed');return root})
  await task(r,'real-game-and-observer-host-keep-landscape',async()=>{await page.evaluate(()=>{window.__e4.mountBattle();return window.__e4.router.push('/game')});await page.locator('.game-page').waitFor();const observations=[];for(const spectating of [false,true]){await page.evaluate(value=>window.__e4.l12State.spectating=value,spectating);await pause(50);const root=await page.evaluate(()=>({...document.documentElement.dataset}));check(root.l12Viewport==='landscape'&&root.l12EditorPortrait===undefined,'Battle/observer policy changed');check(await page.locator('.l12-landscape-surface .game-page').count()===1,'Real game host not rendered');observations.push({spectating,...root})}return observations})
  if(width<1000)await task(r,'real-replay-retains-existing-mobile-block',async()=>{await page.evaluate(()=>window.__e4.router.push('/battle/records/replay/json'));await page.locator('.replay-mobile-blocked').waitFor();const root=await page.evaluate(()=>({...document.documentElement.dataset}));check(root.l12EditorPortrait===undefined&&root.l12Viewport===undefined,'Editor policy leaked into replay');return {existingBlock:true,root}})
  await context.close()
 }
 {
  const {page,context}=await open(390,844,'medium',true),r={name:'safe-area-and-public-picker-keyboard',tasks:[]};report.extras.push(r)
  await task(r,'browser-safe-area-insets',async()=>{const cdp=await context.newCDPSession(page);try{await cdp.send('Emulation.setSafeAreaInsetsOverride',{insets:{top:47,bottom:34,left:8,right:8}})}catch(cause){if(!cause.message.includes("wasn't found"))throw cause;const unsupported=new Error('Installed Edge does not support safe-area environment override; nonzero notch insets remain unverified, not PASS.');unsupported.code='E4_UNSUPPORTED_CAPABILITY';throw unsupported}await page.locator('.mobile-saved-decks-nav-trigger').tap();const mask=await page.locator('.mobile-saved-decks-mask').evaluate(n=>({top:parseFloat(getComputedStyle(n).paddingTop),bottom:parseFloat(getComputedStyle(n).paddingBottom)}));check(mask.top>=47&&mask.bottom>=34,'Saved dialog ignores safe-area inset');await page.getByRole('button',{name:'关闭已保存牌库',exact:true}).tap();await page.locator('.deck-mobile-nav button').filter({hasText:'公开内容'}).tap();await page.getByRole('button',{name:'添加主宰',exact:true}).tap();await page.locator('.card-picker-trigger').tap();const picker=await page.locator('.single-card-picker-mask').evaluate(n=>({top:parseFloat(getComputedStyle(n).paddingTop),bottom:parseFloat(getComputedStyle(n).paddingBottom)}));check(picker.top>=47&&picker.bottom>=34,'Public picker ignores safe-area inset');await shot(page,'safe-area-public-picker');await page.keyboard.press('Escape');return {insets:{top:47,bottom:34},mask,picker,actualDevice:false}})
  await task(r,'public-picker-follows-offset-keyboard',async()=>{if(!await page.locator('.public-content-editor').isVisible())await page.locator('.deck-mobile-nav button').filter({hasText:'公开内容'}).tap();if(!await page.locator('.card-picker-trigger').count())await page.getByRole('button',{name:'添加主宰',exact:true}).tap();await page.locator('.card-picker-trigger').tap();await page.locator('.single-card-picker input').first().fill('');await page.evaluate(()=>{const original=window.visualViewport;window.__visual=original;const proxy=new Proxy(original,{get(t,k){if(k==='height')return 360;if(k==='offsetTop')return 72;const v=Reflect.get(t,k,t);return typeof v==='function'?v.bind(t):v}});Object.defineProperty(window,'visualViewport',{configurable:true,get:()=>proxy});original.dispatchEvent(new Event('resize'))});await pause(60);const box=await page.locator('.single-card-picker').boundingBox();check(box.y>=72&&box.y+box.height<=432,'Public picker clipped by keyboard visual viewport');await shot(page,'keyboard-public-picker');await page.keyboard.press('Escape');check(await page.locator('.card-picker-trigger').evaluate(n=>n===document.activeElement),'Keyboard picker did not restore focus');return {box,actualIME:false}})
  await context.close()
 }
 for(const [width,height] of [[320,568],[390,844],[768,1024],[1920,1080]]){
  const {page,context}=await open(width,height,'medium',true),r={name:'features-'+width+'x'+height,tasks:[]};report.extras.push(r)
  await task(r,'owned-art-local-draft-preserves-permission',()=>ownedArtDraft(page))
  await task(r,'delete-dialog-safe-and-cancellable',async()=>{await more(page);await page.getByRole('button',{name:'删除牌库',exact:true}).tap();const box=await page.locator('.delete-confirm-dialog').boundingBox();check(box.x>=-1&&box.y>=-1&&box.x+box.width<=width+1&&box.y+box.height<=height+1,'Delete dialog out of bounds');const initialFocus=await page.evaluate(()=>document.activeElement?.textContent?.trim());await page.keyboard.press('Tab');check(await page.evaluate(()=>document.querySelector('.delete-confirm-dialog')?.contains(document.activeElement)),'Delete focus escaped');await page.keyboard.press('Shift+Tab');await shot(page,r.name+'-delete');await page.keyboard.press('Escape');check(!await page.locator('.delete-confirm-dialog').isVisible(),'Escape did not cancel delete');check(initialFocus==='取消','Delete confirmation focuses destructive action first');return {cancelOnly:true,box,initialFocus}})
  await task(r,'generated-deck-image-dialog-safe',async()=>{await more(page);await page.getByRole('button',{name:/生成牌库图|生成中/}).tap();await page.locator('.deck-image-dialog').waitFor({timeout:20000});const box=await page.locator('.deck-image-dialog').boundingBox();check(box.x>=-1&&box.y>=-1&&box.x+box.width<=width+1&&box.y+box.height<=height+1,'Generated image dialog out of bounds');check(await page.locator('.deck-image-dialog img').evaluate(n=>n.naturalWidth>0),'Generated image not decoded');await shot(page,r.name+'-image');await page.keyboard.press('Escape');check(!await page.locator('.deck-image-dialog').isVisible(),'Escape did not close image');return {box,downloaded:false}})
  await task(r,'public-guide-and-unified-picker-reachable',async()=>{if(await page.locator('.deck-mobile-nav button').first().isVisible())await page.locator('.deck-mobile-nav button').filter({hasText:'公开内容'}).tap();else await page.locator('.workspace-tabs button').filter({hasText:'公开内容'}).tap();await page.locator('.public-content-editor textarea').first().fill('E4指南编辑');await page.getByRole('button',{name:'添加主宰',exact:true}).tap();const oldMaster=await page.locator('.card-picker-trigger').textContent();await page.locator('.card-picker-trigger').tap();const box=await page.locator('.single-card-picker').boundingBox();check(box.x>=-1&&box.y>=-1&&box.x+box.width<=width+1&&box.y+box.height<=height+1,'Unified card picker out of bounds');await page.waitForFunction(()=>{const image=document.querySelector('.single-card-image img');return image?.naturalWidth>0});const image=await page.locator('.single-card-image img').first().evaluate(n=>({src:n.currentSrc,width:n.naturalWidth,fit:getComputedStyle(n).objectFit}));await shot(page,r.name+'-picker');await page.locator('.single-card-actions button').filter({hasText:'选择'}).nth(1).tap();await pause(40);check(!await page.locator('.single-card-picker').isVisible(),'Picker did not close after selection');check(await page.locator('.card-picker-trigger').textContent()!==oldMaster,'Fixture did not select a different master');check(await page.locator('.card-picker-trigger').evaluate(n=>n===document.activeElement),'Selecting another master loses focus to parent fallback');check(await page.locator('.public-content-editor textarea').first().inputValue()==='E4指南编辑','Picker lost guide input');check(!image.src.includes('card-back-official'),'Public guide picker uses fallback card-back instead of known master image');return {box,image,writeSubmitted:false,selectionRestoresTriggerFocus:true}})
  await task(r,'public-picker-focus-and-escape',async()=>{
   await page.locator('.card-picker-trigger').tap();await pause(40);const picker=page.locator('.single-card-picker');const initial=await page.evaluate(()=>document.activeElement?.getAttribute('aria-label'));check(initial==='关闭','Picker initially focuses search/keyboard instead of close');
   if(width<=820&&height>=width*1.05){const filters=await page.locator('.single-card-filters').evaluate(n=>{const r=n.getBoundingClientRect();return {horizontalOverflow:n.scrollWidth>n.clientWidth+1,controls:[...n.querySelectorAll('input,select')].map(x=>{const b=x.getBoundingClientRect();return {left:b.left,right:b.right,height:b.height,within:b.left>=r.left-1&&b.right<=r.right+1}})}});check(!filters.horizontalOverflow&&filters.controls.every(x=>x.within&&x.height>=44),'Portrait picker filters require horizontal hunting or undersize controls: '+JSON.stringify(filters))}
   await page.evaluate(()=>{const root=document.querySelector('.single-card-picker');const list=[...root.querySelectorAll('button:not(:disabled),input:not(:disabled),select:not(:disabled),[tabindex="0"]')].filter(n=>n.getClientRects().length);list.at(-1).focus()});await page.keyboard.press('Tab');check(await picker.evaluate(n=>n.contains(document.activeElement)),'Forward Tab escaped picker');
   await page.evaluate(()=>{const root=document.querySelector('.single-card-picker');const list=[...root.querySelectorAll('button:not(:disabled),input:not(:disabled),select:not(:disabled),[tabindex="0"]')].filter(n=>n.getClientRects().length);list[0].focus()});await page.keyboard.press('Shift+Tab');check(await picker.evaluate(n=>n.contains(document.activeElement)),'Backward Tab escaped picker');
   if(width<=820&&height>=width*1.05)check(await page.locator('.deck-builder-grid').evaluate(n=>getComputedStyle(n).overflowY)==='hidden','Picker did not lock background scroll');await page.keyboard.press('Escape');check(!await picker.isVisible(),'Escape did not close public picker');check(await page.locator('.card-picker-trigger').evaluate(n=>n===document.activeElement),'Picker did not restore trigger focus');return {initial,tabTrapped:true,escapeRestoresFocus:true}
  })
  await task(r,'empty-deck-draft-not-cloud-valid',async()=>{await more(page);page.once('dialog',d=>d.accept());await page.getByRole('button',{name:'新建牌库',exact:true}).tap();check(await page.getByRole('button',{name:'保存牌库',exact:true}).isDisabled(),'Empty deck can cloud-save');await more(page);check(await page.getByRole('button',{name:'公开牌库',exact:true}).isDisabled(),'Empty deck can publish');await page.getByRole('button',{name:'暂存草稿',exact:true}).tap();const draft=await page.evaluate(()=>JSON.parse(localStorage.getItem('l12:deck-editor-draft:v1:account%3Ae4-acceptance')));check(draft.deck.cardIds.length===0,'Empty local draft did not save');return {localIncompleteDraft:true,cloudBlocked:true}})
  await context.close()
 }
 }
 }
}catch(error){report.fatal=error.stack;report.failures.push({fatal:error.message})}
finally{
 report.sourceAfter=fingerprints();report.sourcesStable=JSON.stringify(report.sourceBefore)===JSON.stringify(report.sourceAfter);report.completedAt=new Date().toISOString();report.external=[...new Set(report.external)];report.summary={profiles:report.profiles.length,navigationProfiles:report.navigation?.length??0,passed:report.profiles.concat(report.keyboards,report.resize,report.extras,report.accounts,report.routeHosts,report.navigation??[]).flatMap(r=>r.tasks).filter(t=>t.passed).length,failed:report.failures.length,notVerified:report.skipped.length,pageErrors:report.errors.length,apiWrites:report.apiWrites.length,localStubWrites:report.localStubWrites.length,localTelemetryRequests:report.localTelemetryRequests.length,sourcesStable:report.sourcesStable};fs.writeFileSync(path.join(out,'report.json'),JSON.stringify(report,null,2));console.log(JSON.stringify({out,summary:report.summary,fatal:report.fatal||null},null,2));await browser?.close();await server.close();if(report.failures.length||report.errors.length||report.apiWrites.length||!report.sourcesStable)process.exitCode=1
}
