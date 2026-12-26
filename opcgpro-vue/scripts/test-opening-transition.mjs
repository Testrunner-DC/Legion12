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
    if (url.pathname.startsWith('/api/site/media/opening/')) {
      const id = path.basename(url.pathname)
      if (!['S01-01M1.webp','S01-03M2.webp'].includes(id)) return route.abort()
      if (process.env.L12_OPENING_ART)
        return route.fulfill({contentType:'image/webp', path:path.resolve(process.env.L12_OPENING_ART,id)})
      // For CI without the media checkout, exercise the same native image load events.
      return route.fulfill({contentType:'image/svg+xml', body:'<svg xmlns="http://www.w3.org/2000/svg" width="150" height="210"><text x="8" y="40">'+id+'</text></svg>'})
    }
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
    window.pair = () => ['杨戬', '洛基'].map((masterName,playerIndex) => {
      const masterId = playerIndex ? 'S01-03M2' : 'S01-01M1'
      return {playerIndex,name:playerIndex?'测试对手':'测试玩家',faction:playerIndex?'asgard':'tianting',
        master:{masterId,masterName,masterImageUrl:'/api/site/media/opening/'+masterId+'.webp',hp:8,maxHp:8}}
    })
    window.state = l12State
    window.dummy = 0
    const observe = () => {
      // The faces now enter 210ms apart. Both originals must be loaded before
      // either one can appear, including on the first frame after the route moves.
      const faces = [...document.querySelectorAll('.opening-faceoff .l12-card-image')]
      const visible = faces.some(p => p.checkVisibility({visibilityProperty:true, opacityProperty:true}))
      if (document.querySelector('.bridge-flank') || (visible && (faces.length !== 2 ||
        faces.some(p => !p.closest('.opening-faceoff.ready') || p.dataset.source === 'placeholder'
          || !p.querySelector('img')?.naturalWidth)))) window.dummy++
      requestAnimationFrame(observe)
    }
    observe()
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
  // A match ticket alone contains neither master. Never cover the current screen with dummy cards.
  await found()
  await absent()
  await reject()
  const moving = () => bridge.evaluate(node => node.getAnimations({subtree:true}).some(anim => anim.animationName?.startsWith('opening-master-sequence')))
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
  const state = (mode='full') => page.evaluate(flag => {
    const players = window.pair()
    if (flag==='missing') players[1].master = {...players[1].master,masterImageUrl:undefined,masterId:'no-image'}
    window.state.game = {matchId:'preview', roomCode:'QA',you:0,players,phase:'Initiative',prompts:[]}
    window.state.matchFound = null
  },mode)
  const clear = () => page.evaluate(() => {window.state.game=null;window.state.matchFound=null})
  await page.evaluate(() => Object.defineProperty(navigator,'connection',{configurable:true,value:{saveData:true}}))
  await found()
  await state('missing')
  await page.waitForTimeout(450)
  await absent()
  assert.equal(await page.locator('.opening-faceoff .l12-card-image:visible').count(),0)
  await clear()
  for (const key of ['spectating','director','leavingRoom','tutorial']) {
    await page.evaluate(name=>{window.state[name] = true},key)
    await state()
    await absent()
    await page.evaluate(name=>{window.state[name] = false},key)
    await absent()
    await clear()
  }
  // A complete snapshot after reconnect is not a new entrance.
  await page.evaluate(() => {window.state.status = 'connecting'})
  await state()
  await page.evaluate(() => {window.state.status = 'online';window.state.connectionGeneration++})
  await absent()
  await clear()
  for (const mode of ['off','fast','reduced','standard']) {
    await page.emulateMedia({ reducedMotion: mode === 'reduced' ? 'reduce' : 'no-preference' })
    await page.evaluate(value => window.motion(value), mode === 'reduced' ? 'standard' : mode)
    await found()
    await absent()
    await state()
    await shown()
    assert.equal(await moving(), mode !== 'off')
    assert.deepEqual(await bridge.locator('.opening-master-card img').evaluateAll(images => images.map(img=>img.alt)),['洛基','杨戬'])
    if (mode === 'fast') {
      await page.setViewportSize({width:390,height:844})
      await page.waitForTimeout(1240)
      await page.screenshot({path:path.join(out,'mobile.png')})
      await page.setViewportSize({width:1280,height:720})
    }
    if (mode === 'off') { await bridge.click(); await absent() }
    await clear()
    await absent()
  }
  await page.evaluate(() => {
    window.state.room = { roomCode:'QA', started:true, yourPlayerIndex:0, players:[], decks:[] }
  })
  await absent()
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
    await absent()
    await page.evaluate(() => {
      window.state.game = { matchId:'direct-main', roomCode:'QA', you:0,phase:'Main', players:window.pair(), prompts:[] }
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
  // Match the two message boundaries of sandbox creation. No game or dice
  // can be manufactured from the selected decks while the server is busy.
  await page.evaluate(async () => {
    const {openingKey}=await import('/src/l12/openingChannel.ts')
    window.channel=document.querySelector('#app').__vue_app__._instance.provides[openingKey]
    const saved=window.router.currentRoute.value
    window.restoreRoute=()=>{window.router.currentRoute.value=saved}
    window.router.currentRoute.value={...saved,path:'/sandbox'}
    window.channel.sandbox = {you:0,players:window.pair()}
  })
  await shown()
  await page.evaluate(() => {
    window.seedCards=[...document.querySelectorAll('.opening-master-card')]
    window.state.room={roomCode:'QA',started:true,yourPlayerIndex:0,players:[],decks:[],sandbox:true}
    window.channel.sandbox=null
  })
  await shown()
  await page.evaluate(() => {
    window.state.game={matchId:'sandbox-main',roomCode:'QA',phase:'Main',you:0,players:window.pair(),prompts:[]}
  })
  await shown()
  assert.ok(await bridge.evaluate(n=>window.seedCards.length === 2 && window.seedCards.every(card=>n.contains(card))))
  assert.equal(await page.locator('.opening-dice-row').count(),0)
  await page.evaluate(() => {window.state.game=null;window.state.room=null;window.restoreRoute()})
  await absent()
  // beforeResolve also waits for Vite to transform the entire lazy route.
  // Preload it only for the warm-cache case so the intended 470 ms gate is meaningful.
  const short = process.env.L12_QA_SHORT === '1'
  if (short) await page.evaluate(async () => { await import('/src/l12/GamePage.vue') })
  await page.evaluate(() => { delete navigator.connection })
  await found()
  await absent()
  await page.evaluate(() => {
    const player = playerIndex => ({...window.pair()[playerIndex],deckName:'测试',libraryCount:20,hand:[],handCount:0,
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
  await shown()
  await page.waitForTimeout(short ? 470 : 2400)
  await page.evaluate(() => {window.cardNodes = [...document.querySelectorAll('.opening-master-card')]})
  assert.equal(await bridge.locator('.opening-master-card').count(),2)
  assert.equal(await bridge.locator('.opening-dice-row').count(),0)
  if (!short) assert.equal(await bridge.locator('.opening-versus').evaluate(el=>getComputedStyle(el).opacity),'1')
  const bounds = () => page.locator('.opening-faceoff article').evaluateAll(cards => cards.map(card => {
    const r=card.getBoundingClientRect()
    return [r.x,r.y,r.width,r.height]
  }))
  const startBoxes = await bounds()
  if (process.env.L12_QA_SKIP === '1') {
    await bridge.locator('button').click()
    await absent()
  }
  if (process.env.L12_QA_SKIP !== '1') assert.equal(await page.locator('#l12-route-navigation:visible').count(), 0)
  if (!short && process.env.L12_QA_SKIP !== '1') await page.screenshot({path:path.join(out,'desktop.png')})
  await page.evaluate(() => window.resume())
  await page.waitForURL('**/game')
  await absent()
  const faceoff = page.locator('[data-ui-contract=match-opening-stage] .opening-faceoff')
  await faceoff.waitFor({state:'attached'})
  if (process.env.L12_QA_SKIP === '1') await faceoff.waitFor({state:'hidden'})
  else await faceoff.waitFor({state:'visible'})
  assert.ok(await faceoff.evaluate(node => window.cardNodes.length === 2 && window.cardNodes.every(card => node.contains(card))),
    'handoff must move the actual two master cards without replacement')
  assert.equal(await page.locator('.opening-faceoff').count(),1)
  assert.equal(await page.evaluate(() => window.dummy),0)
  if (process.env.L12_QA_SKIP === '1') {
    assert.equal(await page.locator('.initiative-skip').count(),0)
  } else {
    const offset = -await page.locator('.opening-dice-row').evaluate(el=>el.getAnimations()[0].effect.getTiming().delay)
    if (short) assert.ok(offset>350 && offset<1800, 'warm-cache handoff '+offset+'ms')
    else assert.equal(offset,1800)
    const endBoxes = await bounds()
    if (!short) {
      const drift = Math.max(...endBoxes.flat().map((x,i)=>Math.abs(x-startBoxes.flat()[i])))
      assert.ok(drift<2,'master card moved during handoff: '+drift)
      assert.ok(await faceoff.locator('article').first().evaluate(el=>Number(getComputedStyle(el).opacity)>.95))
      await page.waitForTimeout(180)
      await page.screenshot({path:path.join(out,'handoff.png')})
    }
    assert.ok(await faceoff.locator('article').first().evaluate((el,min)=>
      el.getAnimations().some(a=>a.animationName?.startsWith('opening-master-sequence') && a.currentTime >= min - 60),offset))
    if (process.env.L12_QA_NATURAL !== '1') await page.locator('.initiative-skip').click({timeout:3500})
    console.log('Handoff elapsed ms',offset, 'original card elements retained')

  }
  const natural = process.env.L12_QA_NATURAL === '1' && process.env.L12_QA_SKIP !== '1'
  if (natural) {
    await faceoff.locator('.opening-master-card').first().evaluate(el => {
      const anim = el.getAnimations().find(a => a.animationName?.startsWith('opening-master-sequence'))
      if (!anim || anim.effect.getTiming().duration !== 6230) throw Error('Wrong opening duration')
    })
    await page.waitForFunction(() => {
      const cards = [...document.querySelectorAll('.opening-master-card')]
      return cards.length === 2 && cards.every(card => {
        const target = document.querySelector('[data-tutorial-anchor="master"][data-tutorial-player-index="' + card.dataset.openingPlayer + '"] .master-art')
        if (!target) return false
        const a = card.getBoundingClientRect(), b = target.getBoundingClientRect()
        return a.width > 0 && Math.abs(a.x + a.width/2 - b.x - b.width/2) < 3 && Math.abs(a.y + a.height/2 - b.y - b.height/2) < 3
      })
    }, null, {timeout:5300})
    assert.equal(await page.locator('.opening-action button').count(), 0, 'Both master cards arrive before either choice')
  }
  await page.locator('.opening-action button[data-tutorial-choice=first]').click({trial:true,timeout:natural ? 3000 : 2500})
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
