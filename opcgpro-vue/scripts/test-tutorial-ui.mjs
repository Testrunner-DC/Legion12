import fs from 'node:fs'
import { inspectResponseCoach } from './tutorial-response-coach.mjs'
import path from 'node:path'
import crypto from 'node:crypto'
import net from 'node:net'
import { spawn, execFileSync } from 'node:child_process'
import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'
import assert from 'node:assert/strict'
import {createTutorialWireObserver} from './tutorial-wire-observer.mjs'

const repo = path.resolve(import.meta.dirname, '../..')
const front = path.join(repo, 'opcgpro-vue')
const out = process.env.L12_TUTORIAL_UI_OUTPUT || process.env.L12_TUTORIAL_REAL_OUTPUT
const cache = process.env.L12_TUTORIAL_UI_CACHE || process.env.L12_TUTORIAL_REAL_CACHE
const serverSource = process.env.L12_TUTORIAL_SERVER_SOURCE || path.join(repo, '服务端WebSocket/bin/Release/net10.0')
assert(out && cache && path.isAbsolute(out) && path.isAbsolute(cache), 'Explicit absolute governed roots are required')
assert(!fs.existsSync(path.join(out,'report.json')), 'Refusing to overwrite a prior tutorial report')
process.env.L12_TUTORIAL_REAL_OUTPUT = out
process.env.L12_TUTORIAL_REAL_CACHE = cache
execFileSync(process.env.L12_PWSH || 'pwsh', ['-NoProfile', '-NonInteractive', '-Command',
  `$ErrorActionPreference='Stop'; . '${repo}/ops/windows/Initialize-L12BuildEnvironment.ps1' | Out-Null; . '${repo}/ops/windows/L12GeneratedStorage.ps1'; foreach($p in @($env:L12_TUTORIAL_REAL_OUTPUT,$env:L12_TUTORIAL_REAL_CACHE,$env:TEMP)){$null=Assert-L12GeneratedPath -Path $p -Purpose 'independent real tutorial UI'}`], { stdio: 'pipe' })
// The child initializer cannot update this Node parent or later browser temps.
process.env.TEMP = cache; process.env.TMP = cache; process.env.TMPDIR = cache
fs.mkdirSync(out, { recursive: true }); fs.mkdirSync(cache, { recursive: true })
const report = { status: 'RUNNING', cases: [], transport: [], projectedObservations: [], errors: [], boundary: 'Actual local server, real account/WS, unchanged App/router/GameBoard; UI clicks only for gameplay. Completion is passively observed after the actual net consumer restores full/delta/card frames. No test/production deployment.' }
const wireObserver=await createTutorialWireObserver()
report.wireObservation={clientBinding:wireObserver.clientBinding,statistics:wireObserver.statistics}
const firstChapterOnly = process.env.L12_TUTORIAL_FIRST_CHAPTER_ONLY === '1'
const effectSliceOnly = process.env.L12_TUTORIAL_EFFECT_SLICE_ONLY === '1'
const effectViewportName = process.env.L12_TUTORIAL_EFFECT_VIEWPORT
if(effectSliceOnly) {
  assert(['portrait','landscape'].includes(effectViewportName),'Effect slice requires one explicit independent portrait/landscape run')
  assert(!firstChapterOnly&&process.env.L12_TUTORIAL_VISUAL_SLICE_ONLY!=='1'&&process.env.L12_NOTIFICATION_SETTINGS_ONLY!=='1','Effect slice cannot silently mix other modes')
}
const effectViewports = effectViewportName==='portrait'?[{width:390,height:844}]:[{width:844,height:390}]
if(effectSliceOnly) report.effectViewport=effectViewportName
if(effectSliceOnly) report.effectEvidenceBoundary='The owner-browser chain proves native touch, exact submitted identities/order, same-request authoritative acceptance, public placement count, and ordinary owner projection. It does not directly observe final private library order or the opponent recipient projection. Named engine regressions are mapped separately by their actual assertions; public-event identity protection is not a full recipient-projection test.'
const offlineArt = process.env.L12_TUTORIAL_OFFLINE_ART
let visualCardManifest = null
if (offlineArt) {
  assert(path.isAbsolute(offlineArt), 'Use an absolute local card asset root')
  visualCardManifest = JSON.parse(fs.readFileSync(path.join(offlineArt,'card-assets.manifest.json'),'utf8'))
  process.env.VITE_L12_CARD_ASSET_CDN = ''
  report.offlineArt = visualCardManifest.assetVersion
} else if (process.env.L12_TUTORIAL_VISUAL_SLICE_ONLY === '1' || firstChapterOnly || process.env.L12_TUTORIAL_REAL_CARD_ART === '1') {
  const manifestResponse = await fetch('https://legion-12.com/card-assets/card-assets.manifest.json',{signal:AbortSignal.timeout(15000),redirect:'error'})
  assert(manifestResponse.ok, 'Official public card asset manifest must be readable')
  const manifest = await manifestResponse.json()
  assert(manifest?.cards?.['S01-0104'], 'Official public manifest must contain Han Xin')
  const deckSnapshot = JSON.parse(fs.readFileSync(path.join(repo,'服务端WebSocket/TwelveLegions/Data/tutorial-decks.v1.json'),'utf8'))
  const selectedIds = new Set(['S01-0104','S01-0117','ST01-10','S01-01C1','S01-0116','S01-0016','S01-0008',
    ...deckSnapshot.decks.flatMap(deck=>[deck.masterId,...deck.cardIds,...deck.moraleIds,...deck.specialIds])])
  for(const name of ['cards.s1.json','cards.s2.json','cards.st.json']) {
    const cards=JSON.parse(fs.readFileSync(path.join(repo,'服务端WebSocket/TwelveLegions/Data',name),'utf8'))
    for(const card of cards) if(card.cardType==='destruction') selectedIds.add(card.id)
  }
  visualCardManifest = { schemaVersion: 3, catalogVersion: manifest.catalogVersion, assetVersion: manifest.assetVersion,
    basePath: '/card-assets', cards: Object.fromEntries([...selectedIds].filter(id=>manifest.cards[id]).map(id=>[id,manifest.cards[id]])) }
  process.env.VITE_L12_CARD_ASSET_CDN = 'https://legion-12.com/card-assets'
  report.visualCardAsset = { cardId: 'S01-0104', contentHash: manifest.cards['S01-0104'].contentHash,
    source: 'official public card asset manifest; bounded introduction and two frozen public decks', entries: Object.keys(visualCardManifest.cards).length }
}
const boundSources = ['opcgpro-vue/src/App.vue','opcgpro-vue/src/l12/GamePage.vue','opcgpro-vue/src/l12/net.ts','opcgpro-vue/src/l12/site/TutorialPage.vue','opcgpro-vue/src/l12/tutorial/TutorialGuidanceOverlay.vue','opcgpro-vue/src/l12/tutorial/tutorialProgress.ts','opcgpro-vue/src/l12/tutorial/tutorialCourse.ts','opcgpro-vue/src/l12/tutorial/tutorialGuidance.ts','opcgpro-vue/src/l12/site/BattleHubPage.vue','opcgpro-vue/src/l12/game/GameBoard.vue','opcgpro-vue/src/l12/game/GameActions.vue','opcgpro-vue/src/l12/game/HandArea.vue','opcgpro-vue/src/l12/game/PlayerMat.vue','opcgpro-vue/src/l12/game/PromptOverlay.vue']
boundSources.push('opcgpro-vue/src/l12/tutorial/TutorialTrial.vue','opcgpro-vue/src/l12/tutorial/tutorialFinalChapter.ts',
  'opcgpro-vue/src/l12/tutorial/TutorialCommand.vue','服务端WebSocket/TwelveLegions/L12RoomManager.CommandLesson.cs',
  '服务端WebSocket/TwelveLegions/L12RoomManager.Ambush.cs')
if (process.env.L12_TUTORIAL_PRACTICE==='preparation') {
  boundSources.push(...['DisasterDraft.vue','DisasterDraft.css','DisasterDraftFace.vue','disasterDraft.ts',
    'SetupDecisionClock.vue','PromptOverlay.vue'].map(name=>'opcgpro-vue/src/l12/game/'+name))
}
const hashes = () => Object.fromEntries(boundSources.map(name=>[name,crypto.createHash('sha256').update(fs.readFileSync(path.join(repo,name))).digest('hex').toUpperCase()]))
boundSources.push('opcgpro-vue/src/l12/game/LibrarySearch.vue','opcgpro-vue/src/l12/tutorial/tutorialResponseGuidance.ts','opcgpro-vue/src/l12/game/BattleOverlayPortal.vue',
  'opcgpro-vue/src/l12/notifications/browserNotifications.ts','opcgpro-vue/src/l12/notifications/realtimeNotificationPolicy.ts',
  'opcgpro-vue/src/l12/notifications/useRealtimeNotifications.ts','opcgpro-vue/src/l12/site/L12SettingsModal.vue',
  'opcgpro-vue/src/l12/site/FriendRequestNotifications.vue')
boundSources.push('opcgpro-vue/scripts/test-tutorial-ui.mjs','服务端WebSocket/TwelveLegions/L12RoomManager.Tutorial.cs',
  '服务端WebSocket/TwelveLegions/Data/tutorial-decks.v1.json','opcgpro-vue/src/l12/tutorial/tutorialFinalChapter.ts')
boundSources.push('opcgpro-vue/scripts/tutorial-wire-observer.mjs','opcgpro-vue/scripts/testrun-pressure-protocol.mjs',
  'opcgpro-vue/scripts/property-frame-source-module.mjs','opcgpro-vue/src/l12/gameStateCardFrame.ts',
  'opcgpro-vue/src/l12/handArrayDelta.ts','opcgpro-vue/src/l12/gameStatePropertyFrame.ts','opcgpro-vue/src/l12/gameStatePropertyNamesV1.json')
