// Real App and lazy GamePage on loopback. Only the connection snapshots are synthetic.
import assert from 'node:assert/strict'
import path from 'node:path'
import { execFileSync } from 'node:child_process'
import { createServer } from 'vite'
import { chromium } from 'playwright'

const out = process.env.L12_QA_OUT
const profile = process.env.L12_BROWSER_PROFILE
const cacheDir = process.env.L12_VITE_CACHE_DIR
const root = path.resolve(import.meta.dirname, '..')
assert.ok(out && profile && cacheDir && process.env.TEMP)
execFileSync(process.env.L12_PWSH || 'pwsh.exe', ['-NoProfile', '-Command',
  '. $env:L12_STORAGE_GUARD; @($env:L12_QA_OUT,$env:L12_VITE_CACHE_DIR,$env:L12_BROWSER_PROFILE,$env:TEMP) | ForEach-Object { Assert-L12GeneratedPath -Path $_ -Purpose "Opening QA" }'],
{ env: { ...process.env, L12_STORAGE_GUARD: path.resolve(root, '../ops/windows/L12GeneratedStorage.ps1') } })
const server = await createServer({ root, configLoader:'runner', cacheDir, logLevel:'error',
  server:{ host:'127.0.0.1', port:0, hmr:false } })
let context
try {
  await server.listen()
  const base = 'http://127.0.0.1:' + server.httpServer.address().port
  context = await chromium.launchPersistentContext(profile, { headless:true, channel:'msedge',
    args:['--disable-background-networking'], viewport:{ width:1280, height:720 } })
  const page = context.pages()[0] ?? await context.newPage()
  const errors = []
  const tools = new Set()
  page.on('request', request => {
    const name = new URL(request.url()).pathname.split('/').pop()
    if (['GmPanel.vue','TournamentRefereePanel.vue','SingleCardPicker.vue','CardChoiceField.vue'].includes(name)) tools.add(name)
  })
  page.on('pageerror', error => { console.error(error.message); errors.push(error.name) })
  await page.route('**/*', route => {
    const url = new URL(route.request().url())
    if (url.origin !== base) return route.abort()
    if (url.pathname.startsWith('/api/')) return route.fulfill({ status:200, json:{} })
    return route.continue()
  })
  await page.goto(base + '/', { waitUntil:'domcontentloaded' })
  await page.waitForSelector('#app[data-v-app]')
  await page.evaluate(async () => {
    const { router } = await import('/src/router/index.ts')
    await router.isReady()
    const { l12State } = await import('/src/l12/net.ts')
    const audio = await import('/src/l12/audioPreferences.ts')
    window.motion = value => { audio.audioPreferences.animation = value; audio.syncAudioStore() }
    window.state = l12State
    window.router = router
    Object.assign(l12State, { status:'online', connectionIssue:'none', recoveryPhase:'snapshot-acknowledged',
      connectionGeneration:1, spectating:false, director:false, leavingRoom:false, game:null, room:null })
  })
  const bridge = page.locator('[data-ui-contract="opening-bridge"]')
  const shown = () => bridge.waitFor({ state:'visible', timeout:2500 })
  const absent = async () => {
    await page.evaluate(() => new Promise(resolve => requestAnimationFrame(resolve)))
    assert.equal(await bridge.count(), 0)
  }
  const found = () => page.evaluate(() => { window.state.matchFound = {roomCode:'QA'} })
  const reject = () => page.evaluate(() => { window.state.matchFound = null })
  const moving = () => bridge.evaluate(node => node.getAnimations({subtree:true}).some(anim => anim.effect.getTiming().iterations === Infinity))
  await absent()
  for (const guard of ['spectating','director','leavingRoom']) {
    await page.evaluate(key => { window.state[key] = true }, guard)
    await found()
    await absent()
    await reject()
    await page.evaluate(key => { window.state[key] = false }, guard)
    await absent()
  }
  await page.evaluate(() => { window.state.status = 'connecting' })
  await found()
  await page.evaluate(() => { window.state.status = 'online'; window.state.connectionGeneration++ })
  await absent()
  await reject()
  await absent()
  for (const mode of ['off','fast','reduced','standard']) {
    await page.emulateMedia({ reducedMotion: mode === 'reduced' ? 'reduce' : 'no-preference' })
    await page.evaluate(value => window.motion(value), mode === 'reduced' ? 'standard' : mode)
    await found()
    await shown()
    assert.equal(await moving(), mode === 'fast' || mode === 'standard')
    if (mode === 'fast') {
      await page.setViewportSize({width:390,height:844})
      await page.waitForTimeout(400)
      await page.screenshot({path:path.join(out,'mobile.png')})
      await page.setViewportSize({width:1280,height:720})
    }
    if (mode === 'off') { await bridge.click(); await absent() }
    await reject()
    await absent()
  }
  await page.evaluate(() => {
    window.state.room = { roomCode:'QA', started:true, yourPlayerIndex:0, players:[], decks:[] }
  })
  await shown()
  await page.evaluate(() => { window.state.room = null })
  await absent()
  // A new sandbox skips the initiative and mulligan stages. Its first
  // snapshot may arrive while /game is still fetching a lazy dependency.
  const iconHints = page.locator('head link[rel="preload"][as="image"][href="/assets/l12/disaster-icon-source.png"]')
  assert.equal(await iconHints.count(), 0, 'waiting, skipped, and disconnected rooms do not fetch art')
  for (const [sandbox,network,expected] of [
    [false,{effectiveType:'4g'},0],
    [true,{effectiveType:'4g',saveData:true},0],
    [true,{effectiveType:'3g'},0],
    [true,{effectiveType:'4g'},1],
    [true,{effectiveType:'4g'},1],
  ]) {
    await page.evaluate(value => Object.defineProperty(navigator,'connection',{configurable:true,value}), network)
    await page.evaluate(flag => {
      window.state.room = {roomCode:'QA',started:true,yourPlayerIndex:0,players:[],decks:[],sandbox:flag}
    }, sandbox)
    await shown()
    await page.evaluate(() => {
      window.state.game = { matchId:'direct-main', roomCode:'QA', phase:'Main', players:[], prompts:[] }
    })
    await page.waitForTimeout(250)
    assert.equal(await bridge.count(), Number(sandbox), 'only an opening sandbox may bridge direct Main')
    assert.equal(await iconHints.count(),expected)
    if (expected) assert.equal(await iconHints.getAttribute('fetchpriority'),'low')
    if (sandbox) {
      await bridge.click()
      await page.evaluate(() => {window.state.game = {...window.state.game,revision:2}})
      await absent()
    }
    await page.evaluate(() => { window.state.game = null; window.state.room = null })
    await absent()
  }
  await page.evaluate(() => { delete navigator.connection })
  await found()
  await shown()
  await page.evaluate(() => {
    const player = playerIndex => ({playerIndex,name:'测试玩家',deckName:'测试',faction:'otherworld',
      master:{masterId:'QA-'+playerIndex,masterName:'主宰',hp:8,maxHp:8},libraryCount:20,hand:[],handCount:0,
      morale:[],spendableResourceCount:0,field:[[null,null,null],[null,null,null]],graveyard:[],graveyardCount:0,resolving:[],
      specialZones:{runes:0,trialLevel:0,godPower:[],trials:[]},mulliganDone:false})
    window.state.game = { matchId:'opening-qa', roomCode:'QA', you:0, revision:1, activePlayer:0,
      firstPlayer:0, diceWinner:0, initiativeRolls:[5,2], phase:'Initiative', round:1, turnSerial:1,
      disasterMode:'none', disasterValue:0, effectStack:[],players:[player(0),player(1)],recentEvents:[],legalAttackTargets:{},
      prompts:[{promptId:'order',playerIndex:0,kind:'initiative',text:'决定先后攻',
        validChoices:['first','second'],minChoose:1,maxChoose:1,choiceLabels:{first:'先攻',second:'后攻'},data:{},createdRevision:1,controller:0}] }
    window.state.matchFound = null
    window.router.beforeResolve(to => to.path === '/game' ? new Promise(resolve => { window.resume = resolve }) : undefined)
    void window.router.replace('/game')
  })
  await page.waitForFunction(() => !!window.resume)
  await page.waitForTimeout(650)
  await shown()
  assert.equal(await page.locator('#l12-route-navigation:visible').count(), 0)
  await page.screenshot({path:path.join(out,'desktop.png')})
  await page.evaluate(() => window.resume())
  await page.waitForURL('**/game')
  await absent()
  await page.locator('.initiative-skip').click({timeout:3500})
  await page.locator('.opening-action button[data-tutorial-choice=first]').click({trial:true,timeout:2500})
  await page.evaluate(() => { window.state.game = {...window.state.game, matchId:'second', phase:'Main', prompts:[]} })
  await absent()
  assert.deepEqual([...tools], [], 'ordinary opening must not fetch the privileged panels or pickers')
  // Synthetic changes of capability only. Do not send a command to the server.
  await page.evaluate(() => {
    window.state.room = {roomCode:'QA', started:true, yourPlayerIndex:0, players:[], decks:[], sandbox:true}
  })
  await page.locator('.gm-panel .card-choice').click({timeout:4000})
  await page.locator('.single-card-picker').waitFor({state:'visible',timeout:3000})
  assert.ok(tools.has('SingleCardPicker.vue') && tools.has('GmPanel.vue'))
  assert.ok(!tools.has('TournamentRefereePanel.vue'))
  await page.evaluate(() => { window.state.room.sandbox = false })
  await page.locator('.gm-panel, .single-card-picker').first().waitFor({state:'detached',timeout:3000})
  await page.evaluate(() => {
    Object.assign(window.state, {spectating:true, observerView:'referee', refereeControlsEnabled:true})
  })
  await page.locator('.gm-open').click({timeout:4000})
  await page.locator('.referee-controls textarea').waitFor({state:'visible', timeout:2500})
  assert.ok(tools.has('TournamentRefereePanel.vue'))
  await page.evaluate(() => { window.state.refereeControlsEnabled = false })
  await page.locator('.gm-panel').waitFor({state:'detached',timeout:2500})
  assert.deepEqual(errors, [])
  console.log('Opening bridge passed: App, guards, skip, slow lazy route, production opening and first choice')
} finally {
  await context?.close()
  await server.close()
}
