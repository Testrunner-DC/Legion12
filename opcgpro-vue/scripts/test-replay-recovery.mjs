import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import vm from 'node:vm'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
const here=path.dirname(fileURLToPath(import.meta.url))
const root=process.env.L12_REPLAY_SOURCE_ROOT || path.resolve(here,'../src/l12')
const require=createRequire(process.env.L12_REPLAY_TOOLING_PACKAGE || path.resolve(here,'../package.json'))
const ts=require('typescript'),vue=require('vue')
const results=[]
async function test(name,run){try{await run();results.push({name,passed:true})}catch(error){results.push({name,passed:false,error:error.stack})}}
function source(name){return fs.readFileSync(path.join(root,name),'utf8')}
async function module(name){return import('data:text/javascript;base64,'+Buffer.from(ts.transpileModule(source(name),{compilerOptions:{module:ts.ModuleKind.ESNext,target:ts.ScriptTarget.ES2022}}).outputText).toString('base64'))}
const model=await module('replayModel.ts')
const key=(name,camel)=>camel?name[0].toLowerCase()+name.slice(1):name
function state(step=0,camel=false,god=true,tapped=false){
 const player=owner=>Object.fromEntries(Object.entries({PlayerIndex:owner,Name:'public-'+owner,Faction:'olympus',MasterId:'MASTER-'+owner,Hp:8,MaxHp:8,Library:[],Hand:[],MoraleDeck:[],Morale:[Object.fromEntries(Object.entries({InstanceId:'resource-'+owner,CardId:'MORALE',IsGodPower:god,Tapped:tapped,CannotUntapAtNextReset:true,CannotUntapUntilRound:4}).map(([k,v])=>[key(k,camel),v]))],Field:[[null,null,null],[null,null,null]],SpecialZones:{},Graveyard:[]}).map(([k,v])=>[key(k,camel),v]))
 return Object.fromEntries(Object.entries({MatchId:'synthetic-only',Phase:'Main',Round:Math.floor(step/4)+1,ActivePlayer:step%2,Players:[player(0),player(1)],Events:[]}).map(([k,v])=>[key(k,camel),v]))
}
const command=(step,raw=state(step))=>({sequence:step+1,receivedUtc:'2026-10-16T00:00:00Z',playerIndex:0,command:{type:'passPriority'},accepted:true,revision:step+1,stateHash:'hash-'+step,state:raw})
const detail=commands=>({match:{matchId:'synthetic-only',player0:'A',player1:'B',commandCount:commands.length},viewerPlayerIndex:0,commands})
for(const camel of [false,true])for(const god of [false,true])for(const tapped of [false,true])for(const owner of [0,1]){
 await test(`resource/${camel}/${god}/${tapped}/${owner}`,()=>{
  const input=detail([command(0,state(0,camel,god,tapped))]),before=JSON.stringify(input)
  const resource=model.replayGameAt(input,0).players[owner].morale[0]
  assert.equal(Boolean(resource.isGodPower),god);assert.equal(resource.tapped,tapped)
  assert.equal(resource.cannotUntapAtNextReset,true);assert.equal(resource.cannotUntapUntilRound,4)
  assert.equal(JSON.stringify(input),before)
 })
}
for(const camel of [false,true])await test(`movement origin replay mapping/${camel?'camel':'pascal'}`,()=>{
 const raw=state(0,camel),event=Object.fromEntries(Object.entries({Sequence:7,Type:'discard',PlayerIndex:1,Text:'公开弃置',OriginZone:'hand',Cards:[]}).map(([k,v])=>[key(k,camel),v]))
 raw[key('Events',camel)]=[event]
 const input=detail([command(0,raw)]),before=JSON.stringify(input)
 const movement=model.replayGameAt(input,0).recentEvents[0]
 assert.equal(movement.originZone,'hand')
 assert.equal(JSON.stringify(input),before)
})
await test('legacy replay event keeps missing movement origin undefined',()=>{
 const raw=state(),event={Sequence:8,Type:'discard',PlayerIndex:1,Text:'历史公开弃置',Cards:[]}
 raw.Events=[event]
 assert.equal(model.replayGameAt(detail([command(0,raw)]),0).recentEvents[0].originZone,undefined)
})
const pageSource=source('ReplayPage.vue'),script=pageSource.match(/<script setup[^>]*>([\s\S]*?)<\/script>/)[1]
const ast=ts.createSourceFile('ReplayPage.ts',script,ts.ScriptTarget.Latest,true,ts.ScriptKind.TS)
const functions=names=>ast.statements.filter(n=>ts.isFunctionDeclaration(n)&&names.includes(n.name?.text)).map(n=>n.getText(ast)).join('\n')
for(const [speed,expected]of[[1,3000],[2,1500],[3,1000]])await test(`actual timer/${speed}`,()=>{
 const delays=[],context={playing:{value:true},playbackGeneration:1,playbackSpeed:{value:speed},timer:null,window:{setTimeout:(fn,delay)=>{delays.push(delay);return 1}},Math}
 vm.createContext(context);vm.runInContext(ts.transpileModule(functions(['schedulePlaybackAdvance']),{compilerOptions:{target:ts.ScriptTarget.ES2022}}).outputText,context)
 vm.runInContext('schedulePlaybackAdvance(1)',context);assert.equal(delays[0],expected)
})
if(process.argv.includes('--baseline')){
 await test('actual legacy continuation clears recovered page error',async()=>{
  class RequestError extends Error{constructor(){super('synthetic503');this.status=503;this.code='storage_unavailable'}}
  const e={Error,PlatformRequestError:RequestError,isAdminReplay:{value:true},detail:{value:{commands:Array(2).fill({})}},replayNextCursor:{value:'p1'},loadingReplayPage:{value:false},replayTotalCommands:{value:4},disposed:false,route:{params:{matchId:'synthetic-only'}},error:{value:''},indexError:{value:''},playing:{value:true},playbackGeneration:1,timer:null,window:{clearTimeout(){}},adminApi:{replayPage:async()=>{throw new RequestError()}}}
  vm.createContext(e);vm.runInContext(ts.transpileModule(functions(['ensureReplayStepLoaded','stop','clearPlaybackTimer']),{}).outputText,e)
  await vm.runInContext('ensureReplayStepLoaded(2)',e)
  e.adminApi.replayPage=async()=>({items:[{}],nextCursor:null,totalCommands:3})
  await vm.runInContext('ensureReplayStepLoaded(2)',e);assert.equal(e.error.value,'')
 })
}else{
 const {ReplayArchiveLoader,classifyReplayReadFailure}=await module('replayArchiveLoader.ts')
 const index=await module('replayIndex.ts')
 const {locateFrame}=await module('site/feedbackScene.ts')
 class RequestError extends Error{constructor(status,code,retryAfterMs=0){super('synthetic-'+code);Object.assign(this,{status,code,retryAfterMs})}}
 const total=16,all=Array.from({length:total},(_,i)=>command(i))
 const makePage=(n,commands=all)=>({items:commands.slice(n*2,n*2+2),totalCommands:commands.length,nextCursor:(n+1)*2<commands.length?'p'+(n+1):null,pageBytes:500})
 const pageNumber=cursor=>cursor===undefined?0:Number(cursor.slice(1))
 const deferred=()=>{let resolve,reject;const promise=new Promise((a,b)=>{resolve=a;reject=b});return{promise,resolve,reject}}
 const flush=async()=>{for(let i=0;i<12;i++)await Promise.resolve();await vue.nextTick()}
 const create=(read,options={})=>new ReplayArchiveLoader(read,{matchId:'synthetic-only',sleep:async()=>{},...options})
 for(const [status,code,terminal,denied] of [[0,'network_error',false,false],[0,'request_timeout',false,false],[503,'storage_unavailable',false,false],[409,'storage_conflict',false,false],[429,'rate_limited',false,false],[409,'replay_incompatible',true,false],[410,'sandbox_replay_expired',true,false],[401,'unauthorized',true,true],[403,'forbidden',true,true],[0,'stale_session',true,true]])await test(`classification/${status}/${code}`,()=>{
  const issue=classifyReplayReadFailure(new RequestError(status,code));assert.equal(issue.terminal,terminal);assert.equal(issue.denied,denied)
 })
 await test('concurrent requests share one cursor read and retry without duplicate frames',async()=>{
  const wait=deferred();let calls=0,indexCalls=0
  const loader=create(async()=>{calls++;return wait.promise},{onPage:()=>indexCalls++});loader.seed(makePage(0))
  try{
   const a=loader.ensure(2),b=loader.ensure(2);await flush();assert.equal(calls,1)
   wait.resolve(makePage(1));assert.equal(await a,true);assert.equal(await b,true)
   assert.equal(loader.indexedSteps,4);assert.equal(indexCalls,2)
  }finally{loader.dispose()}
 })
 await test('503 recovery keeps same cursor and existing frame, then clears issue',async()=>{
  let calls=0;const cursors=[]
  const loader=create(async cursor=>{cursors.push(cursor);if(++calls===1)throw new RequestError(503,'storage_unavailable');return makePage(1)})
  loader.seed(makePage(0));const before=loader.commandAt(0)
  try{assert.equal(await loader.ensure(2),true);assert.equal(calls,2);assert.deepEqual(cursors,['p1','p1']);assert.equal(loader.issue,null);assert.equal(loader.commandAt(0),before);assert.equal(loader.indexedSteps,4)}finally{loader.dispose()}
 })
 await test('exhausted transient recovery retains frames and manual retry resumes',async()=>{
  let failing=true,calls=0;const loader=create(async()=>{calls++;if(failing)throw new RequestError(503,'storage_unavailable');return makePage(1)})
  loader.seed(makePage(0))
  try{assert.equal(await loader.ensure(2),false);assert.equal(calls,3);assert(loader.commandAt(0));assert.equal(loader.issue.terminal,false)
   failing=false;assert.equal(await loader.ensure(2,true),true);assert.equal(loader.issue,null);assert.equal(calls,4)
  }finally{loader.dispose()}
 })
 await test('429 never auto-retries and respects Retry-After on explicit retry',async()=>{
  let now=0,calls=0;const loader=create(async()=>{calls++;throw new RequestError(429,'rate_limited',5000)},{now:()=>now})
  loader.seed(makePage(0))
  try{await loader.ensure(2);assert.equal(calls,1);await loader.ensure(2,true);assert.equal(calls,1);assert(loader.issue)
   now=5001;await loader.ensure(2,true);assert.equal(calls,2)
  }finally{loader.dispose()}
 })
 await test('denied response clears private cache and aborts pending reads',async()=>{
  let signal;const loader=create(async(_cursor,s)=>{signal=s;throw new RequestError(403,'forbidden')});loader.seed(makePage(0))
  try{await loader.ensure(2);assert.equal(loader.cachedPages,0);assert.equal(loader.commandAt(0),undefined);assert(signal.aborted);assert.equal(loader.issue.denied,true);assert.equal(await loader.ensure(0,true),false)}finally{loader.dispose()}
 })
 for(const corrupt of ['total','duplicate-sequence','match','stalled-cursor'])await test(`page integrity/${corrupt}`,async()=>{
  const bad=structuredClone(makePage(1));if(corrupt==='total')bad.totalCommands++
  if(corrupt==='duplicate-sequence')bad.items[0].sequence=2
  if(corrupt==='match')bad.items[0].state.MatchId='another-match'
  if(corrupt==='stalled-cursor')bad.nextCursor='p1'
  let calls=0;const loader=create(async()=>{calls++;return bad});loader.seed(makePage(0))
  try{assert.equal(await loader.ensure(2),false);assert.equal(calls,1);assert.equal(loader.issue.terminal,true);assert.equal(loader.indexedSteps,2)}finally{loader.dispose()}
 })
 await test('bounded eviction, historical reload and index callback exactly once per page',async()=>{
  let indexCalls=0,reads=0;const loader=create(async cursor=>{reads++;return makePage(pageNumber(cursor))},{onPage:()=>indexCalls++});loader.seed(makePage(0))
  try{for(let step=2;step<total;step+=2){assert.equal(await loader.ensure(step),true);loader.focus(step);assert(loader.cachedPages<=4);assert(loader.cachedBytes<=20*1024*1024)}
   assert.equal(loader.commandAt(0),undefined);const count=indexCalls
   assert.equal(await loader.ensure(0),true);loader.focus(0);assert.equal(loader.commandAt(0).sequence,1);assert.equal(indexCalls,count);assert(reads>=8);assert(loader.cachedPages<=4)
  }finally{loader.dispose()}
 })
 for(const viewer of [null,0,1])for(const privileged of [false,true])await test(`full/incremental index parity/${viewer}/${privileged}`,()=>{
  const commands=all.map((item,i)=>({...item,state:{...item.state,Events:[{Sequence:i+1,Type:'play',PrivateTo:i%3===0?1:null,Cards:[{Name:'card-'+i,CardId:'C'+i,Hidden:i%2===0}]}]}}))
  const input={...detail(commands),viewerPlayerIndex:viewer},expected=index.buildReplayIndex(input,privileged),builder=index.createReplayIndexAccumulator(viewer,privileged)
  for(let start=0;start<commands.length;start+=3)builder.append(commands.slice(start,start+3),start)
  assert.deepEqual(builder.index,expected)
  if(viewer!==1)assert(!JSON.stringify(builder.index).includes('card-3'))
  const before=JSON.stringify(builder.index);assert.throws(()=>builder.append(commands.slice(0,2),0));assert.throws(()=>builder.append(commands.slice(0,2),100));assert.equal(JSON.stringify(builder.index),before)
 })
 await test('disaster context survives bounded cache eviction without rewriting raw frames',async()=>{
  const commands=structuredClone(all);const disaster={InstanceId:'disaster',CardId:'D',Name:'public-disaster',CardType:'disaster',Faction:'neutral'}
  commands[0].state.Events=[{Sequence:1,Type:'disaster-reveal',Cards:[disaster]}]
  const before=JSON.stringify(commands),loader=create(async cursor=>makePage(pageNumber(cursor),commands));loader.seed(makePage(0,commands))
  try{for(let step=2;step<total;step+=2){await loader.ensure(step);loader.focus(step)}
   const window=loader.window(14),game=model.replayGameAt(detail(window.commands),window.step,undefined,window.disasterBefore)
   assert.deepEqual(game.activeDisaster,model.replayGameAt(detail(commands),14).activeDisaster);assert.equal(JSON.stringify(commands),before)
  }finally{loader.dispose()}
 })
 // Run the actual script-setup with Vue refs/watchers; only route/API/device/timers are controlled.
 function fixture(read,options={}){
  const mounted=[],unmounted=[],timers=new Map(),listeners=new Map();let timerId=0
  const route=vue.reactive({name:options.routeName||'admin-match-replay',params:{matchId:'synthetic-only'},query:{}})
  const platformState=vue.reactive({token:'synthetic-token',account:{id:'synthetic-admin',role:'admin',permissionVersion:1,disabled:false}})
  const authState=vue.reactive({initialized:true,verified:options.verified??true,refreshing:false})
  const scope=vue.effectScope(),calls=[]
  const summary={summary:{matchId:'synthetic-only',status:'completed',players:[{displayName:'A'},{displayName:'B'}],startedUtc:'2026-10-16T00:00:00Z',commandCount:total}}
  const environment={...model,...index,locateFrame,ReplayArchiveLoader,classifyReplayReadFailure,computed:vue.computed,ref:vue.ref,shallowRef:vue.shallowRef,watch:vue.watch,nextTick:vue.nextTick,
   onMounted:fn=>mounted.push(fn),onBeforeUnmount:fn=>unmounted.push(fn),useRoute:()=>route,useRouter:()=>({push(){}}),
   platformState,authState,PlatformRequestError:RequestError,loadDeckCatalog:options.catalog||(async()=>[]),useReplayCanvasBlocked:()=>vue.ref(options.blocked??false),landscapeTeleportTarget:()=>'body',
   adminApi:{match:options.match|| (async()=>summary),replayPage:async(match,cursor,limit,signal)=>{calls.push({match,cursor,signal});return read(cursor,signal)}},
   createPlayerReplayReader:match=>async(cursor,signal)=>{calls.push({match,cursor,signal,player:true});return read(cursor,signal)},
   consumeImportedReplay:()=>options.imported??model.consumeImportedReplay(),
   platformRequest:async()=>{throw Error('unexpected player read')},rememberSettingsOpener:()=>null,closeSettingsAndRestore:()=>{},openBugFeedbackFromSettings:()=>{},
   window:{setTimeout:(fn,ms)=>{const id=++timerId;timers.set(id,{fn,ms});return id},clearTimeout:id=>timers.delete(id),addEventListener:(name,fn)=>listeners.set(name,fn),removeEventListener:name=>listeners.delete(name)},
   document:{getElementById:()=>null,querySelector:()=>null},Error,TypeError,AbortController,DOMException,TextEncoder,Math,Promise,console,setTimeout,clearTimeout}
  const stripped=ast.statements.filter(n=>!ts.isImportDeclaration(n)).map(n=>n.getText(ast)).join('\n')
  const names=ast.statements.flatMap(n=>ts.isFunctionDeclaration(n)&&n.name?[n.name.text]:ts.isVariableStatement(n)?n.declarationList.declarations.flatMap(d=>ts.isIdentifier(d.name)?[d.name.text]:[]):[])
  const code=ts.transpileModule(stripped+'\nglobalThis.__state={'+names.join(',')+',getPlaybackGeneration:()=>playbackGeneration}',{compilerOptions:{target:ts.ScriptTarget.ES2022}}).outputText
  vm.createContext(environment);scope.run(()=>vm.runInContext(code,environment))
  return {state:environment.__state,route,platformState,authState,calls,timers,listeners,mount(){mounted.forEach(fn=>fn())},dispose(){unmounted.forEach(fn=>fn());scope.stop()}}
 }
  const replayRoutePage=(routeName,n)=>routeName==='match-replay'
   ? {...makePage(n),match:detail(all).match,viewerPlayerIndex:1,limit:50}
   : makePage(n)
  await test('replay resize defers first read, pauses on shrink and retains the step without reloading',async()=>{
   const f=fixture(async cursor=>makePage(pageNumber(cursor)),{blocked:true})
   try{
    const state=f.state
    f.mount();await flush()
    assert.equal(f.calls.length,0)
    state.mobileReplayBlocked.value=false;await flush()
    assert(state.currentGame.value)
    const reads=f.calls.length
    assert(reads>0)
    state.selectStep(1);state.playbackSpeed.value=2;state.toggle()
    assert.equal(state.playing.value,true)
    state.mobileReplayBlocked.value=true;await flush()
    assert.equal(state.playing.value,false)
    assert.equal(f.timers.size,0)
    state.mobileReplayBlocked.value=false;await flush()
    assert.equal(state.selectedStep.value,1)
    assert.equal(state.playbackSpeed.value,2)
    assert.equal(f.calls.length,reads)
   }finally{f.dispose()}
  })
  await test('player link and same-route updates, cancelled long jumps, invalid steps',async()=>{
   const wait=deferred(),routeName='match-replay'
   const f=fixture(async cursor=>cursor==='p2'?wait.promise:replayRoutePage(routeName,pageNumber(cursor)),{routeName})
   try{
    f.route.query={locate:'step',at:'2'}
    await f.state.loadReplay();await flush()
    assert.equal(f.state.selectedStep.value,1)
    f.route.query={locate:'step',at:'15'}
    await flush()
    assert(f.calls.some(call=>call.cursor==='p2'))
    f.route.query={locate:'step',at:'3'}
    await flush()
    wait.resolve(replayRoutePage(routeName,2));await flush()
    assert.equal(f.state.selectedStep.value,2)
    assert(!f.calls.some(call=>call.cursor==='p3'))
    for(const at of ['0','17','1e1','3.5',['2','4']]){
     f.route.query={locate:'step',at};await flush()
     assert.equal(f.state.selectedStep.value,2)
    }
    await f.state.seekIndex(13)
    assert.equal(f.state.selectedStep.value,13)
    assert(f.calls.every(call=>call.player))
   }finally{f.dispose()}
  })
  await test('event search interrupted at a page boundary resumes the original search',async()=>{
   const frames=structuredClone(all)
   frames[11].state.Events=[{Sequence:53,Type:'play'}]
   let fail=true
   const f=fixture(async cursor=>{
    if(cursor==='p2' && fail) throw new RequestError(429,'rate_limited',1)
    return makePage(pageNumber(cursor),frames)
   })
   try{
    Object.assign(f.route.query,{locate:'event',at:'53'})
    await f.state.loadReplay()
    assert(f.state.replayIssue.value)
    assert.equal(f.state.catalogWarning.value,'')
    fail=false
    f.state.archive.value.options.now=()=>Date.now()+2000
    await f.state.resumeAfterReadFailure({type:'online'})
    assert.equal(f.state.selectedStep.value,11)
   }finally{f.dispose()}
  })
  await test('cached first frame still needs the previous page when seeking back',async()=>{
   let fail=false
   const f=fixture(async cursor=>{
    if(cursor==='p4' && fail) throw new RequestError(429,'rate_limited',1)
    return makePage(pageNumber(cursor))
   })
   try{
    await f.state.loadReplay();await f.state.seekIndex(15);await flush()
    const loader=f.state.archive.value
    loader.pages[4].items=undefined
    loader.pages[5].items=makePage(5).items
    fail=true
    await f.state.seekIndex(10)
    assert(f.state.replayIssue.value)
    assert.equal(f.state.selectedStep.value,15)
    fail=false
    loader.options.now=()=>Date.now()+2000
    await f.state.resumeAfterReadFailure()
    assert.equal(f.state.selectedStep.value,10)
    assert(f.state.currentGame.value)
   }finally{f.dispose()}
  })
  for (const [locate,at,target] of [['step',13,12],['revision',10,9],['event',53,11],['step',17,0],['event',9999,0]]) {
   await test('admin feedback locates paged '+locate+' '+at,async()=>{
    const frames=structuredClone(all)
    frames[11].state.Events=[{Sequence:53,Type:'play'}]
    const f=fixture(async cursor=>makePage(pageNumber(cursor),frames))
    try {
     Object.assign(f.route.query,{locate,at:String(at)})
     await f.state.loadReplay();await flush()
     assert.equal(f.state.error.value,'')
     assert.equal(f.state.selectedStep.value,target)
     assert(f.state.currentGame.value)
     assert.equal(f.state.catalogWarning.value.includes('未找到反馈'),target===0)
    }finally{f.dispose()}
   })
  }
  for(const routeName of ['match-replay','admin-match-replay'])await test(`actual SFC verified normal control/${routeName}`,async()=>{
   const f=fixture(async cursor=>replayRoutePage(routeName,pageNumber(cursor)),{routeName})
   try{await f.state.loadReplay();await flush();assert.equal(f.authState.verified,true)
    assert(f.state.detail.value);assert(f.state.currentGame.value);assert(f.state.archive.value)
    assert.equal(await f.state.archive.value.ensure(2),true);assert(f.state.archive.value.commandAt(2))
   }finally{f.dispose()}
  })
  for(const routeName of ['match-replay','admin-match-replay'])await test(`actual SFC initial unverified fails closed/${routeName}`,async()=>{
   let catalogCalls=0
   const f=fixture(async cursor=>replayRoutePage(routeName,pageNumber(cursor)),{routeName,verified:false,catalog:async()=>{catalogCalls++;return[]}})
   try{await f.state.loadReplay();await flush();assert.equal(catalogCalls,0);assert.equal(f.calls.length,0)
    assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.archive.value,null);assert(f.state.error.value)
    f.authState.verified=true;await flush();assert.equal(catalogCalls,0);assert.equal(f.calls.length,0)
    assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.archive.value,null)
   }finally{f.dispose()}
  })
  for(const routeName of ['match-replay','admin-match-replay'])for(const late of ['success','failure'])await test(`actual SFC verified loss during catalog read/${routeName}/${late}`,async()=>{
   const catalogWait=deferred();const f=fixture(async cursor=>replayRoutePage(routeName,pageNumber(cursor)),{routeName,catalog:()=>catalogWait.promise})
   try{const pending=f.state.loadReplay();await flush();assert.equal(f.calls.length,0);f.authState.verified=false
    if(late==='success')catalogWait.resolve([]);else catalogWait.reject(new Error('synthetic catalog failure'))
    await pending;await flush();assert.equal(f.calls.length,0);assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.archive.value,null)
    f.authState.verified=true;await flush();assert.equal(f.calls.length,0);assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null)
   }finally{f.dispose()}
  })
  for(const routeName of ['match-replay','admin-match-replay'])await test(`actual SFC clears a loaded private replay on verified loss/${routeName}`,async()=>{
   const f=fixture(async cursor=>replayRoutePage(routeName,pageNumber(cursor)),{routeName})
   try{await f.state.loadReplay();await flush();assert(f.state.currentGame.value);const calls=f.calls.length
    f.authState.verified=false;assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.archive.value,null)
    assert.equal(f.state.playing.value,false);assert(f.state.error.value);f.authState.verified=true;await flush()
    assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.archive.value,null);assert.equal(f.calls.length,calls)
   }finally{f.dispose()}
  })
  for(const routeName of ['match-replay','admin-match-replay'])for(const phase of ['initial','continuation'])for(const transition of ['loss','ABA'])for(const late of ['success','failure'])await test(`actual SFC verified invalidation/${routeName}/${phase}/${transition}/${late}`,async()=>{
   const wait=deferred();let pendingSignal
   const f=fixture((cursor,signal)=>{if(phase==='initial'||cursor==='p1'){pendingSignal=signal;return wait.promise}
    return Promise.resolve(replayRoutePage(routeName,0))},{routeName})
   try{const pending=f.state.loadReplay();await flush();if(phase==='continuation')await pending;await flush();assert(pendingSignal)
    f.authState.verified=false;if(transition==='ABA')f.authState.verified=true
    assert(pendingSignal.aborted);const calls=f.calls.length
    if(late==='success')wait.resolve(replayRoutePage(routeName,phase==='initial'?0:1));else wait.reject(new RequestError(503,'storage_unavailable'))
    await pending;await flush();assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.archive.value,null)
    assert.equal(f.state.playing.value,false);assert.equal(f.calls.length,calls)
   }finally{f.dispose()}
  })
 for(const broken of ['summary','page'])await test('admin first read aborts its peer on '+broken+' failure',async()=>{
  let peer
  const wait=signal=>new Promise((resolve,reject)=>{
   peer=signal
   signal.addEventListener('abort',()=>reject(new Error('cancelled')),{once:true})
  })
  const fail=async()=>{throw new RequestError(503,'storage_unavailable')}
  const f=fixture(broken==='page'?fail:(_,signal)=>wait(signal),{match:broken==='summary'?fail:(_,signal)=>wait(signal)})
  try{
   await f.state.loadReplay();await flush()
   assert.equal(peer.aborted,true);assert.equal(f.state.loading.value,false)
   assert.equal(f.state.detail.value,null);assert.equal(f.state.archive.value,null)
   assert.equal(f.state.error.value,'回放读取繁忙，请稍后重试')
  }finally{f.dispose()}
 })
 await test('rejecting malformed first page leaves a usable replay retry',async()=>{
  let failed=false
  const f=fixture(async cursor=>{
   if(!failed){failed=true;return {...makePage(0),totalCommands:1}}
   return makePage(pageNumber(cursor))
  })
  try{
   await f.state.loadReplay();await flush()
   assert(f.state.error.value);assert.equal(f.state.archive.value,null);assert.equal(f.state.detail.value,null)
   await f.state.loadReplay();await flush();assert(f.state.currentGame.value);assert.equal(f.state.error.value,'')
  }finally{f.dispose()}
 })
 await test('one replay step performs one focus and one prefetch across Vue updates',async()=>{
  const f=fixture(async cursor=>makePage(pageNumber(cursor)))
  try{
   await f.state.loadReplay();await flush()
   const loader=f.state.archive.value, calls=[]
   for(const operation of ['focus','prefetch']){
    const original=loader[operation].bind(loader)
    loader[operation]=step=>{calls.push([operation,step]);return original(step)}
   }
   f.state.selectStep(1);await flush()
   assert.deepEqual(calls,[['focus',1],['prefetch',1]])
  }finally{f.dispose()}
 })
 await test('actual SFC preserves board during prefetch failure and recovers without page error',async()=>{
  let failures=0;const f=fixture(async cursor=>{if(cursor==='p1'&&failures++===0)throw new RequestError(503,'storage_unavailable');return makePage(pageNumber(cursor))})
  try{await f.state.loadReplay();assert(f.state.currentGame.value);assert.equal(f.state.error.value,'');await new Promise(resolve=>setTimeout(resolve,600));await flush()
   assert.equal(f.state.replayIssue.value,null);assert.equal(f.state.selectedStep.value,0);assert(f.state.currentGame.value);assert.equal(f.state.error.value,'')
  }finally{f.dispose()}
 })
 await test('actual SFC manual pause during buffering cannot advance or restart from late success',async()=>{
  const wait=deferred();const f=fixture(cursor=>cursor==='p1'?wait.promise:Promise.resolve(makePage(pageNumber(cursor))))
  try{await f.state.loadReplay();f.state.selectStep(1);f.state.playing.value=true
   const pending=f.state.advancePlayback(f.state.getPlaybackGeneration());await flush();assert.equal(f.state.replayBuffering.value,true)
   f.state.stop();wait.resolve(makePage(1));await pending;assert.equal(f.state.selectedStep.value,1);assert.equal(f.state.playing.value,false);assert.equal(f.timers.size,0)
  }finally{f.dispose()}
 })
 for(const change of ['account-ABA','route-ABA','unmount'])await test(`actual SFC abort and late rejection/${change}`,async()=>{
  const wait=deferred();let pendingSignal;const f=fixture((cursor,signal)=>{if(cursor==='p1'){pendingSignal=signal;return wait.promise}return Promise.resolve(makePage(0))})
  let disposed=false
  try{await f.state.loadReplay();await flush();assert(pendingSignal)
   if(change==='account-ABA'){f.platformState.account.id='another';f.platformState.account.id='synthetic-admin'}
   if(change==='route-ABA'){f.route.params.matchId='another';f.route.params.matchId='synthetic-only'}
   if(change==='unmount'){f.dispose();disposed=true}
   assert(pendingSignal.aborted);wait.resolve(makePage(1));await flush();assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.playing.value,false)
  }finally{if(!disposed)f.dispose()}
 })
 await test('actual SFC unmount during catalog read sends no match request',async()=>{
  const wait=deferred(),f=fixture(async()=>makePage(0),{catalog:()=>wait.promise});const pending=f.state.loadReplay();f.dispose();wait.resolve([]);await pending;assert.equal(f.calls.length,0);assert.equal(f.state.detail.value,null)
 })
 await test('actual SFC newer manual navigation wins over an earlier buffered next',async()=>{
  const wait=deferred(),f=fixture(cursor=>cursor==='p1'?wait.promise:Promise.resolve(makePage(0)))
  try{await f.state.loadReplay();f.state.selectStep(1);const pending=f.state.next();await flush();await f.state.previous();assert.equal(f.state.selectedStep.value,0)
   wait.resolve(makePage(1));await pending;assert.equal(f.state.selectedStep.value,0);assert.equal(f.state.playing.value,false)
  }finally{f.dispose()}
 })
 await test('actual SFC keeps waiting for presentation before advancing at any speed',async()=>{
  const f=fixture(async cursor=>makePage(pageNumber(cursor)))
  try{await f.state.loadReplay();await flush();f.state.playing.value=true;f.state.replayPresentationBusy.value=true
   await f.state.advancePlayback(f.state.getPlaybackGeneration());assert.equal(f.state.selectedStep.value,0);assert([...f.timers.values()].some(x=>x.ms===40))
   f.state.replayPresentationBusy.value=false;await f.state.advancePlayback(f.state.getPlaybackGeneration());assert.equal(f.state.selectedStep.value,1)
  }finally{f.dispose()}
 })
 await test('terminal incompatible page cannot be bypassed by manual loadMore retry',async()=>{
  let calls=0;const loader=create(async()=>{calls++;throw new RequestError(409,'replay_incompatible')});loader.seed(makePage(0))
  try{assert.equal(await loader.ensure(2),false);assert.equal(await loader.loadMore(true),false);assert.equal(await loader.ensure(2,true),false);assert.equal(calls,1)}finally{loader.dispose()}
 })
 await test('actual SFC initial page request aborts and cannot restore private data after unmount',async()=>{
  const wait=deferred();let signal;const f=fixture((_cursor,s)=>{signal=s;return wait.promise})
  const pending=f.state.loadReplay();await flush();assert(signal);f.dispose();assert(signal.aborted);wait.resolve(makePage(0));await pending;assert.equal(f.state.detail.value,null)
 })
 for(const change of ['account','route'])await test(`actual SFC initial read invalidation ends loading/${change}`,async()=>{
  const wait=deferred(),f=fixture(()=>wait.promise)
  try{const pending=f.state.loadReplay();await flush();assert.equal(f.state.loading.value,true)
   if(change==='account')f.platformState.account.id='another';else f.route.params.matchId='another'
   assert.equal(f.state.loading.value,false);assert(f.state.error.value);assert.equal(f.state.detail.value,null)
   wait.resolve(makePage(0));await pending;assert.equal(f.state.detail.value,null);assert.equal(f.state.loading.value,false)
  }finally{f.dispose()}
 })
 for(const result of ['late-success','abort'])await test(`absolute read deadline remains retryable/${result}`,async()=>{
  let now=0,late=true
  const loader=create(async()=>{if(late){now=30001;if(result==='abort')throw new DOMException('deadline','AbortError')}return makePage(1)},{now:()=>now})
  loader.seed(makePage(0))
  try{assert.equal(await loader.ensure(2),false);assert.equal(loader.indexedSteps,2);assert(loader.commandAt(0))
   assert(loader.issue);assert.equal(loader.issue.terminal,false)
   late=false;assert.equal(await loader.ensure(2,true),true);assert.equal(loader.issue,null)
  }finally{loader.dispose()}
 })
 await test('actual SFC speed change while advancing buffer keeps the requested step',async()=>{
  const wait=deferred(),f=fixture(cursor=>cursor==='p1'?wait.promise:Promise.resolve(makePage(0)))
  try{await f.state.loadReplay();f.state.selectStep(1);f.state.playing.value=true
   const pending=f.state.advancePlayback(f.state.getPlaybackGeneration());await flush();assert.equal(f.state.replayBuffering.value,true)
   f.state.setPlaybackSpeed(3);wait.resolve(makePage(1));await pending;await flush()
   assert.equal(f.state.selectedStep.value,2);assert.equal(f.state.playing.value,true)
   assert([...f.timers.values()].some(item=>item.ms===1000))
  }finally{f.dispose()}
 })
 await test('actual SFC speed change while restarting an evicted first page resumes from zero',async()=>{
  const wait=deferred();let holdFirst=false
  const f=fixture(cursor=>holdFirst&&cursor===undefined?wait.promise:Promise.resolve(makePage(pageNumber(cursor))))
  try{await f.state.loadReplay();await flush()
   for(let step=2;step<total;step+=2){await f.state.archive.value.ensure(step);f.state.selectStep(step);await flush()}
   f.state.selectStep(total-1);assert.equal(f.state.archive.value.commandAt(0),undefined)
   holdFirst=true;f.state.toggle();await flush();assert.equal(f.state.replayBuffering.value,true)
   f.state.setPlaybackSpeed(3);wait.resolve(makePage(0));await flush();await flush()
   assert.equal(f.state.selectedStep.value,0);assert.equal(f.state.playing.value,true)
   assert([...f.timers.values()].some(item=>item.ms===1000))
  }finally{f.dispose()}
 })
 await test('changed replay modules pass strict TypeScript semantics without emitting files',()=>{
  const options={target:ts.ScriptTarget.ES2022,module:ts.ModuleKind.ESNext,moduleResolution:ts.ModuleResolutionKind.Bundler,strict:true,noEmit:true,skipLibCheck:true,
   // Match the Vue app's no-emit resolver for transitive platform imports.
   allowImportingTsExtensions:true,
   paths:{'@/*':[path.resolve(root,'../*')]},types:[]}
  const host=ts.createCompilerHost(options),shim=path.join(root,'__replay_type_environment__.d.ts')
  const originalGetSourceFile=host.getSourceFile.bind(host)
  host.getSourceFile=(name,languageVersion,...rest)=>path.resolve(name).toLowerCase()===path.resolve(shim).toLowerCase()?ts.createSourceFile(name,"declare module '*.css' {}\ndeclare module '*.vue' { const component: import('vue').DefineComponent; export default component }\ninterface ImportMeta { readonly env: Record<string, any> }",languageVersion,true):originalGetSourceFile(name,languageVersion,...rest)
  host.resolveModuleNames=(names,containing)=>names.map(name=>ts.resolveModuleName(name,containing,options,host).resolvedModule
   ?? ts.resolveModuleName(name,process.env.L12_REPLAY_TOOLING_PACKAGE || path.resolve(here,'../package.json'),options,host).resolvedModule)
  host.writeFile=()=>{throw new Error('Focused type validation must not emit files')}
  const program=ts.createProgram([shim,...['replayArchiveLoader.ts','replayIndex.ts','replayModel.ts'].map(name=>path.join(root,name))],options,host)
  const diagnostics=ts.getPreEmitDiagnostics(program)
  assert.equal(diagnostics.length,0,ts.formatDiagnosticsWithColorAndContext(diagnostics,{getCurrentDirectory:()=>root,getCanonicalFileName:x=>x,getNewLine:()=> '\n'}))
 })
 const {parse,compileTemplate}=require('@vue/compiler-sfc')
 for(const viewer of [0,1])await test(`actual player SFC uses account viewer even for admin account/${viewer}`,async()=>{
  const ownPage=cursor=>{
   const page=structuredClone(makePage(pageNumber(cursor)))
   for(const item of page.items)item.state.Events=[{Sequence:item.sequence,Type:'play',PrivateTo:1-viewer,Cards:[{Name:'OPPONENT_PRIVATE_INDEX_SENTINEL'}]}]
   return {...page,match:{...detail(all).match,deck0:'',deck1:''},viewerPlayerIndex:viewer,limit:50}
  }
  const f=fixture(async cursor=>ownPage(cursor),{routeName:'match-replay'})
  try{await f.state.loadReplay();await flush();assert(f.state.currentGame.value);assert.equal(f.state.isAdminReplay.value,false)
   assert.equal(f.state.detail.value.viewerPlayerIndex,viewer);assert.equal(f.state.currentGame.value.you,viewer)
   assert.equal(f.state.detail.value.commands.length,0);assert(f.calls.every(call=>call.player));assert(f.state.archive.value)
   assert(!JSON.stringify(f.state.replayIndex.value).includes('OPPONENT_PRIVATE_INDEX_SENTINEL'))
  }finally{f.dispose()}
 })
  await test('actual imported SFC keeps local viewpoint without a verified account and never reads an archive provider',async()=>{
   const imported={...detail(all),viewerPlayerIndex:1},f=fixture(async()=>{throw Error('unexpected archive read')},{routeName:'json-replay',imported,verified:false})
   try{await f.state.loadReplay();assert.equal(f.authState.verified,false);assert(f.state.currentGame.value);assert.equal(f.state.currentGame.value.you,1)
   assert.equal(f.state.archive.value,null);assert.equal(f.state.isAdminReplay.value,false);assert.equal(f.calls.length,0)
  }finally{f.dispose()}
 })
 for(const phase of ['initial','continuation'])for(const change of ['account-ABA','route-ABA','token-ABA','disabled','unmount'])for(const late of ['success','failure'])await test(`actual player SFC abort and late response/${phase}/${change}/${late}`,async()=>{
  const wait=deferred();let pendingSignal,disposed=false
  const ownPage=n=>({...makePage(n),match:detail(all).match,viewerPlayerIndex:1,limit:50})
  const f=fixture((cursor,signal)=>{if(phase==='initial'||cursor==='p1'){pendingSignal=signal;return wait.promise}return Promise.resolve(ownPage(0))},{routeName:'match-replay'})
  try{const pending=f.state.loadReplay();await flush();if(phase==='continuation')await pending;await flush();assert(pendingSignal)
   if(change==='account-ABA'){f.platformState.account.id='another';f.platformState.account.id='synthetic-admin'}
   if(change==='route-ABA'){f.route.params.matchId='another';f.route.params.matchId='synthetic-only'}
   if(change==='token-ABA'){f.platformState.token='another';f.platformState.token='synthetic-token'}
   if(change==='disabled')f.platformState.account.disabled=true
   if(change==='unmount'){f.dispose();disposed=true}
   assert(pendingSignal.aborted);const calls=f.calls.length
   if(late==='success')wait.resolve(ownPage(phase==='initial'?0:1));else wait.reject(new RequestError(503,'storage_unavailable'))
   await pending;await flush()
   assert.equal(f.state.detail.value,null);assert.equal(f.state.currentGame.value,null);assert.equal(f.state.archive.value,null)
   assert.equal(f.state.playing.value,false);assert.equal(f.calls.length,calls)
  }finally{if(!disposed)f.dispose()}
 })
 await test('actual SFC template compiles and retains 1/2/3 speeds only',()=>{
  const parsed=parse(pageSource,{filename:'ReplayPage.vue'});assert.deepEqual(parsed.errors,[])
  const compiled=compileTemplate({source:parsed.descriptor.template.content,filename:'ReplayPage.vue',id:'replay-recovery'});assert.deepEqual(compiled.errors,[])
  assert(pageSource.includes('[1, 2, 3] as const'));assert(!pageSource.includes('[0.5,'))
  assert(pageSource.includes(':reveal-both-hands="isAdminReplay" read-only'))
  assert(pageSource.includes('createReplayIndexAccumulator(firstPage.viewerPlayerIndex, false)'))
 })
 const {runPlayerReplayPagingTests}=await import('./test-player-replay-paging.mjs')
 results.push(...await runPlayerReplayPagingTests())
}
console.log(JSON.stringify({suite:'replay recovery actual source',sourceRoot:root,total:results.length,passed:results.filter(x=>x.passed).length,failed:results.filter(x=>!x.passed).length,cases:results},null,2))
if(results.some(x=>!x.passed))process.exitCode=1