report.sourceBefore = hashes()
report.paymentChecks=[]
report.effectReceipts=[]
report.notificationSettings=[]
report.backendAtStart = { boundary: 'Local built server binary SHA below; this UI test is not a Release, deployed-identity, or full-backend-suite proof.' }
const requireFront = createRequire(path.join(front, 'package.json'))
const { createServer } = await import(pathToFileURL(requireFront.resolve('vite')))
const { chromium } = requireFront('C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
const uiPort = Number(process.env.L12_TUTORIAL_UI_PORT || 14640), serverPort = uiPort + 1
assert(Number.isInteger(uiPort) && uiPort >= 1024 && uiPort < 65535)
for (const port of [serverPort, uiPort]) await new Promise((resolve, reject) => {
  const probe = net.createServer(); probe.once('error', reject); probe.listen(port, '127.0.0.1', () => probe.close(resolve))
})
const hostRoot = path.join(cache, 'host')
assert(!fs.existsSync(hostRoot), 'Never reuse an old runtime or overwrite a prior attempt')
function planWindowsHostRuntimeCopy(runtimeTargets,runtimeInventory) {
  const safeRelative=value=>{
    const relative=String(value||'').replaceAll('\\','/')
    assert(relative&&!path.posix.isAbsolute(relative)&&!/^[a-z]:/i.test(relative),'Illegal runtime path: '+value)
    assert(path.posix.normalize(relative)===relative&&!relative.split('/').includes('..'),'Illegal runtime path: '+value)
    return relative
  }
  const targets=runtimeTargets.map(asset=>({...asset,relative:safeRelative(asset.relative)}))
  for(const asset of targets) assert(asset.relative.startsWith('runtimes/'+asset.rid+'/'),
    'Runtime target path does not match its RID: '+asset.relative)
  const declaredRids=new Set(targets.map(asset=>asset.rid).filter(Boolean))
  const declaredWindowsAssets=new Set(targets.filter(asset=>asset.rid==='win-x64').map(asset=>asset.relative))
  const selectedRuntimeFiles=targets.filter(asset=>asset.rid==='win-x64'&&asset.assetType==='native'
    &&path.posix.extname(asset.relative).toLowerCase()==='.dll').map(asset=>asset.relative).sort()
  assert(selectedRuntimeFiles.length>=2,'Bounded Windows host copy requires its declared win-x64 native DLLs')
  for(const raw of runtimeInventory) {
    const entry={...raw,relative:safeRelative(raw.relative)}
    assert(entry.kind!=='link','Linked host input is forbidden: '+entry.relative)
    const parts=entry.relative.split('/')
    if(parts[0]==='runtimes'&&parts.length===2)
      assert(entry.kind==='directory'&&declaredRids.has(parts[1]),'Unknown runtime directory: '+entry.relative)
    if(entry.kind==='file'&&entry.relative.startsWith('runtimes/win-x64/'))
      assert(declaredWindowsAssets.has(entry.relative),'Unknown win-x64 runtime asset: '+entry.relative)
  }
  return {selectedRuntimeFiles,declaredRids:[...declaredRids].sort()}
}
const hostCopyMode=process.env.L12_TUTORIAL_HOST_COPY_MODE||'full'
if(hostCopyMode==='win-x64') {
  const normalizedSource=path.resolve(serverSource)
  const depsPath=path.join(normalizedSource,'GrandUMIServer.deps.json')
  const deps=JSON.parse(fs.readFileSync(depsPath,'utf8'))
  const target=Object.values(deps.targets||{})[0]
  assert(target,'GrandUMIServer deps target is required for a bounded Windows host copy')
  const runtimeTargets=Object.values(target).flatMap(library=>Object.entries(library.runtimeTargets||{})
    .map(([relative,detail])=>({relative,rid:detail.rid,assetType:detail.assetType})))
  const runtimesRoot=path.join(normalizedSource,'runtimes')
  const runtimeInventory=[]
  for(const entry of fs.readdirSync(runtimesRoot,{withFileTypes:true})) {
    runtimeInventory.push({relative:'runtimes/'+entry.name,kind:entry.isSymbolicLink()?'link':entry.isDirectory()?'directory':'file'})
  }
  const winRoot=path.join(runtimesRoot,'win-x64')
  const walkFiles=(root,inventory=null)=>fs.readdirSync(root,{withFileTypes:true}).flatMap(entry=>{
    const full=path.join(root,entry.name)
    if(inventory)inventory.push({relative:path.relative(normalizedSource,full).replaceAll(path.sep,'/'),
      kind:entry.isSymbolicLink()?'link':entry.isDirectory()?'directory':'file'})
    return entry.isDirectory()?walkFiles(full,inventory):[full]
  })
  walkFiles(winRoot,runtimeInventory)
  const runtimePlan=planWindowsHostRuntimeCopy(runtimeTargets,runtimeInventory)
  const selectedRuntimeFiles=new Set(runtimePlan.selectedRuntimeFiles.map(relative=>relative.replaceAll('/',path.sep)))
  fs.cpSync(normalizedSource,hostRoot,{recursive:true,filter:source=>{
    const stat=fs.lstatSync(source)
    assert(!stat.isSymbolicLink(),'Linked host input is forbidden: '+source)
    const relative=path.relative(normalizedSource,source)
    if(!relative)return true
    if(relative==='runtime'||relative.startsWith('runtime'+path.sep))return false
    if(relative==='runtimes')return true
    if(relative.startsWith('runtimes'+path.sep)) {
      if(stat.isDirectory())return [...selectedRuntimeFiles].some(file=>file===relative||file.startsWith(relative+path.sep))
      return selectedRuntimeFiles.has(relative)
    }
    return path.extname(relative).toLowerCase()!=='.pdb'
  }})
  const copied=walkFiles(hostRoot).map(file=>({relative:path.relative(hostRoot,file),bytes:fs.statSync(file).size,
    sha256:crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex').toUpperCase()}))
  assert.deepEqual(copied.filter(file=>file.relative.startsWith('runtimes'+path.sep)).map(file=>file.relative).sort(),
    [...selectedRuntimeFiles].sort(),'Only deps-declared win-x64 native DLLs may enter the bounded host')
  for(const file of copied) assert.equal(file.sha256,
    crypto.createHash('sha256').update(fs.readFileSync(path.join(normalizedSource,file.relative))).digest('hex').toUpperCase(),
    'Copied host file hash mismatch: '+file.relative)
  report.hostCopy={mode:hostCopyMode,files:copied.length,bytes:copied.reduce((sum,file)=>sum+file.bytes,0),
    runtimeFiles:[...selectedRuntimeFiles].sort(),manifest:copied}
} else {
  assert.equal(hostCopyMode,'full','Unknown tutorial host copy mode')
  fs.cpSync(serverSource, hostRoot, { recursive: true,
    filter: source => path.basename(source) !== 'runtime' })
  report.hostCopy={mode:hostCopyMode,boundary:'Original full-copy behavior preserved'}
}
const dll = path.join(hostRoot, 'GrandUMIServer.dll')
report.dllSha256 = crypto.createHash('sha256').update(fs.readFileSync(dll)).digest('hex').toUpperCase()
report.sourceCommit=execFileSync('git',['rev-parse','HEAD'],{cwd:repo,encoding:'utf8'}).trim()
const serverProductVersion=execFileSync(process.env.L12_PWSH || 'pwsh',['-NoProfile','-NonInteractive','-Command',
  `(Get-Item -LiteralPath '${dll.replaceAll("'", "''")}').VersionInfo.ProductVersion`],{encoding:'utf8'}).trim()
const serverBindingPath=process.env.L12_TUTORIAL_SERVER_BINDING_FILE
const serverBinding=serverBindingPath?JSON.parse(fs.readFileSync(serverBindingPath,'utf8')):null
const boundServerSources=serverBinding?.sources?.map(source=>({path:source.path,expectedSha256:source.sha256,
  actualSha256:crypto.createHash('sha256').update(fs.readFileSync(path.join(repo,source.path))).digest('hex').toUpperCase()}))||[]
report.backendAtStart={...report.backendAtStart,serverSource,dllSha256:report.dllSha256,productVersion:serverProductVersion,
  bindingFile:serverBindingPath||null,bindingBoundary:serverBinding?.sourceBoundary||null,boundServerSources,
  recipeBinding:process.env.L12_TUTORIAL_SERVER_RECIPE_BINDING||null}
if(effectSliceOnly) {
  const expectedCommit=process.env.L12_TUTORIAL_SERVER_COMMIT
  assert(expectedCommit,'Effect slice requires an explicit server commit binding')
  assert(serverProductVersion.includes(expectedCommit),'Server binary does not match its declared source commit')
  assert(serverBinding?.serverDll===report.dllSha256,'Server binary does not match the governed dirty-batch binding')
  assert(boundServerSources.every(source=>source.actualSha256===source.expectedSha256),
    'Current source files do not match the governed dirty-batch binding')
}
const hostLog = fs.openSync(path.join(out, 'local-host.log'), 'wx')
const host = spawn('C:/Program Files/dotnet/dotnet.exe', [dll, String(serverPort)], {
  cwd: hostRoot, windowsHide: true, stdio: ['ignore', hostLog, hostLog], env: { ...process.env,
    L12_LISTEN_HOST: '127.0.0.1', L12_ALLOWED_ORIGINS: `http://127.0.0.1:${uiPort}`,
    L12_TUTORIAL_ENABLED: 'true', L12_CHAT_ENABLED: 'false' } })
report.ownedResources={parentPid:process.pid,hostPid:host.pid,hostRoot,profile:path.join(cache,'profile'),serverPort,uiPort}
let hostFailure, vite, context, page, hostDone=false
host.on('error', error => { hostFailure = error })
host.on('exit',()=>{hostDone=true})
const pause = ms => new Promise(resolve => setTimeout(resolve, ms))
const observe = () => page.evaluate(async () => {
  const { l12State: s } = await import('/src/l12/net.ts')
  return { status: s.status, pending: s.pendingAction, notice: s.notice, room: s.room?.roomCode,
    tutorial: s.tutorial, gm: s.gmEnabled, phase: s.game?.phase, revision: s.game?.revision,
    winner: s.game?.winner, legalAttackTargets: s.game?.legalAttackTargets,
    matchId: s.game?.matchId, prompts: s.game?.prompts || [], recentEvents: s.game?.recentEvents || [],
    self: s.game?.players.find(p=>p.playerIndex===s.game.you), defense: s.game?.pendingDefense,
    enemy: s.game?.players.find(p=>p.playerIndex!==s.game.you),
    learning: JSON.parse(localStorage.getItem('l12-tutorial-course:v2:account:'+encodeURIComponent(s.accountId||'')) || 'null') }
})
async function waitState(predicate, label, timeout = 12000) {
  const end = Date.now() + timeout
  while (Date.now() < end) { const state = await observe(); if (predicate(state)) return state; await pause(80) }
  throw new Error('State deadline: ' + label)
}
async function tap(locator, label) {
  await locator.waitFor({ state: 'visible' })
  await locator.scrollIntoViewIfNeeded()
  let point=null
  const deadline=Date.now()+10000
  while(Date.now()<deadline&&!point) {
    if(!await locator.isEnabled()){await pause(80);continue}
    point = await locator.evaluate(element => {
    const rect = element.getBoundingClientRect()
    for (const fx of [.12,.3,.55,.8]) for (const fy of [.15,.4,.65,.85]) {
      const x = rect.left + rect.width*fx, y = rect.top + rect.height*fy
      if (x < 0 || y < 0 || x > innerWidth || y > innerHeight) continue
      if (element.contains(document.elementFromPoint(x,y))) return {x,y}
    }
    return null
    })
    if(!point) await pause(80)
  }
  assert(point, 'No visible, unobstructed touch point: ' + label)
  const viewport=await page.viewportSize()
  const target=await locator.evaluate(element=>({tag:element.tagName.toLowerCase(),role:element.getAttribute('role'),
    ariaLabel:element.getAttribute('aria-label'),text:(element.textContent||'').trim().slice(0,160),
    tutorialChoice:element.getAttribute('data-tutorial-choice'),
    tutorialPaymentResource:element.getAttribute('data-tutorial-payment-resource'),
    tutorialCardInstance:element.getAttribute('data-tutorial-card-instance'),
    tutorialRow:element.getAttribute('data-tutorial-row'),tutorialSlot:element.getAttribute('data-tutorial-slot'),
    tutorialAction:element.getAttribute('data-tutorial-action')}))
  const input=viewport.width < 1000?'touchscreen':'mouse'
  if (input==='touchscreen') await page.touchscreen.tap(point.x,point.y)
  else {
    // Match an actual desktop interaction: hovering a candidate opens its
    // existing preview, so re-hit-test after hover layout settles, before press.
    for(let attempt=0;attempt<8;attempt++) {
      await page.mouse.move(point.x,point.y)
      await pause(100)
      const next=await locator.evaluate(element=>{
        const r=element.getBoundingClientRect(),x=r.left+r.width*.55,y=r.top+r.height*.4
        return x>=0&&y>=0&&x<=innerWidth&&y<=innerHeight&&element.contains(document.elementFromPoint(x,y))?{x,y}:null
      })
      assert(next,'Target became obstructed after hover: '+label)
      if(Math.abs(next.x-point.x)<1&&Math.abs(next.y-point.y)<1)break
      point=next
      if(attempt===7)throw new Error('Target did not settle after hover: '+label)
    }
    await page.mouse.down(); await page.mouse.up()
  }
  return {label,input,viewport,point,target}
}
async function resolveOwnPrompt() {
  const state = await observe()
  const prompt = state.prompts.find(p => p.playerIndex === 0)
  if (!prompt || state.pending) return false
  if ((prompt.kind || '').includes('resource') || ['resource-return', 'resource-payment', 'resource-selection'].includes(prompt.data?.choiceMode)) {
    const selectionTouches=[]
    const mobile = page.locator('.mobile-morale-choice:not(.unavailable):not(.selected)')
    const orb = page.locator('[data-player-index="0"] .morale-orb.payable:not(.selected)')
    const picker=page.locator('[data-player-index="0"] .mobile-morale-stack-trigger')
    if(await picker.count()&&!await mobile.count()) {
      await tap(picker,'open actual mobile morale picker')
      await mobile.first().waitFor({state:'visible'})
    }
    for (let i=0;i<prompt.minChoose;i++) {
    if (await mobile.count()) selectionTouches.push(await tap(mobile.first(), 'select payment'))
    else if (await orb.count()) {
      let candidate=null
      for(let index=(await orb.count())-1;index>=0;index--) {
        const item=orb.nth(index)
        if(await item.evaluate(element=>{
          const r=element.getBoundingClientRect()
          return [.15,.4,.65,.85].some(fy=>[.12,.3,.55,.8].some(fx=>{
            const x=r.left+r.width*fx,y=r.top+r.height*fy
            return x>=0&&y>=0&&x<=innerWidth&&y<=innerHeight&&element.contains(document.elementFromPoint(x,y))
          }))
        })){candidate=item;break}
      }
      assert(candidate,'At least one real board payment orb must be touchable')
      selectionTouches.push(await tap(candidate, 'select payment orb'))
    }
    else {
      const option = page.locator('.prompt-choices button:not(.decline-action):not([disabled])').first()
      selectionTouches.push(await tap(option, 'select payment option'))
    }
    if(prompt.minChoose>1 && i===0) {
      if(!await page.locator('[data-command-goal]').count())await page.waitForFunction(()=>document.querySelector('[data-ui-contract="tutorial-authoritative-guidance"] h2')?.textContent==='选择亮起的士气')
      const selected=await page.locator('[data-tutorial-payment-resource][aria-pressed="true"]').evaluateAll(nodes=>({
        nodes:nodes.length,unique:new Set(nodes.map(node=>node.getAttribute('data-tutorial-payment-resource'))).size,
      }))
      assert.equal(selected.unique,1)
      const confirm=page.locator('[data-tutorial-action="confirm-payment"]').filter({visible:true})
      assert(await confirm.count()>0)
      assert(await confirm.first().isDisabled(),'One selected resource cannot confirm a two-resource cost')
      report.paymentChecks.push({viewport:await page.viewportSize(),minimum:prompt.minChoose,selected,title:'选择亮起的士气'})
    }
    }
    const confirmTouch=await tap(page.getByRole('button', { name: /确认支付|确认费用|确认选择|确认返还/ }).filter({ visible: true }).first(), 'confirm payment')
    return {promptId:prompt.promptId,kind:prompt.kind,selectionTouches,confirmTouch}
  }
  if (prompt.validChoices?.includes('pass')) {
    await tap(page.getByRole('button', { name: /不响应|不发动|让过/ }).filter({ visible: true }).first(), 'pass response')
    const confirm = page.getByRole('button', { name: /确认选择/ }).filter({ visible: true }).first()
    if (await confirm.count() && await confirm.isEnabled()) await tap(confirm, 'confirm response')
    return true
  }
  throw new Error('Unsupported real prompt in acceptance: ' + prompt.kind)
}
async function waitCommandAck(transportStart, predicate, beforeRevision, label) {
  const deadline=Date.now()+12000
  while(Date.now()<deadline) {
    const sent=report.transport.slice(transportStart).find(entry=>entry.direction==='sent'&&entry.type==='gameAction'&&predicate(entry))
    const ack=sent&&typeof sent.requestId==='string'&&sent.requestId.length>0&&report.transport.slice(transportStart).find(entry=>entry.direction==='received'&&entry.type==='gameState'
      &&entry.requestId===sent.requestId&&entry.revision>beforeRevision)
    if(sent&&ack)return {requestId:sent.requestId,command:sent.command,promptId:sent.promptId,selectedValues:sent.cardInstanceIds??[],
      topCardInstanceIds:sent.topCardInstanceIds??[],bottomCardInstanceIds:sent.bottomCardInstanceIds??[],
      beforeRevision,ackRevision:ack.revision,tutorial:ack.tutorial}
    await pause(60)
  }
  throw new Error('No same-request authoritative ACK with revision advance: '+label)
}
async function settleTo(predicate, label) {
  for (let i=0;i<80;i++) {
    const state = await observe()
    if (!state.pending && predicate(state)) return state
    if (!state.pending && state.prompts.some(p=>p.playerIndex===0)) await resolveOwnPrompt()
    else await pause(120)
  }
  throw new Error('Could not settle: ' + label)
}
async function completedFrame(scene, matchId, transportStart) {
  const deadline=Date.now()+20000
  while(Date.now()<deadline) {
    report.projectedObservations=await page.evaluate(()=>window.__tutorialProjectionObservations||[])
    const completion=report.projectedObservations.find(frame=>frame.kind==='completed'
      &&frame.tutorial?.lessonId===scene&&frame.tutorial?.status==='completed'
      &&frame.result?.matchId===matchId)
    if(completion) return completion
    const current=await observe()
    if(current.matchId===matchId&&!current.pending&&current.prompts.some(prompt=>prompt.playerIndex===0)) await resolveOwnPrompt()
    else await pause(80)
  }
  throw new Error('No authoritative completed frame: '+scene)
}
try {
  const readyDeadline = Date.now()+30000
  let healthy = false
  while (Date.now()<readyDeadline) {
    if (hostFailure || host.exitCode!==null) throw hostFailure || new Error('Local host exited')
    try { const response=await fetch(`http://127.0.0.1:${serverPort}/health`); healthy=response.ok; if(healthy) break } catch {}
    await pause(150)
  }
  assert(healthy, 'Local health did not become ready')
  process.env.VITE_WS_URL=`ws://127.0.0.1:${serverPort}/ws`
  process.env.L12_VITE_CACHE_DIR=path.join(cache,'vite')
  vite=await createServer({root:front,configLoader:'runner',cacheDir:path.join(cache,'vite'),
    plugins: visualCardManifest ? [{ name: 'tutorial-visual-card-manifest', configureServer(server) {
      server.middlewares.use('/card-assets/card-assets.manifest.json',(_request,response)=>{
        response.setHeader('content-type','application/json; charset=utf-8')
        response.end(JSON.stringify(visualCardManifest))
      })
    } }] : [], server:{host:'127.0.0.1',port:uiPort,strictPort:true}})
  await vite.listen()
  context=await chromium.launchPersistentContext(path.join(cache,'profile'),{headless:true,channel:'msedge',hasTouch:true,viewport:{width:1366,height:768}})
  if(offlineArt) await context.route('**/*',route=>{
    const url=new URL(route.request().url())
    if(!['http://127.0.0.1:'+uiPort,'http://127.0.0.1:'+serverPort].includes(url.origin))return route.abort()
    if(/^\/card-assets\/cards\/[\w./-]+$/.test(url.pathname)&&!url.pathname.includes('..')) {
      const asset=path.join(offlineArt,url.pathname.slice('/card-assets/'.length))
      return fs.existsSync(asset)?route.fulfill({path:asset}):route.fulfill({status:404})
    }
    return route.continue()
  })
  await context.addInitScript(()=>{
    window.__notificationQA={requests:0,shown:[]}
    class QaNotification {
      static permission='default'
      static async requestPermission(){window.__notificationQA.requests++;this.permission='granted';return 'granted'}
      constructor(title,options){window.__notificationQA.shown.push({title,options})}
      close(){}
    }
    Object.defineProperty(window,'Notification',{value:QaNotification,configurable:true})
  })
  page=await context.newPage(); page.setDefaultTimeout(10000)
  page.on('dialog',dialog=>dialog.accept())
  page.on('pageerror',error=>report.errors.push(error.message))
  page.on('websocket',socket=>{
    socket.on('framesent',frame=>{try{const value=JSON.parse(String(frame.payload));if(['createTutorial','gameAction','leaveRoom','joinMatchmaking','createRoom','joinRoom'].includes(value.type)) report.transport.push({direction:'sent',type:value.type,requestId:value.requestId,lessonId:value.lessonId,command:value.command?.type,
      promptId:value.command?.promptId,cardInstanceId:value.command?.cardInstanceId,cardInstanceIds:value.command?.cardInstanceIds,
      topCardInstanceIds:value.command?.topCardInstanceIds,bottomCardInstanceIds:value.command?.bottomCardInstanceIds,
      choice:value.command?.choice,row:value.command?.row,slot:value.command?.slot,ability:value.command?.ability,target:value.command?.target})}catch{}})
    socket.on('framereceived',frame=>{try{const {wireType,value}=wireObserver.decode(frame.payload)
      const deltaRequestId=value.type==='gameStateDelta'?value.changes?.find(change=>change.path?.length===1&&change.path[0]==='requestId')?.value:null
      if(value.type==='gameState'||value.type==='gameStateDelta') {
      const self=value.state?.players?.find(player=>player.playerIndex===value.state.you)||value.state?.players?.[0]
      report.transport.push({direction:'received',type:'gameState',wireType,requestId:value.requestId||deltaRequestId,
        revision:value.state?.revision??value.revision,tutorial:value.tutorial,
        result:value.tutorial?.status==='completed'?{matchId:value.state?.matchId,activeMorale:self?.morale?.filter(card=>!card.tapped).length,
          handCount:self?.handCount??self?.hand?.length,masterHp:self?.master?.hp,
          field:self?.field?.map(row=>row.map(card=>card?{instanceId:card.instanceId,cardId:card.cardId,tapped:card.tapped,troops:card.troops}:null)),
          graveyard:self?.graveyard?.map(card=>({instanceId:card.instanceId,cardId:card.cardId}))}:undefined})
    }else if(['tutorialRejected','actionRejected','tutorialRestartRequired','roomLeft'].includes(value.type))report.transport.push({direction:'received',type:value.type,requestId:value.requestId})}catch{report.errors.push('TUTORIAL_WIRE_OBSERVATION_REJECTED')}})
  })

  await page.goto('http://127.0.0.1:'+uiPort+'/battle')
  await page.evaluate(async()=>{
    const p=await import('/src/l12/platform.ts')
    await p.register('TQA'+Math.random().toString(36).slice(2,8),'Qa'+crypto.randomUUID()+'!')
    const{router}=await import('/src/router/index.ts');await router.push('/battle')
  })
  await waitState(s=>s.status==='online','real authenticated connection')
  await page.evaluate(async()=>{
    const moduleSource=await (await fetch('/src/l12/net.ts')).text()
    const vueModule=moduleSource.match(/from\s+["']([^"']*\/vue\.js[^"']*)["']/)?.[1]
    if(!vueModule) throw new Error('Cannot locate the actual net consumer Vue dependency')
    const {watch}=await import(vueModule)
    const {l12State:s}=await import('/src/l12/net.ts')
    const observations=[]
    window.__tutorialProjectionObservations=observations
    // Passive observers only. Never send commands, change progress or bypass presentation.
    watch(()=>s.tutorial,tutorial=>{
      if(tutorial?.status!=='completed'||tutorial.matchId!==s.game?.matchId) return
      const self=s.game.players.find(player=>player.playerIndex===s.game.you)
      observations.push(JSON.parse(JSON.stringify({kind:'completed',order:observations.length,revision:s.game.revision,
        tutorial:{lessonId:tutorial.lessonId,status:tutorial.status,stepId:tutorial.stepId},
        result:{matchId:s.game.matchId,phase:s.game.phase,winner:s.game.winner,activeMorale:self.morale.filter(card=>!card.tapped).length,
          morale:self.morale.map(card=>({instanceId:card.instanceId,cardId:card.cardId,tapped:card.tapped})),
          moraleDeck:(self.moraleDeck??[]).map(card=>({instanceId:card.instanceId,cardId:card.cardId,tapped:card.tapped})),
          handCount:self.handCount??self.hand?.length,masterHp:self.master.hp,
          field:self.field.map(row=>row.map(card=>card?{instanceId:card.instanceId,cardId:card.cardId,tapped:card.tapped,troops:card.troops}:null)),
          graveyard:self.graveyard.map(card=>({instanceId:card.instanceId,cardId:card.cardId}))}})))
    },{flush:'sync'})
    watch(()=>s.leavingRoom,leaving=>{
      if(leaving) observations.push({kind:'leavingRoom',order:observations.length,matchId:s.game?.matchId,
        lessonId:s.tutorial?.lessonId,status:s.tutorial?.status})
    },{flush:'sync'})
  })
  const unfinished=await waitState(s=>s.status==='online'&&!s.room&&!s.matchId&&!s.pending,'unfinished-course normal lobby')
  assert.notEqual(unfinished.learning?.done,7,'Use the new ordinary account without inventing completed teaching progress')
  const entrySwitchStart=report.transport.length
  for(const name of ['匹配','好友房']) {
    const entry=page.locator('.mode-tabs').getByRole('button',{name,exact:true})
    assert(await entry.isEnabled(),'Unfinished teaching must not lock the '+name+' entry')
    await tap(entry,'choose '+name+' before completing teaching without starting a normal game')
    assert.match(await entry.getAttribute('class')||'',/\bactive\b/)
    await page.getByRole('heading',{name:name==='匹配'?'公开匹配':'创建、加入或观战房间',exact:true}).waitFor()
  }
  assert.equal(report.transport.slice(entrySwitchStart).filter(e=>e.direction==='sent'
    &&['joinMatchmaking','createRoom','joinRoom'].includes(e.type)).length,0,'Choosing ordinary lobby modes must not automatically start a game')
  const afterEntrySwitch=await observe()
  assert(!afterEntrySwitch.room&&!afterEntrySwitch.matchId&&!afterEntrySwitch.pending)
  report.unfinishedCourseModeEntries={learningCompleted:false,selectable:['匹配','好友房'],ordinaryGameRequests:0,
    boundary:'Actual enabled mode tabs and rendered entry panels only; no normal room, queue, deck preparation or gameplay is created.'}
  await tap(page.locator('.mode-tabs').getByRole('button',{name:'教学',exact:true}), 'inline teaching tab')
  assert.equal(await page.getByRole('link',{name:'进入教学目录',exact:true}).count(),0)
  await page.locator('.tutorial-page.embedded [data-scene]').waitFor()
  const guide=()=>page.locator('[data-ui-contract="tutorial-authoritative-guidance"]')
  async function inspectGuide(viewport,label) {
    const shell=guide();await shell.waitFor()
    if (await shell.getAttribute('data-tutorial-scene') === 'response')
      return inspectResponseCoach(page, () => report.transport.filter(t => t.type === 'gameAction').length)
    const h2=await shell.locator('h2').innerText()
    const body=await shell.locator('.tutorial-guidance > p').first().innerText()
    assert(body.trim(),'Every practical step has one concise actionable explanation')
    assert.equal(await shell.locator('.tutorial-result-line').count(),0,'Do not repeat cost/result in a second explanatory block')
    assert.equal(await shell.locator('.tutorial-help,.tutorial-cause-and-result').count(),0)
    assert(!/DTO|matchId|权威|部署|法力|召唤/.test(await shell.innerText()),'No internal implementation language in teaching')
    const bounds=await shell.boundingBox()
    assert(bounds&&bounds.x>=-1&&bounds.y>=-1&&bounds.x+bounds.width<=viewport.width+1&&bounds.y+bounds.height<=viewport.height+1,
      'Guide must fit physical viewport '+label)
    const logicalWidth=await shell.evaluate(e=>e.clientWidth)
    assert(logicalWidth>=280,'Readable guide width '+label)
    if(await shell.getAttribute('data-tutorial-scene')==='preparation') {
      const stage=page.locator('.l12-prompt-overlay:not(.minimized) .opening-presentation .opening-action:visible')
      const keep=page.locator('[data-tutorial-action="keep-all-mulligan"]:visible')
      const promptBounds=await (await stage.count()?stage:await keep.count()?keep:page.locator('.l12-prompt-overlay:not(.minimized) :is(.prompt-panel,.disaster-stage)')).boundingBox()
      assert(promptBounds,'The actual preparation choices remain visible')
      const overlapX=Math.min(bounds.x+bounds.width,promptBounds.x+promptBounds.width)-Math.max(bounds.x,promptBounds.x)
      const overlapY=Math.min(bounds.y+bounds.height,promptBounds.y+promptBounds.height)-Math.max(bounds.y,promptBounds.y)
      ;(report.trialBounds??=[]).push({label,bounds,promptBounds,overlapX,overlapY})
      assert(overlapX<=0||overlapY<=0,'Preparation explanation must not obscure its cards or controls')
    }
    // Read-only geometry, not test control: arrows and focus never receive pointer input.
    const geometry=await page.locator('.tutorial-guide-layer').evaluate(e=>({
      pointerEvents:getComputedStyle(e).pointerEvents,
      rings:e.querySelectorAll('.tutorial-focus-ring').length,
      arrow:e.querySelector('.tutorial-guide-arrow > path')?.getAttribute('d')||null
    }))
    assert.equal(geometry.pointerEvents,'none')
    const unavailable=await shell.locator('.tutorial-anchor-unavailable').count()
    if(!unavailable && await shell.getAttribute('data-tutorial-anchor-expected')==='true') {
      await page.waitForFunction(()=>Boolean(document.querySelector('.tutorial-focus-ring')&&document.querySelector('.tutorial-guide-arrow > path')),null,{timeout:2000})
      geometry.rings=await page.locator('.tutorial-focus-ring').count()
      geometry.arrow=await page.locator('.tutorial-guide-arrow > path').getAttribute('d')
      assert(geometry.rings>0&&geometry.arrow,'Visible reference requires a real highlight and arrow '+label)
    }
    assert.equal(await page.locator('.catalog-detail-mask').count(),0,'Practical teaching must never automatically open or reopen card details after page, card or DOM changes')
    const details={automaticModal:false,actualAnchor:null}
    const guideId=await shell.getAttribute('data-tutorial-guide-id')
    const state=await observe()
    const instanceId=guideId==='card'?state.self.hand.find(card=>card.cardId==='ST01-05')?.instanceId
      :guideId==='response-entry-card'?state.tutorial.focus.legionInstanceId
        :guideId==='response-cover-card'?state.tutorial.focus.counterInstanceId:null
    let selector=null
    let choiceAnchor=false,promptId=null
    if(instanceId) selector=state.self.field.flat().some(card=>card?.instanceId===instanceId)
      ?'[data-tutorial-player-index="0"] [data-tutorial-anchor="field-slot"][data-tutorial-card-instance="'+instanceId+'"]'
      :'.hand-card-wrap[data-tutorial-card-instance="'+instanceId+'"]'
    if(guideId==='response-artifact-card') {
      assert.equal(state.self.relic.instanceId,state.tutorial.focus.artifactInstanceId,'The highlighted relic is the actual current recipe instance')
      selector='[data-tutorial-player-index="0"] [data-l12-zone="relic"]'
    }
    if(['response-search-result','response-entry-card'].includes(guideId)) {
      const ordering=guideId==='response-search-result'
      const prompt=state.prompts.find(prompt=>prompt.playerIndex===state.self.playerIndex&&prompt.kind===(ordering?'order':'hand-card'))
      assert(prompt,'Use the actual current owner interaction layer')
      const sourceId=ordering?state.tutorial.focus.artifactInstanceId:state.tutorial.focus.counterInstanceId
      const sources=[prompt.sourceInstanceId,prompt.data?.sourceInstanceId].filter(value=>value!==null&&value!==undefined&&value!=='')
      assert(sources.length&&sources.every(value=>value===sourceId),'The current interaction keeps the exact recipe source')
      const prefix='[data-tutorial-prompt-id="'+prompt.promptId.replaceAll('\\','\\\\').replaceAll('"','\\"')+'"]'
      if(ordering) {assert.equal(prompt.data.placementMode,'all-top-bottom');selector=prefix+' [data-tutorial-action="place-all-top"]'}
      else {assert(prompt.validChoices.includes(instanceId));selector=prefix+' [data-tutorial-choice="'+instanceId+'"]';choiceAnchor=true}
      promptId=prompt.promptId
    }
    if(selector) {
      const actual=page.locator(selector).filter({visible:true}).first()
      await actual.waitFor()
      await page.waitForFunction(()=>!document.querySelector('[data-ui-contract="tutorial-authoritative-guidance"] .tutorial-anchor-unavailable'),null,{timeout:2000})
      assert.equal(await shell.locator('.tutorial-anchor-unavailable').count(),0,'The practical card anchor must exist without opening details')
      if(instanceId) assert.equal(await actual.getAttribute(choiceAnchor?'data-tutorial-choice':'data-tutorial-card-instance'),instanceId)
      details.actualAnchor={selector,instanceId,promptId,rect:await actual.boundingBox()}
      await page.screenshot({path:path.join(out,viewport.width+'-'+guideId+'-actual-anchor.png')})
    }
    return {title:h2,body,logicalWidth,bounds,geometry,unavailable:Boolean(unavailable),details}
  }
  async function readScene(viewport,scene,readings) {
    for(let i=0;i<10;i++) {
      const shell=guide();await shell.waitFor()
      if(await shell.getAttribute('data-tutorial-reading')!=='true')return
      const record=await inspectGuide(viewport,scene+' reading '+i)
      if(['card','morale','card-source','defense','attack-result'].includes(await shell.getAttribute('data-tutorial-guide-id'))
        || scene.startsWith('preparation') || scene==='finale' || (await shell.getAttribute('class'))?.includes('detail-mode'))
        await page.screenshot({path:path.join(out,viewport.width+'-'+scene+'-'+(await shell.getAttribute('data-tutorial-guide-id'))+'-'+readings.length+'.png')})
      readings.push(record)
      const previous=await shell.getAttribute('data-tutorial-guide-id')
      await tap(shell.getByRole('button',{name:'下一步',exact:true}),'read explanation '+record.title)
      await page.waitForFunction(id=>{
        const shell=document.querySelector('[data-ui-contract="tutorial-authoritative-guidance"]')
        return shell?.getAttribute('data-tutorial-guide-id')!==id||shell?.getAttribute('data-tutorial-reading')!=='true'
      },previous)
    }
    throw new Error('Unbounded scene dialogue')
  }
  async function visibleAction(action,instanceId) {
    const selector='[data-tutorial-action="'+action+'"]'+(instanceId?'[data-tutorial-card-instance="'+instanceId+'"]':'')
    return page.locator(selector).filter({visible:true}).first()
  }
  async function verifyCoachTarget(target,step) {
    // A visible ring is insufficient. It must surround the actual clickable
    // instance (including the rotated viewport), never a stale hidden panel.
    await target.waitFor()
    await target.evaluate(async element=>{
      const motions=[]
      for(let node=element;node;node=node.parentElement) {
        for(const animation of node.getAnimations()) {
          if(Number.isFinite(animation.effect?.getComputedTiming().iterations))motions.push(animation.finished.catch(()=>{}))
        }
      }
      await Promise.all(motions)
    })
    const timeout=Date.now()+4500
    let actual
    do {
      actual=await target.evaluate(element=>{
        const r=element.getBoundingClientRect()
        const ring=document.querySelector('.tutorial-guide-layer.coach .tutorial-focus-ring')?.getBoundingClientRect()
        const error=ring?Math.max(Math.abs(r.left+r.width/2-ring.left-ring.width/2),
          Math.abs(r.top+r.height/2-ring.top-ring.height/2)):null
        return {error,warning:document.querySelector('.tutorial-anchor-unavailable')?.textContent||'',
          text:document.querySelector('.coach .tutorial-step-copy')?.textContent}
      })
      if(!actual.warning&&actual.error!==null&&actual.error<4)break
      await pause(75)
    } while(Date.now()<timeout)
    assert(!actual.warning&&actual.error!==null&&actual.error<4,step+' '+JSON.stringify(actual))
    ;(report.responseTargets??=[]).push({step,...actual})
    await page.screenshot({path:path.join(out,'coach-'+step+'.png')})
  }
  async function choosePromptCard(promptId,instanceId,label,step) {
    const panel=page.locator('[data-tutorial-prompt-id="'+promptId+'"]').filter({visible:true}).first()
    await panel.waitFor()
    const inline=await panel.evaluate(e=>e.classList.contains('hand-decision'))
    const card=inline?page.locator('.hand-card-wrap.choosing[data-tutorial-card-instance="'+instanceId+'"]')
      :panel.locator('[data-tutorial-choice="'+instanceId+'"]')
    const target=card.filter({visible:true}).first()
    if(step) {
      await verifyCoachTarget(target,step)
      if(step==='search') {
        assert.equal(await page.locator('.card-inspector-floating:visible').count(),0,'Library rail must be unobstructed')
        const alternative=panel.locator('.library-card:enabled').and(page.locator(':not([data-tutorial-choice="'+instanceId+'"])')).first()
        await tap(alternative,'inspect another legal search choice')
        await page.locator('.coach .tutorial-step-copy').filter({hasText:'改选'}).waitFor()
        await verifyCoachTarget(target,step+'-change')
      }
    }
    const choiceTouch=await tap(target,label)
    if(step) {
      const confirmation=panel.locator('[data-tutorial-action="confirm-prompt"]:enabled').filter({visible:true}).first()
      await verifyCoachTarget(confirmation,step+'-confirm')
      const fold=panel.locator('.library-fold,.prompt-minimize,.board-control-minimize').filter({visible:true}).first()
      if(!inline||(await page.viewportSize()).width<1000) {
        // The two narrow adjacent buttons share a touch hit slop on phones.
        if(inline) {
          await panel.getByRole('button',{name:'任务说明'}).tap()
          const back=page.locator('.inline-prompt-info-overlay header button')
          await verifyCoachTarget(back,step+'-info')
          await back.tap()
          await verifyCoachTarget(confirmation,step+'-resume')
        }
        await fold.tap()
        const restore=inline?page.locator('.board-control-restore[data-tutorial-prompt-id="'+promptId+'"]')
          :panel.locator('.prompt-minimized-bar button')
        await verifyCoachTarget(restore,step+'-folded')
        await restore.tap()
        await verifyCoachTarget(confirmation,step+'-restored')
      }
      assert.equal((await observe()).prompts.find(p=>p.promptId===promptId)?.promptId,promptId)
    }
    const deadline=Date.now()+10000
    while(Date.now()<deadline) {
      const state=await observe()
      if(state.pending||!state.prompts.some(p=>p.promptId===promptId)) return {choiceTouch,confirmTouch:null}
      const confirm=panel.locator('[data-tutorial-action="confirm-prompt"]').filter({visible:true}).first()
      if(await confirm.count()&&await confirm.isEnabled()) {const confirmTouch=await tap(confirm,'confirm '+label);return {choiceTouch,confirmTouch}}
      await pause(80)
    }
    throw new Error('Chosen prompt neither submitted nor exposed its confirmation: '+label)
  }
  const practice=process.env.L12_TUTORIAL_PRACTICE
  const screen=process.env.L12_TUTORIAL_SIZE||'844x390'
  if(practice) {
    assert(practice==='campaign'||practice==='preparation')
    assert(['1366x768','844x390','390x844','667x375','568x320'].includes(screen))
    assert(!firstChapterOnly&&!effectSliceOnly&&process.env.L12_NOTIFICATION_SETTINGS_ONLY!=='1'&&process.env.L12_TUTORIAL_VISUAL_SLICE_ONLY!=='1')
  }
  const [width,height]=screen.split('x').map(Number)
  const settingsOnly=process.env.L12_NOTIFICATION_SETTINGS_ONLY==='1'
  const visualSliceOnly=process.env.L12_TUTORIAL_VISUAL_SLICE_ONLY==='1'
  report.mode=practice==='preparation'?'preparation-only':settingsOnly?'actual-settings-only':visualSliceOnly?'real-component-visual-slice':effectSliceOnly?'mobile-effect-full-chain-slice':firstChapterOnly?'first-act-victory':'five-act-campaign'
  async function inspectNotificationSettings(viewport) {
    assert.equal(await page.evaluate(()=>window.__notificationQA.requests),viewport.width===1366?0:1,
      'Permission must not be requested by import, connection, route changes or teaching')
    const mobileNavigation=page.getByRole('button',{name:'打开导航',exact:true}).filter({visible:true})
    if(await mobileNavigation.count()) await tap(mobileNavigation,'open existing mobile navigation')
    await tap(page.getByRole('button',{name:'设置',exact:true}).filter({visible:true}).first(),'open notification settings')
    const settings=page.locator('[data-ui-contract="l12-settings-all-features"]')
    const notificationRow=settings.locator('.setting-row').filter({hasText:'网页通知'})
    assert((await notificationRow.innerText()).includes('仅限此浏览器'))
    await tap(notificationRow.getByRole('button',{name:'开启此浏览器通知',exact:true}),'explicitly enable browser notifications')
    await page.waitForFunction(()=>window.__notificationQA.requests===1)
    await notificationRow.getByRole('button',{name:'关闭此浏览器通知',exact:true}).waitFor()
    const style=await settings.evaluate(async element=>{
      const mask=element.closest('.site-modal-mask')||element
      const animations=mask.getAnimations({subtree:true}).filter(animation=>Number.isFinite(animation.effect?.getComputedTiming().iterations))
      await Promise.all(animations.map(animation=>animation.finished.catch(()=>{})))
      return {maskOpacity:getComputedStyle(mask).opacity,background:getComputedStyle(element).backgroundColor}
    })
    assert(Number(style.maskOpacity)>=.99,'Capture only the settled notification settings, not its fade-in')
    await page.screenshot({path:path.join(out,viewport.width+'-notification-settings.png')})
    const toggleBounds=await notificationRow.getByRole('button').boundingBox()
    assert(toggleBounds&&toggleBounds.x>=0&&toggleBounds.y>=0&&toggleBounds.x+toggleBounds.width<=viewport.width+1
      &&toggleBounds.y+toggleBounds.height<=viewport.height+1,'Notification toggle must fit and be reachable')
    await tap(notificationRow.getByRole('button',{name:'关闭此浏览器通知',exact:true}),'disable browser notifications')
    assert.equal(await page.evaluate(()=>window.__notificationQA.requests),1,'Disabling or re-enabling granted permission never requests it again')
    await tap(settings.getByRole('button',{name:'关闭设置',exact:true}),'close notification settings')
    report.notificationSettings.push({viewport,explicitPermissionRequests:1,toggleBounds,style,
      scope:'real settings UI with controlled Notification API; not actual OS delivery or four live server event chains'})
  }
  for(const viewport of (effectSliceOnly ? effectViewports : [{width,height}])) {
    await page.setViewportSize(viewport)
    if(settingsOnly){await inspectNotificationSettings(viewport);report.cases.push({viewport,scope:'settings-only; no gameplay'});continue}
    if (practice==='preparation') {
      const {playPreparation}=await import('./tutorial-preparation-play.mjs')
      const capture=label=>page.screenshot({path:path.join(out,viewport.width+'-'+label+'.png')})
      await playPreparation({page,viewport,report,waitState,observe,tap,pause,guide,inspectGuide,readScene,choosePromptCard,capture})
      continue
    }
    const chapter={viewport,scenes:[]}
    const interruptions=viewport.width===667
    const action=async name=>tap(page.getByRole('button',{name,exact:true}).filter({visible:true}).first(),name)
    const slot=(row,slot)=>page.locator('[data-player-index="0"] .formation-slot.available[data-tutorial-row="'+row+'"]'+(slot==null?'':'[data-tutorial-slot="'+slot+'"]')).first()
    const selectUnit=async (card,move=false)=>{
      const id=card.instanceId
      const sel=(move?'[data-tutorial-anchor="field-slot"]':'.hand-card-wrap')+'[data-tutorial-card-instance="'+id+'"]'
      await tap(page.locator(sel).filter({visible:true}).first(),'select '+card.name)
      const button=await visibleAction(move?'move':'play-card',id)
      const openSlots=page.locator('[data-player-index="0"] .formation-slot.available').first()
      const panel=page.getByRole('button',{name:move?'移动':'打出',exact:true}).filter({visible:true}).first()
      await button.or(openSlots).or(panel).first().waitFor()
      if(!await openSlots.isVisible()) await tap(await button.isVisible()?button:panel,'formation action')
    }
    const sample=async name=>{
      await pause(320)
      const s=await observe()
      const row={name,matchId:s.matchId,phase:s.phase,lesson:s.tutorial?.lessonId,step:s.tutorial?.stepId,done:s.learning?.done,
        hp:s.self?.master.hp,ready:s.self?.morale.filter(c=>!c.tapped).length,revision:s.revision}
      chapter.scenes.push(row)
      console.log('STEP',name,row.step,row.done)
      await page.screenshot({path:path.join(out,name+'.png')})
      return s
    }
    const start=async lesson=>{
      const s=await waitState(s=>s.tutorial?.lessonId===lesson&&!s.pending,'enter '+lesson,20000)
      assert(!s.gm)
      return s
    }
    async function finish(lesson,count) {
      await waitState(s=>s.tutorial?.lessonId===lesson&&s.learning?.version===3&&s.learning.done===count&&!s.pending,'saved '+lesson,22000)
      await page.locator(lesson==='breach'?'.game-over[role=dialog]':'.trial-conclusion').waitFor()
      const final=await sample(lesson+'-result')
      assert.equal(final.tutorial.status,'completed')
      return final
    }
    async function advance(lesson){
      await tap(page.locator('[data-next-scene]'),'continue to '+lesson)
      return start(lesson)
    }
    const entry=page.locator('.tutorial-page [data-scene=breach]')
    await entry.waitFor()
    await entry.scrollIntoViewIfNeeded()
    assert.equal(await page.locator('.tutorial-page nav button').count(),5)
    assert.equal(await page.locator('.tutorial-page nav button:disabled').count(),4)
    if(process.env.L12_TUTORIAL_REAL_CARD_ART==='1') {
      const cover=page.locator('.tutorial-page .portrait img')
      await cover.waitFor()
      // The component can replace its thumbnail with a higher-resolution node.
      // Inspect the live image instead of decoding a detached source.
      await page.waitForFunction(()=>{
        const img=document.querySelector('.tutorial-page .portrait img')
        return img?.complete&&img.naturalWidth>0&&getComputedStyle(img).visibility==='visible'
      })
    }
    await sample('opening')
    if(visualSliceOnly){report.cases.push(chapter);continue}
    await tap(entry,'first act')
    const breach=await start('breach')
    await page.locator('[data-trial-cue]').waitFor()
    const ids=Object.keys(breach.legalAttackTargets).filter(id=>breach.legalAttackTargets[id].includes('master'))
    assert.equal(ids.length,2)
    if(viewport.width<500)ids.reverse()
    for(const [i,id] of ids.entries()){
      const attacker=page.locator('[data-tutorial-anchor="field-slot"][data-tutorial-card-instance="'+id+'"]').filter({visible:true}).first()
      await tap(attacker,'select attacker')
      await tap(await visibleAction('attack',id),'attack')
      await tap(page.locator('[data-player-index="1"] .mini-master.targetable'),'master')
      await waitState(s=>!s.pending&&s.enemy.master.hp===1-i,'one damage')
      if(!i){
        await page.locator('[data-first-strike=false]').waitFor()
        await sample('independent')
        await tap(attacker,'inspect rested attacker')
        assert.match(await page.locator('[data-trial-cue]').innerText(),/已休整/)
      }
    }
    assert.equal((await finish('breach',1)).winner,0)
    if(firstChapterOnly){await action('返回教学');await waitState(s=>!s.matchId&&!s.room,'left first act');report.cases.push(chapter);continue}
    await action('第二幕 · 赶到前排')
    for(const scene of ['deploy','move']){
      let initial=scene==='deploy'?await start(scene):await advance(scene)
      if(scene==='move'&&interruptions){
        await guide().waitFor()
        await selectUnit(initial.self.field[1][1],true)
        await tap(slot(1,0),'legal lateral move')
        await settleTo(s=>s.tutorial?.status==='completed','lateral result')
        await page.getByText('还在后排',{exact:true}).waitFor()
        assert.equal((await sample('lateral')).learning.done,2)
        assert.equal(await page.locator('[data-next-scene]').count(),0)
        await action('重试这一幕')
        initial=await waitState(s=>s.tutorial?.lessonId==='move'&&!s.pending&&s.matchId!==initial.matchId,'retry move')
      }
      await guide().waitFor()
      await sample(scene)
      const card=scene==='deploy'?initial.self.hand.find(c=>c.cardId==='ST01-05'):initial.self.field[1][1]
      assert.equal(card.cardId,'ST01-05')
      assert.equal(await guide().getAttribute('data-tutorial-reading'),'false')
      await selectUnit(card,scene==='move')
      await tap(slot(0,1),'legal front')
      await settleTo(s=>s.tutorial?.status==='completed',scene)
      const state=await finish(scene,scene==='deploy'?2:3)
      assert.equal(state.self.field[0][1].instanceId,card.instanceId)
      assert.equal(state.self.field[0][1].troops,card.troops)
      if(scene==='deploy')assert.equal(state.self.morale.filter(c=>!c.tapped).length,0)
      assert.equal(Boolean(state.legalAttackTargets?.[card.instanceId]?.length),scene==='move')
      assert.equal(initial.self.morale.filter(c=>!c.tapped).length-state.self.morale.filter(c=>!c.tapped).length,scene==='deploy'?3:1)
    }
    const ambush=await advance('ambush')
    await page.locator('[data-trial-cue]').waitFor()
    await sample('ambush')
    async function block(s){
      await tap(page.locator('.hand-card-wrap[data-tutorial-card-instance="'+s.self.hand[0].instanceId+'"]').filter({visible:true}).first(),'block with Nie')
      await tap(await visibleAction('confirm-defense'),'confirm defense')
    }
    await block(ambush)
    assert.equal((await finish('ambush',4)).self.master.hp,10)
    await advance('last-stand')
    await page.locator('[data-trial-cue]').waitFor()
    await tap(await visibleAction('decline-defense'),'take lethal hit')
    await page.locator('.game-over[role=dialog]').waitFor()
    const loss=await sample('defeat')
    assert.equal(loss.winner,1)
    assert.equal(loss.learning.done,4)
    await action('重试这一幕')
    const retry=await waitState(s=>s.tutorial?.lessonId==='last-stand'&&s.matchId!==loss.matchId&&!s.pending,'retry')
    await page.locator('[data-trial-cue]').waitFor()
    await block(retry)
    assert.equal((await finish('last-stand',5)).self.master.hp,1)
    await advance('response')
    await guide().waitFor()
    await sample('artifact')
    const responseStart=await waitState(s=>s.tutorial?.lessonId==='response'&&!s.pending,'response chapter')
    const responseTransportStart=report.transport.length
    await page.waitForURL('**/game')
    const responseReadings=[]
    assert.equal(responseStart.tutorial.version,2)
    assert.equal(responseStart.tutorial.recipeId,'public-response-v1')
    assert.equal(responseStart.self.hand.length,2,'Public response starts with only two necessary hand cards')
    assert.equal(responseStart.self.field.flat().filter(Boolean).length,0)
    assert.equal(responseStart.tutorial.focus.legionInstanceId,null,'Future library identity is not disclosed')
    const responseCounter=responseStart.self.hand.find(c=>c.cardId==='ST01-10')
    assert(responseCounter)
    assert.equal(responseStart.learning.done,5)
    await readScene(viewport,'response-artifact',responseReadings)
    await tap(page.locator('[data-player-index="0"] [data-l12-zone="relic"]'),'open Shanhe abilities')
    await tap(page.locator('[data-tutorial-ability="artifactSearch"]').filter({visible:true}),'activate actual artifact search')
    const costState=await settleTo(s=>s.tutorial?.stepId==='response-search-cost','artifact cost')
    await readScene(viewport,'response-search-cost',responseReadings)
    const discardPrompt=costState.prompts.find(p=>p.playerIndex===0&&p.kind==='active-target'
      &&p.sourceInstanceId===costState.tutorial.focus.artifactInstanceId&&p.presentation?.paymentStatus==='pending')
    const discardCard=costState.self.hand.find(c=>c.instanceId===costState.tutorial.focus.costCardInstanceId)
    assert(discardCard&&discardPrompt?.validChoices.includes(discardCard.instanceId))
    const discardTransportStart=report.transport.length
    const discardInteraction=await choosePromptCard(discardPrompt.promptId,discardCard.instanceId,'pay actual discard cost','discard')
    const searchState=await settleTo(s=>s.tutorial?.stepId==='response-search-pick','real search')
    const discardAck=await waitCommandAck(discardTransportStart,entry=>entry.command==='resolvePrompt'
      &&entry.promptId===discardPrompt.promptId,costState.revision,'Shanhe hand discard cost')
    assert(searchState.self.graveyard.some(card=>card.instanceId===discardCard.instanceId),'Paid hand card reaches authoritative graveyard')
    assert.deepEqual(discardAck.selectedValues,[discardCard.instanceId],'Exact touched hand cost is sent to the server')
    report.effectReceipts.push({type:'hand-card-cost',abilityId:'S01-0117:ability:active:ba48403c4da1e24c',viewport,touchStart:discardInteraction.choiceTouch,
      prompt:{promptId:discardPrompt.promptId,kind:discardPrompt.kind,minChoose:discardPrompt.minChoose,maxChoose:discardPrompt.maxChoose},
      ack:discardAck,readback:{revision:searchState.revision,stepId:searchState.tutorial.stepId,
        selectedCard:{instanceId:discardCard.instanceId,cardId:discardCard.cardId},zone:'graveyard',
        present:searchState.self.graveyard.some(card=>card.instanceId===discardCard.instanceId),nextPromptKind:searchState.prompts.find(p=>p.playerIndex===0)?.kind}})
    await readScene(viewport,'response-search-pick',responseReadings)
    assert.match(await guide().innerText(), /选择聂隐娘加入手牌/)
    const legionId=searchState.tutorial.focus.legionInstanceId
    const searchPrompt=searchState.prompts.find(p=>p.playerIndex===0&&p.validChoices.includes(legionId))
    assert(searchPrompt.validChoices.includes(legionId))
    // The compact coach recommends a card. Verify alternatives on the live
    // prompt and its actual controls instead of relying on old explanatory text.
    const alternatives=searchPrompt.validChoices.filter(id=>id!==legionId)
    assert(alternatives.length>0,'The recommendation must not restrict other legal choices')
    for(const id of alternatives) {
      const option=page.locator('[data-tutorial-choice="'+id+'"]').filter({visible:true}).first()
      await option.waitFor()
      assert(await option.isEnabled(),'A legal alternative must still be selectable')
    }
    assert.equal(searchPrompt.data[legionId+':cardId'],'ST01-08')
    const handBeforeSearch=searchState.self.hand.map(card=>card.instanceId)
    const searchTransportStart=report.transport.length
    const searchInteraction=await choosePromptCard(searchPrompt.promptId,legionId,'select Nie from actual search','search')
    const orderState=await settleTo(s=>s.tutorial?.stepId==='response-search-order','remaining library order')
    const searchAck=await waitCommandAck(searchTransportStart,entry=>entry.command==='resolvePrompt'
      &&entry.promptId===searchPrompt.promptId,searchState.revision,'Shanhe private library search choice')
    assert.deepEqual(searchAck.selectedValues,[legionId],'Search sends the exact touched private library card')
    assert(!handBeforeSearch.includes(legionId)&&orderState.self.hand.some(card=>card.instanceId===legionId),
      'The exact searched legion enters the owner hand after authoritative ACK')
    assert(orderState.self.relic?.instanceId===searchState.tutorial.focus.artifactInstanceId&&orderState.self.relic.tapped,
      'Shanhe source remains tapped after the search step')
    report.effectReceipts.push({type:'library-search-pick',abilityId:'S01-0117:ability:active:ba48403c4da1e24c',viewport,
      touchStart:searchInteraction.choiceTouch,prompt:{promptId:searchPrompt.promptId,kind:searchPrompt.kind,
        minChoose:searchPrompt.minChoose,maxChoose:searchPrompt.maxChoose,validChoices:searchPrompt.validChoices},ack:searchAck,
      readback:{revision:orderState.revision,stepId:orderState.tutorial.stepId,selectedCardInstanceId:legionId,
        selectedCardId:orderState.self.hand.find(card=>card.instanceId===legionId)?.cardId,zone:'hand',sourceTapped:true,
        nextPromptKind:orderState.prompts.find(prompt=>prompt.playerIndex===0)?.kind}})
    await readScene(viewport,'response-search-order',responseReadings)
    const orderPrompt=orderState.prompts.find(prompt=>prompt.playerIndex===0&&prompt.kind==='order')
    assert(orderPrompt&&orderPrompt.data?.placementMode==='all-top-bottom','Shanhe remainder uses the private all-top-or-bottom order prompt')
    const originalOrder=[...orderPrompt.validChoices]
    assert(originalOrder.length>=2&&new Set(originalOrder).size===originalOrder.length,'Shanhe order prompt carries the distinct remaining cards')
    assert(originalOrder.every(id=>orderPrompt.data[id+':cardId']),'Owner prompt carries private card detail for every remainder')
    assert.equal(orderState.self.libraryTop??null,null,'Ordinary player projection does not expose the private library top')
    await verifyCoachTarget(page.locator('[data-tutorial-action="place-all-top"]').filter({visible:true}),'order')
    const orderCards=page.locator('.all-placement-row .prompt-card-candidate')
    assert.equal(await orderCards.count(),originalOrder.length,'Every private remainder has one visible order card')
    const firstSwapTouch=await tap(orderCards.nth(0),'select first remainder for a real order swap')
    const secondSwapTouch=await tap(orderCards.nth(1),'swap first two remainders by touch')
    const submittedOrder=[originalOrder[1],originalOrder[0],...originalOrder.slice(2)]
    const orderTransportStart=report.transport.length
    const orderConfirmTouch=await tap(page.locator('[data-tutorial-action="place-all-top"]').filter({visible:true}),'return reordered actual remainder to top')
    const coverState=await waitState(s=>s.tutorial?.stepId==='response-cover'&&!s.pending,'response cover after authoritative library order')
    const orderAck=await waitCommandAck(orderTransportStart,entry=>entry.command==='resolvePrompt'
      &&entry.promptId===orderPrompt.promptId,orderState.revision,'Shanhe private library order placement')
    assert.deepEqual(orderAck.topCardInstanceIds,submittedOrder,'Submitted top order matches the exact touch-swapped order')
    assert.deepEqual(orderAck.bottomCardInstanceIds,[],'No remainder is submitted to the library bottom')
    assert.deepEqual([...orderAck.topCardInstanceIds].sort(),[...originalOrder].sort(),'Placement preserves the full inspected remainder set')
    assert(!coverState.prompts.some(prompt=>prompt.promptId===orderPrompt.promptId),'Accepted private order prompt is closed')
    assert(coverState.self.hand.some(card=>card.instanceId===legionId),'Searched legion stays in the owner hand after placement')
    assert(originalOrder.every(id=>!coverState.self.hand.some(card=>card.instanceId===id)
      &&!coverState.self.graveyard.some(card=>card.instanceId===id)
      &&!coverState.self.field.flat().some(card=>card?.instanceId===id)),'Every unselected inspected card remains outside public and hand zones')
    assert(coverState.self.relic?.instanceId===searchState.tutorial.focus.artifactInstanceId&&coverState.self.relic.tapped,
      'Shanhe source remains tapped after the full search and order chain')
    const reorderEvent=[...coverState.recentEvents].reverse().find(event=>event.type==='reorder')
    assert(reorderEvent&&reorderEvent.text===`将 ${originalOrder.length} 张牌放回牌库顶部、0 张牌放回牌库底部`,
      'Authoritative event confirms the accepted placement count and destination')
    assert.equal(coverState.self.libraryTop??null,null,'Final ordinary projection still keeps the exact library order private')
    report.effectReceipts.push({type:'library-order-placement',abilityId:'S01-0117:ability:active:ba48403c4da1e24c',viewport,
      touchStart:firstSwapTouch,swapTouch:secondSwapTouch,confirmation:orderConfirmTouch,
      prompt:{promptId:orderPrompt.promptId,kind:orderPrompt.kind,placementMode:orderPrompt.data.placementMode,
        minChoose:orderPrompt.minChoose,maxChoose:orderPrompt.maxChoose,originalOrder},ack:orderAck,
      readback:{revision:coverState.revision,stepId:coverState.tutorial.stepId,submittedOrder,destination:'library-top',
        preservedSet:true,sourceTapped:true,reorderEvent:{type:reorderEvent.type,text:reorderEvent.text},
        ownerProjectionLibraryTopHidden:true,serverReceiptBoundary:'Submitted order and accepted count; the browser projection does not expose the authoritative private library order.',
        opponentProjectionBoundary:'Not observed in this one-client UI chain.',
        combinedEngineEvidence:['NewSystemsTests.ShanheShejituReusesObservingStarsAllTopBottomOrdering',
          'LibraryPlacementTransactionTests.RestoredOrderCompletesExactlyOnceAndDoesNotRevealCards']}})
    for(const [stage,card,row] of [['response-cover',responseCounter,1]]) {
      await waitState(s=>s.tutorial?.stepId===stage&&!s.pending,stage)
      await readScene(viewport,stage,responseReadings)
      await page.locator('.tutorial-detail-mask').waitFor({state:'detached'})
      await inspectGuide(viewport,stage+' select')
      await tap(page.locator('.hand-card-wrap[data-tutorial-card-instance="'+card.instanceId+'"]'),'response card '+card.name)
      const action=await visibleAction('play-card',card.instanceId)
      if(await action.count())await tap(action,'play '+card.name)
      const slot=page.locator('[data-player-index="0"] .formation-slot.available[data-tutorial-row="'+row+'"]')
      await slot.first().waitFor()
      await tap(slot.first(),'response legal position')
      await settleTo(s=>s.tutorial?.stepId!==stage,stage+' paid')
    }
    const prepared=await waitState(s=>s.tutorial?.stepId==='response-end-turn'&&!s.pending,'response covered')
    const covered=prepared.self.field.flat().find(c=>c?.instanceId===responseCounter.instanceId)
    assert(covered?.hidden&&covered.identityKnown,'Own covered identity remains visible to its owner')
    assert.equal(prepared.self.morale.filter(c=>c.tapped).length-responseStart.self.morale.filter(c=>c.tapped).length,2)
    await readScene(viewport,'response-end-turn',responseReadings)
    await tap(await visibleAction('end-turn'),'response end turn')
    const defenseState=await settleTo(s=>s.tutorial?.stepId==='response-defend','real defense before response')
    await readScene(viewport,'response-defend',responseReadings)
    await tap(await visibleAction('decline-defense'),'retain hand and take actual attack')
    const counterWindow=await settleTo(s=>s.tutorial?.stepId==='response-choose','real after-attack counter window')
    assert.equal(counterWindow.self.master.hp,defenseState.self.master.hp-1,'Attack resolves before Dark Passage response')
    await readScene(viewport,'response-choose',responseReadings)
    await inspectGuide(viewport,'counter real target')
    const usePrompt=counterWindow.prompts.find(p=>p.playerIndex===0)
    await choosePromptCard(usePrompt.promptId,usePrompt.validChoices.includes('mode:use')?'mode:use':responseCounter.instanceId,'activate covered counter')
    const returnState=await waitState(s=>s.tutorial?.stepId==='response-return'&&!s.pending,'return payment')
    const returnPrompt=returnState.prompts.find(p=>p.playerIndex===0)
    assert(returnPrompt?.kind==='target-morale'&&returnPrompt?.data?.choiceMode==='resource-selection'
      &&returnPrompt.sourceInstanceId===responseCounter.instanceId,
    'Dark Passage return cost must use its bound target-morale resource selection')
    await readScene(viewport,'response-return',responseReadings)
    const detailToggle=guide().locator('.coach-detail')
    await tap(detailToggle,'read the return-cost explanation')
    await guide().locator('#response-explanation').waitFor()
    assert.match(await guide().innerText(),/返还|返回士气牌库/)
    assert.doesNotMatch(await guide().innerText(),/确认支付后，所选士气转为休整/)
    await page.screenshot({path:path.join(out,viewport.width+'-response-return-payment.png')})
    await tap(detailToggle,'close the return-cost explanation')
    await guide().locator('#response-explanation').waitFor({state:'hidden'})
    const returnReady=await observe()
    assert.equal(returnReady.revision,returnState.revision,'Reading the return explanation must not mutate authoritative gameplay')
    assert(returnReady.prompts.some(prompt=>prompt.promptId===returnPrompt.promptId),'Return prompt remains active until the player acts')
    const returnTransportStart=report.transport.length
    const returnInteraction=await resolveOwnPrompt()
    const summonState=await settleTo(s=>s.tutorial?.stepId==='response-summon','hand legion choice')
    const returnAck=await waitCommandAck(returnTransportStart,entry=>entry.command==='resolvePrompt'
      &&entry.promptId===returnPrompt.promptId,returnState.revision,'Dark Passage morale return')
    const returnedIds=returnInteraction.selectionTouches.map(touch=>touch.target.tutorialPaymentResource).filter(Boolean)
    assert.equal(returnedIds.length,returnPrompt.minChoose,'Every returned morale is tied to its touched instance')
    assert.deepEqual(returnAck.selectedValues,returnedIds,'Declared return matches the exact touched resource instances')
    assert(returnedIds.every(id=>summonState.self.morale.some(card=>card.instanceId===id)),
      'Return selection remains an uncommitted declaration until all Dark Passage targets are valid')
    const returnReceipt={type:'resource-return',abilityId:'ST01-10:ability:reaction:6c595d8cfc22fc59',viewport,touchStart:returnInteraction.selectionTouches[0],
      confirmation:returnInteraction.confirmTouch,
      prompt:{promptId:returnPrompt.promptId,kind:returnPrompt.kind,minChoose:returnPrompt.minChoose,maxChoose:returnPrompt.maxChoose,
        choiceMode:returnPrompt.data?.choiceMode},ack:returnAck,
      declarationReadback:{revision:summonState.revision,stepId:summonState.tutorial.stepId,returnedIds,
        selectedStillPresentBeforeCommit:returnedIds.every(id=>summonState.self.morale.some(card=>card.instanceId===id)),
        nextPromptKind:summonState.prompts.find(p=>p.playerIndex===0)?.kind}}
    await readScene(viewport,'response-summon',responseReadings)
    const handPrompt=summonState.prompts.find(p=>p.playerIndex===0)
    const handTransportStart=report.transport.length
    const handInteraction=await choosePromptCard(handPrompt.promptId,legionId,'select hand Nie','summon')
    const positionState=await settleTo(s=>s.tutorial?.stepId==='response-position','entry position')
    const handAck=await waitCommandAck(handTransportStart,entry=>entry.command==='resolvePrompt'
      &&entry.promptId===handPrompt.promptId,summonState.revision,'Dark Passage hand legion choice')
    assert.deepEqual(handAck.selectedValues,[legionId],'Hand declaration contains the exact touched legion')
    await readScene(viewport,'response-position',responseReadings)
    const slotPrompt=positionState.prompts.find(p=>p.playerIndex===0)
    const slotTransportStart=report.transport.length
    const slotTouch=await tap(page.locator('[data-player-index="0"] .formation-slot.available[data-tutorial-row="0"]').first(),'choose real empty front slot')
    const responseFinal=await completedFrame('response',responseStart.matchId,responseTransportStart)
    const slotAck=await waitCommandAck(slotTransportStart,entry=>entry.command==='resolvePrompt'
      &&entry.promptId===slotPrompt.promptId,positionState.revision,'Dark Passage entry slot')
    assert.equal(responseFinal.result.field.flat().find(c=>c?.instanceId===legionId).tapped,false)
    assert.equal(responseFinal.result.masterHp,defenseState.self.master.hp-1,'Counter does not erase committed attack damage')
    assert(responseFinal.result.graveyard.some(c=>c.instanceId===responseCounter.instanceId))
    assert(responseFinal.result.graveyard.some(c=>c.instanceId===discardCard.instanceId))
    assert(returnedIds.every(id=>!responseFinal.result.morale.some(card=>card.instanceId===id)
      &&responseFinal.result.moraleDeck.some(card=>card.instanceId===id)),
    'Committed Dark Passage cost leaves morale and returns the exact selected card to its authoritative deck')
    returnReceipt.readback={revision:responseFinal.revision,stepId:responseFinal.tutorial.stepId,returnedIds,
      remainingMorale:responseFinal.result.morale,returnedToMoraleDeck:responseFinal.result.moraleDeck.filter(card=>returnedIds.includes(card.instanceId)),
      status:responseFinal.tutorial.status}
    report.effectReceipts.push(returnReceipt)
    const entered=responseFinal.result.field.flat().find(c=>c?.instanceId===legionId)
    const selectedRow=Number(slotTouch.target.tutorialRow),selectedSlot=Number(slotTouch.target.tutorialSlot)
    assert(slotTouch.target.tutorialRow!==null&&slotTouch.target.tutorialSlot!==null,'Slot touch exposes its actual board coordinate')
    assert.equal(responseFinal.result.field[selectedRow]?.[selectedSlot]?.instanceId,legionId,'Legion enters the precise touched slot')
    report.effectReceipts.push({type:'hand-card-to-board-slot',abilityId:'ST01-10:ability:reaction:6c595d8cfc22fc59',viewport,touchStart:handInteraction.choiceTouch,
      slotTouch,handPrompt:{promptId:handPrompt.promptId,kind:handPrompt.kind},slotPrompt:{promptId:slotPrompt.promptId,kind:slotPrompt.kind},
      acknowledgements:[handAck,slotAck],readback:{revision:responseFinal.revision,stepId:responseFinal.tutorial.stepId,
        selectedCardInstanceId:legionId,enteredCard:entered,row:selectedRow,slot:selectedSlot,zone:'field',active:entered?.tapped===false,status:responseFinal.tutorial.status}})
    await finish('response',6)
    let fifth=await advance('command')
    if(interruptions){
      await page.locator('[data-command-goal]').waitFor()
      assert.equal((await sample('early-exit')).learning.done,6)
      await action('返回教学主线')
      await waitState(s=>!s.matchId&&!s.room&&!s.pending,'exit before opening')
      const resume=page.locator('.tutorial-page [data-scene=command]')
      await resume.waitFor()
      assert.equal(await page.getByText('房间已关闭',{exact:true}).count(),0)
      await resume.scrollIntoViewIfNeeded()
      await tap(resume,'resume fifth act')
      const prior=fifth
      fifth=await start('command')
      assert.notEqual(fifth.matchId,prior.matchId)
      assert.equal(fifth.learning.done,6)
    }
    const objective=page.locator('[data-command-goal]')
    await objective.waitFor()
    const initialFifth=await sample('command')
    const countBeforeHelp=report.transport.filter(t=>t.type==='gameAction').length
    for(const name of ['提示','怎么做','收起'])await tap(objective.getByRole('button',{name,exact:true}),'ask '+name)
    assert.equal((await observe()).revision,initialFifth.revision)
    assert.equal(report.transport.filter(t=>t.type==='gameAction').length,countBeforeHelp)
    const first=![390,667].includes(viewport.width)
    for(let i=0;i<12;i++){
      const s=await waitState(s=>!s.pending,'setup')
      if(s.phase==='Mulligan')break
      const p=s.prompts.find(p=>p.playerIndex===0)
      assert(p)
      if(p.kind==='disaster-reveal')await tap((await visibleAction('confirm-prompt')),'reveal')
      else await choosePromptCard(p.promptId,p.kind==='initiative'?(first?'first':'second'):p.validChoices[0],p.kind)
      await waitState(s=>!s.pending&&!s.prompts.some(other=>other.promptId===p.promptId),'advance '+p.kind)
    }
    await sample('mulligan')
    await tap(await visibleAction('keep-all-mulligan'),'keep hand')
    const open=await settleTo(s=>s.tutorial?.stepId==='command-open','first main')
    assert.equal(open.learning.done,6)
    await sample('own-turn')
    let leader
    if(!first){
      leader=open.self.hand.find(c=>c.cardId==='ST01-09')
      await selectUnit(leader)
      await tap(slot(1,1),'rear')
      const choice=await settleTo(s=>s.prompts.some(p=>p.validChoices?.includes('mode:none')),'optional draw')
      const p=choice.prompts.find(p=>p.validChoices?.includes('mode:none'))
      await choosePromptCard(p.promptId,'mode:none','decline optional draw')
      await settleTo(s=>s.tutorial?.stepId==='command-open','still first turn')
    }
    await tap(await visibleAction('end-turn'),'end opening turn')
    const decide=await settleTo(s=>s.tutorial?.stepId==='command-decide','next decision')
    assert.equal(decide.matchId,fifth.matchId)
    assert.equal(decide.learning.done,6)
    assert(decide.enemy.field.flat().some(c=>c?.cardId==='ST04-09'))
    await sample('decision')
    if(interruptions){
      await page.reload({waitUntil:'domcontentloaded'})
      const returned=await waitState(s=>s.status==='online'&&s.matchId===decide.matchId&&s.tutorial?.stepId==='command-decide'&&!s.pending,'resume exact decision',25000)
      assert.equal(returned.learning.done,6)
      assert.equal(returned.revision,decide.revision)
      await objective.waitFor()
      await sample('reconnected')
    }
    await selectUnit(first?decide.self.hand.find(c=>c.cardId==='ST01-05'):leader,!first)
    await tap(slot(0,1),'decide')
    await settleTo(s=>s.tutorial?.status==='completed','lesson completion')
    const finished=await finish('command',7)
    assert.equal(finished.phase,'Main')
    assert.equal(finished.matchId,fifth.matchId)
    assert.equal(finished.self.field[0][1].cardId,first?'ST01-05':'ST01-09')
    await action('返回教学')
    await waitState(s=>!s.matchId&&!s.pending&&!s.room,'graduate')
    await page.getByText('五幕已完成',{exact:true}).waitFor()
    const hub=await sample('graduated')
    assert(!/房间已关闭|已离开结算并返回大厅/.test(hub.notice||''),'graduation should not report a room failure')
    assert.equal(await page.getByText('房间已关闭',{exact:true}).count(),0)
    assert.equal(await page.locator('.tutorial-page nav button:disabled').count(),0)
    assert.equal(report.transport.filter(t=>t.type==='createTutorial'&&t.direction==='sent').length,interruptions?10:8)
    assert(!report.transport.some(t=>['joinMatchmaking','createRoom','joinRoom'].includes(t.type)))
    chapter.handoff={roomCleared:true,automaticNormalGameRequests:0}
    report.cases.push(chapter)
  }
  assert.deepEqual(report.errors,[])
  if(effectSliceOnly) {
    assert.equal(report.effectReceipts.length,5,'Five exact effect interactions in this explicit independent mobile direction')
    for(const {width} of effectViewports) assert.deepEqual(report.effectReceipts.filter(row=>row.viewport.width===width).map(row=>row.type).sort(),
      ['hand-card-cost','hand-card-to-board-slot','library-order-placement','library-search-pick','resource-return'])
    assert(report.effectReceipts.every(row=>row.touchStart.input==='touchscreen'),'Every accepted effect interaction begins with native touch')
  }
  report.sourceAfter=hashes()
  assert.deepEqual(report.sourceAfter,report.sourceBefore,'Product source changed during acceptance')
  report.status=visualSliceOnly?'CAPTURED':'GREEN'
} catch(error) {
  report.status='FAILED'; report.failure=String(error.message)
  if(page){try{report.lastObservation=await observe();report.visibleButtons=await page.getByRole('button').allTextContents();await page.screenshot({path:path.join(out,'failure.png')})}catch{}}
  process.exitCode=1
} finally {
  fs.writeFileSync(path.join(out,'report-before-cleanup.json'),JSON.stringify(report,null,2)+'\n')
  if(page) await page.goto('about:blank',{waitUntil:'commit',timeout:5000}).catch(()=>{})
  if(context) {
    report.browserClosed=await Promise.race([context.close().then(()=>true,()=>false),pause(8000).then(()=>false)])
    if(!report.browserClosed){
      report.cleanupWarning='Graceful owned QA browser close timed out; exact-profile process cleanup used'
      try {
        const cleanup=JSON.parse(execFileSync(process.env.L12_PWSH||'pwsh',['-NoProfile','-NonInteractive','-Command',
          `$ownedProfile=[IO.Path]::GetFullPath($env:L12_OWNED_QA_PROFILE); $roots=@(Get-CimInstance Win32_Process -Filter "Name = 'msedge.exe'" | Where-Object {$_.ParentProcessId -eq [int]$env:L12_OWNED_QA_PARENT -and $_.CommandLine -and $_.CommandLine.Contains($ownedProfile)}); foreach($p in $roots){Stop-Process -Id $p.ProcessId -ErrorAction Stop}; $left=@(Get-CimInstance Win32_Process -Filter "Name = 'msedge.exe'" | Where-Object {$_.CommandLine -and $_.CommandLine.Contains($ownedProfile)}); @{stopped=@($roots | ForEach-Object {$_.ProcessId});remaining=@($left | ForEach-Object {$_.ProcessId})} | ConvertTo-Json -Compress`],
          {encoding:'utf8',timeout:12000,env:{...process.env,L12_OWNED_QA_PROFILE:path.join(cache,'profile'),L12_OWNED_QA_PARENT:String(process.pid)}}))
        report.browserCleanup=cleanup
        report.browserClosed=cleanup.stopped.length>0&&cleanup.remaining.length===0
      }catch(error){report.browserCleanupError=String(error.message)}
      if(!report.browserClosed) report.status='FAILED'
    }
  }
  report.viteClosed=!vite
  if(vite) {
    const result=await Promise.race([
      Promise.resolve().then(()=>vite.close()).then(()=>({closed:true}),error=>({closed:false,error:String(error.message)})),
      pause(8000).then(()=>({closed:false,error:'Vite close exceeded 8 seconds'})),
    ])
    report.viteClosed=result.closed&&!vite.httpServer?.listening
    if(!report.viteClosed){report.viteCleanupError=result.error||'Vite remains listening after close';report.status='FAILED'}
  }
  if(!hostDone) host.kill()
  if(!hostDone) await Promise.race([new Promise(resolve=>host.once('exit',resolve)),pause(5000)])
  fs.closeSync(hostLog)
  report.hostExited=hostDone
  if(!['GREEN','CAPTURED'].includes(report.status)||!report.hostExited) process.exitCode=1
  fs.writeFileSync(path.join(out,'report.json'),JSON.stringify(report,null,2)+'\n')
  console.log(JSON.stringify({status:report.status,cases:report.cases.length,failure:report.failure,hostExited:report.hostExited}))
}
