// Run through Measure-L12PairedBattle.ps1 -OpeningDist with an isolated
// testrun build. No traffic to a deployed service, no injected game state.
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { readdirSync, readFileSync, realpathSync, statSync, writeFileSync } from 'node:fs'
import { createInterface } from 'node:readline'
import path from 'node:path'
import { setTimeout as delay } from 'node:timers/promises'
import { chromium } from 'playwright'

const env = process.env
execFileSync(env.L12_PWSH, ['-NoProfile', '-Command',
  '. $env:L12_STORAGE_GUARD; @($env:L12_OPENING_DIST,$env:L12_BROWSER_PROFILE,$env:TEMP,$env:L12_PAIRED_OUT) | ForEach-Object { Assert-L12GeneratedPath -Path $_ -Purpose "Loopback opening" }'],
{ env: { ...env, L12_STORAGE_GUARD:path.resolve(import.meta.dirname, '../../ops/windows/L12GeneratedStorage.ps1') } })
const dist = realpathSync(env.L12_OPENING_DIST)
const html = readFileSync(path.join(dist, 'index.html'), 'utf8')
assert.match(html, /src="\/testrun\/assets\//)
const input = createInterface({ input:process.stdin })
const {endpoint, tokens} = JSON.parse((await input[Symbol.asyncIterator]().next()).value)
assert.match(endpoint, /^ws:\/\/127\.0\.0\.1:\d+\/ws$/)
assert.equal(tokens.length, 2)
const origin = endpoint.replace(/^ws:/, 'http:').slice(0,-3)
const reports = [{},{}]
const cardRoot = env.L12_OPENING_CARD_ROOT && realpathSync(env.L12_OPENING_CARD_ROOT)
// Older builds used a root mount, current builds use /testrun/card-assets/.
// Normalize only this path prefix. The origin and realpath guards still apply.
function cardPath(pathname) {
  return pathname.replace(/^\/testrun(?=\/card-assets\/)/, '')
}
const media = []
const hit = []
// Count outstanding static responses at the local interception layer. This
// includes router requests; the speculative hint budget alone is not a cap
// on actual navigation. Keep the request-start burst distinct from overlap.
const samples = []
const submitted = []
const firstState = []
const assetMs = Number(env.L12_OPENING_ASSET_MS ?? 60)
assert.ok([60,180].includes(assetMs))
const pressure = {assetMs,gamePageMs:450}
function summarize(rows) {
  const times = rows.map(row => row.start)
  return {
    requests: rows.length,
    peakPending: Math.max(0,...times.map(t => rows.filter(r => r.start <= t && (r.end ?? Infinity) > t).length)),
    peakStarts100ms: Math.max(0,...times.map(t => times.filter(other => other >= t && other < t + 100).length)),
  }
}
// File sizes group requests by start time, not compressed bytes on the wire.
function mediaSummary(rows) {
  const bytes = list => list.reduce((sum,row) => sum + row.bytes,0)
  return { ...summarize(rows), fileBytes:bytes(rows),
    peakStartBytes100ms:Math.max(0,...rows.map(({start}) => bytes(rows.filter(r => r.start >= start && r.start < start+100)))) }
}
const errors = []
const matches = new Set()
const browser = await chromium.launch({ channel:'msedge', headless:true,
  args:['--disable-background-networking','--disable-sync','--no-first-run'] })
try {
  const rooms = await Promise.all(tokens.map(async (token, i) => {
    const stats = reports[i]
    const context = await browser.newContext({ serviceWorkers:'block', viewport:{width:1440,height:900} })
    await context.routeWebSocket('**/*', ws => {
      if (ws.url() !== endpoint) { errors.push('outside socket'); void ws.close(); return }
      const server = ws.connectToServer()
      let start
      ws.onMessage(data => {
        if (JSON.parse(String(data)).type === 'createSandbox') start = submitted[i] = performance.now()
        server.send(data)
      })
      server.onMessage(data => {
        if (start != null && stats.initialMs == null) {
          const envelope = JSON.parse(String(data))
          const id = envelope.type === 'gameState' ? envelope.state?.matchId
            : envelope.type === 'gameStatePropertyFrameV1' ? envelope.matchId
            : envelope.type === 'gameStateCardFrameV1' ? envelope.payload?.state?.matchId : undefined
          if (id) {
            stats.initialMs = Math.round(performance.now() - start)
            firstState[i] = performance.now()
            matches.add(id)
          }
        }
        ws.send(data)
      })
    })
    await context.route('**/*', async route => {
      const url = new URL(route.request().url())
      if (url.origin !== origin) return route.abort()
      if (url.pathname.startsWith('/api/')) return route.continue()
      if (url.pathname === '/testrun/sandbox') return route.fulfill({contentType:'text/html',body:html})
      const card = cardRoot && /^\/card-assets\/(?:card-assets\.manifest\.json|cards\/[\w./-]+\.(?:avif|webp))$/.test(cardPath(url.pathname))
      if (!card && !/^\/testrun\/(?:assets|data|brand|images|emblems)\/[\w./-]+$/.test(url.pathname)) return route.abort()
      const root = card ? cardRoot : dist
      let file
      try { file = realpathSync(path.join(root, card ? cardPath(url.pathname).slice('/card-assets/'.length) : url.pathname.slice(9))) }
      catch { if (card) errors.push('missing card asset'); return route.abort() }
      if (!file.startsWith(root + path.sep)) return route.abort()
      if (cardRoot && stats.captureMedia && /\.(avif|webp|png|jpg|jpeg|svg)$/i.test(file)) {
        const sample = {room:i, start:performance.now(), kind:card ? path.basename(file) : 'static/' + path.basename(file), key:file, bytes:statSync(file).size}
        media.push(sample)
        try {
          await delay(assetMs)
          return await route.fulfill({path:file})
        } finally { sample.end = performance.now() }
      }
      if (stats.armed && /\.(js|css)$/.test(url.pathname)) {
        const sample = {room:i, start:performance.now(), bytes:statSync(file).size}
        samples.push(sample)
        const gate = /\/GamePage-[\w-]+\.js$/.test(url.pathname)
        if (gate) stats.delayed = true
        try {
          await delay(gate ? pressure.gamePageMs : assetMs)
          return await route.fulfill({path:file})
        } finally { sample.end = performance.now() }
      }
      return route.fulfill({path:file})
    })
    const page = await context.newPage()
    page.setDefaultTimeout(10000)
    page.on('pageerror', error => errors.push(error.name))
    await page.addInitScript(({token, endpoint}) => {
      localStorage.setItem('l12-auth-token@/testrun/',token)
      localStorage.setItem('l12-endpoint@/testrun/',endpoint)
    }, {token, endpoint})
    await page.goto(origin + '/testrun/sandbox',{waitUntil:'domcontentloaded'})
    const shell = page.locator('.sandbox-page')
    await shell.locator('label').filter({hasText:'天灾模式'}).locator('select').selectOption('all')
    for (const [side, name] of [['player','天廷预组 S1'],['opponent','高天原预组 S1']]) {
      await page.locator('button[aria-describedby="' + side + '-status"]').click()
      await page.locator('.selector-list button:enabled').filter({hasText:name}).first().click()
      const confirm = page.locator('footer button.confirm:visible')
      await confirm.click()
      await confirm.waitFor({state:'hidden'})
    }
    const start = shell.locator('footer button.primary:enabled')
    await start.evaluate(btn => btn.addEventListener('click', () => {
      const at = performance.now()
      const stats = window.openingStats = {gapFrames:0,overlap:0}
      function frame() {
        const elapsed = Math.round(performance.now() - at)
        const board = document.querySelector('[data-l12-game-board]')
        const bridge = document.querySelector('.opening-bridge')
        const rect = board?.getBoundingClientRect()
        const visible = rect?.width && rect.height && getComputedStyle(board).visibility === 'visible'
        if (bridge) stats.bridgeMs ??= elapsed
        if (!visible && !bridge && stats.bridgeMs != null) stats.gapFrames++
        if (board && bridge) stats.overlap++
        if (visible) stats.boardMs ??= elapsed
        const button = document.querySelector('button[data-tutorial-action="end-turn"]:enabled')
        if (button && stats.boardMs != null) {
          const {x,y,width,height} = button.getBoundingClientRect()
          if (button.contains(document.elementFromPoint(x+width/2,y+height/2))) stats.hitMs = elapsed
        }
        if (stats.hitMs == null && elapsed < 10000) requestAnimationFrame(frame)
      }
      requestAnimationFrame(frame)
    }, {capture:true,once:true}))
    return {page, start, stats}
  }))
  await Promise.all(rooms.map(async ({page,start,stats}, i) => {
    stats.armed = true
    stats.captureMedia = Boolean(cardRoot)
    await start.click()
    await page.waitForFunction(() => window.openingStats?.hitMs != null)
    hit[i] = performance.now()
    Object.assign(stats, await page.evaluate(() => window.openingStats))
    stats.armed = false
    await page.locator('button[data-tutorial-action="end-turn"]:visible:enabled').first().click({trial:true})
    assert.ok(stats.delayed && stats.bridgeMs < stats.boardMs && stats.boardMs <= stats.hitMs)
  }))
  if (cardRoot) {
    await delay(1000)
    for (const report of reports) report.captureMedia = false
    pressure.combined = mediaSummary([...samples,...media])
    const roundIcons = media.filter(r => /^static\/(?:S0[12]|ST)-DS\d{2}(?:-240-[a-f0-9]{20}\.webp|\.png)$/.test(r.kind))
    pressure.images = {
      roundIcons:mediaSummary(roundIcons),
      beforeState:mediaSummary(media.filter(r => r.start < firstState[r.room])),
      iconLeadMs:reports.map((_,i) => {
        const icon = media.find(r => r.room === i && r.kind === 'static/disaster-icon-source.png')
        const firstFace = media.find(r => r.room === i && !r.kind.startsWith('static/'))
        assert.ok(icon && firstFace)
        return Math.round(firstFace.start - icon.start)
      }),
      all:mediaSummary(media),
      duplicateSizeRequests:media.filter((r,i) => !r.kind.startsWith('static/') && media.slice(0,i).some(prior =>
        prior.room === r.room && path.dirname(prior.key) === path.dirname(r.key) && r.kind !== prior.kind)).length,
      beforeHit:mediaSummary(media.filter(r => r.start < hit[r.room])),
      byKind:Object.fromEntries([...new Set(media.map(r => r.kind))].map(kind =>
        [kind,mediaSummary(media.filter(r => r.kind === kind))])),
    }
    // Compare the exact random draws with the retained circular source artwork.
    // Never discount a PNG request just because the client eventually showed WebP.
    const webps = roundIcons.filter(r => r.kind.endsWith('.webp'))
    const roundFolder = path.join(dist, 'assets/l12/special/round')
    const hasIcons = readdirSync(roundFolder).some(file => /-240-[a-f0-9]{20}\.webp$/.test(file))
    if (hasIcons) {
      assert.ok(webps.length > 0,'session icons were built but never used')
      assert.equal(webps.length,roundIcons.length,'session icon also loaded its full PNG')
      const sourceBytes = webps.reduce((total,r) => {
        const source = realpathSync(r.key.replace(/-240-[a-f0-9]{20}\.webp$/, '.png'))
        assert.ok(source.startsWith(dist + path.sep))
        return total + statSync(source).size
      },0)
      pressure.images.roundIconSourceBytes = sourceBytes
      assert.ok(pressure.images.roundIcons.fileBytes < sourceBytes)
    }
    const manifest = JSON.parse(readFileSync(path.join(cardRoot,'card-assets.manifest.json'),'utf8'))
    pressure.images.assetVersion = manifest.assetVersion
    const expectedHand = env.L12_OPENING_HAND_ART === 'board' ? 'board-480.webp' : 'thumb-240.webp'
    // The sandbox exposes both hands. Check every face, including those
    // which might have fallen back to the generic back or never mounted.
    for (const {page,stats} of rooms) {
      const indicators = await page.locator('.session-disaster-strip button img').evaluateAll(images =>
        images.map(img => ({ ready:img.complete && img.naturalWidth > 0,
          thumb:img.currentSrc.endsWith('.webp'), width:img.naturalWidth,
          display:Math.ceil(img.getBoundingClientRect().width * devicePixelRatio) })))
      assert.ok(indicators.length && indicators.every(img => img.ready && img.width >= img.display))
      if (webps.length) assert.ok(indicators.every(img => img.thumb))
      const cards = page.locator('.l12-hand .hand-card-wrap .card-tile')
      const paths = await cards.evaluateAll(nodes => nodes.map(node => {
        const img = node.querySelector('picture img')
        return img?.complete && img.naturalWidth > 0 ? new URL(img.currentSrc).pathname : ''
      }))
      const faces = paths.map(cardPath)
      assert.ok(faces.length > 0 && faces.every(url => url.startsWith('/card-assets/cards/')), 'missing hand face')
      const unique = new Set(faces)
      const matched = Object.values(manifest.cards).filter(c =>
        unique.has('/card-assets/'+c.variants.thumbWebp) || unique.has('/card-assets/'+c.variants.boardWebp))
      assert.equal(matched.length,unique.size)
      // Compare identical draws. This is a file-size model, not a second download.
      function size(key) {
        return matched.reduce((sum,c) => {
          const file = realpathSync(path.join(cardRoot,c.variants[key]))
          assert.ok(file.startsWith(cardRoot + path.sep))
          return sum + statSync(file).size
        },0)
      }
      stats.hand = {faces:faces.length, unique:unique.size, boardBytes:size('boardWebp'), thumbBytes:size('thumbWebp'),
        types:[...new Set(faces.map(url => path.basename(url)))]}
      assert.deepEqual(stats.hand.types,[expectedHand])
      assert.ok(stats.hand.thumbBytes < stats.hand.boardBytes)
      assert.ok(await page.locator('.master-art img').evaluateAll(imgs => imgs.length === 2 &&
        imgs.every(img => img.complete && img.naturalWidth && img.currentSrc.endsWith('/board-480.webp'))))
    }
    assert.ok(media.some(r => !r.kind.startsWith('static/')))
    for (const kind of ['static/card-back-official-v3.webp','static/disaster-icon-source.png']) {
      for (const i of [0,1]) assert.equal(media.filter(r => r.room === i && r.kind === kind).length,1,kind)
    }
  }
  assert.equal(matches.size, 2, 'must reach two independent server matches')
  // Node timestamps at the loopback proxy, never subtract browser clocks.
  pressure.requestSkewMs = Math.round(Math.max(...submitted) - Math.min(...submitted))
  pressure.overlapMs = Math.round(Math.min(...firstState) - Math.max(...submitted))
  pressure.both = summarize(samples)
  pressure.perRoom = reports.map((_,i) => {
    const rows = samples.filter(s => s.room === i)
    const before = rows.filter(s => s.start < firstState[i])
    const after = rows.filter(s => s.start >= firstState[i])
    return {all:summarize(rows), beforeState:summarize(before), afterState:summarize(after)}
  })
  assert.ok(pressure.overlapMs > 0, 'opening requests did not overlap, discard this run')
  const {page,stats} = rooms[0]
  const list = page.locator('.battle-event-log .event-list:visible').first()
  const row = () => list.evaluate(el => {
    const seq = Array.from(el.querySelectorAll('[data-event-sequence]'), node => Number(node.dataset.eventSequence))
    return {count:seq.length,first:seq[0],last:seq.at(-1),top:el.scrollTop<=2,
      bottom:Math.abs(el.scrollHeight-el.clientHeight-el.scrollTop)<=2}
  })
  stats.log = [await row()]
  const turn = async () => {
    const prev = stats.log.at(-1)
    await page.locator('button[data-tutorial-action="end-turn"]:visible:enabled').first().click()
    await page.waitForFunction(last => {
      const el = document.querySelector('.battle-event-log .event-list')
      const tail = Array.from(el?.querySelectorAll('[data-event-sequence]') ?? []).at(-1)
      return el && Number(tail?.dataset.eventSequence) > last
        && Math.abs(el.scrollHeight-el.clientHeight-el.scrollTop) <= 2
    },prev.last)
    stats.log.push(await row())
  }
  for (let i=0;i<7;i++) await turn()
  await list.press('Home')
  await page.waitForFunction(() => document.querySelectorAll('.battle-event-log .event-list [data-event-sequence]').length > 24)
  stats.home = await row()
  assert.ok(stats.home.top && stats.home.first < stats.log.at(-1).first && stats.home.count > 24)
  assert.equal(stats.home.first,stats.log[0].first)
  await list.press('End')
  await page.waitForFunction(() => {
    const el = document.querySelector('.battle-event-log .event-list')
    return Math.abs(el.scrollHeight-el.clientHeight-el.scrollTop)<=2
  })
  stats.end = await row()
  assert.equal(stats.end.last,stats.home.last)
  await turn()
  assert.ok(stats.log.at(-1).bottom && stats.log.at(-1).last > stats.home.last)
  if (cardRoot) {
    const hand = '.l12-hand .hand-card-wrap .card-tile'
    const face = page.locator(hand).last()
    const folder = await face.locator('picture img').evaluate(img => new URL('.',img.currentSrc).href)
    await face.hover()
    await page.waitForFunction(folder => {
      const detail = document.querySelector('.card-inspector .archive-detail-image img')
      return detail?.complete && detail.naturalWidth && detail.currentSrc.startsWith(folder+'detail-960.')
    },folder)
    stats.detailReady = true
    const count = await page.locator(hand).count()
    await page.setViewportSize({width:3840,height:2160})
    await page.waitForFunction(({hand,count}) => {
      const imgs = [...document.querySelectorAll(hand+' picture img')]
      return imgs.length === count && imgs.every(img => img.complete && img.naturalWidth && img.currentSrc.endsWith('/board-480.webp'))
    },{hand,count})
    assert.ok(count > 0)
    stats.largeHandReady = count
  }
  assert.deepEqual(errors, [])
  for (const report of reports) {
    assert.equal(report.overlap,0)
    assert.equal(report.gapFrames,0,'transition vanished before the board mounted')
  }
} finally {
  writeFileSync(path.join(env.L12_PAIRED_OUT,'opening-rooms.json'),JSON.stringify({reports,errors,matches:matches.size,pressure},null,2),{flag:'wx'})
  await browser.close()
  input.close()
}
