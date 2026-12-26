import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const { L12_QA_OUT: out, L12_VITE_CACHE_DIR: cache, L12_BROWSER_PROFILE: profile } = process.env
assert.ok([out, cache, profile].every(p => p && path.isAbsolute(p)) && process.env.L12_WATCH_GUARDED === '1')
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const entry = `
import { createApp } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import Hub from '/src/l12/site/BattleHubPage.vue'
import { platformState } from '/src/l12/platform.ts'
import { deploymentStorageKey } from '/src/l12/deploymentBase.ts'
import '/src/style.css'
platformState.account = { id: 'viewer', username: '观战验收' }
platformState.token = 'local-fixture'
localStorage.setItem(deploymentStorageKey('l12-auth-token'), platformState.token)
const router = createRouter({history:createMemoryHistory(), routes:[{path:'/',component:Hub}]})
createApp(Hub).use(router).mount('#app')
`
const server = await createServer({ root, configLoader: 'runner', cacheDir: cache,
  server: { host: '127.0.0.1', port: 0, hmr: false },
  plugins: [{
    name: 'watch-fixture', enforce: 'pre',
    resolveId(id) { if (id === '/watch-fixture.js') return id },
    load(id) { if (id === '/watch-fixture.js') return entry },
    configureServer(s) {
      s.middlewares.use((req, res, next) => {
        if (req.url !== '/watch-fixture') return next()
        res.setHeader('Content-Type', 'text/html;charset=utf-8')
        res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><body style="margin:0;background:#080d12;color:#eee"><div id="app"></div><script type="module" src="/watch-fixture.js"></script>')
      })
    },
  }],
})
const longName = '第一次遇见跨越十二军团的超长玩家名称测试'
const latin = 'LongPlayerNameWithNoGap24'
const ids = 'S01-01M1 S01-04M1 S02-04M1 S02-03M1 ST05-M1 ST03-M1 ST06-M1 S01-01M2'.split(' ')
const names = [longName, latin, '云中鹿', '风暴将至', '白棋不语', '南风知我意', '逐日者', '渡川']
const masters = ['杨戬', '天照大神', '月读', '雷神索尔', '雅典娜', '西芙', '银臂努阿达', '孟婆']
const games = ['ranked','casual','ranked','friendly','casual'].map((mode, i) => ({
  ticket: 'ticket-' + i, mode, round: i + 8, spectators: i + 1,
  players: [0,1].map(seat => {
    const index = (2*i + seat) % 8
    return { name: names[index], masterId: ids[index], masterName: masters[index] }
  }),
}))
const errors = [], checks = [], sent = []
let browser
try {
  await server.listen()
  browser = await chromium.launchPersistentContext(profile, { channel: 'msedge', headless: true, reducedMotion: 'reduce' })
  await browser.route('**/*', route => {
    const url = new URL(route.request().url())
    if (url.hostname !== '127.0.0.1') return route.abort()
    if (url.pathname.startsWith('/api/')) return route.fulfill({json: url.pathname.includes('effective-policy')
      ? {season:{name:'验收'},maintenance:{active:false,entryBlocked:false},announcements:[],
          defaultRoomConfig:{spectating:'public', handVisibility:'request', disasterMode:'all'},
          defaultPresetDeckIds:[],cardRestrictions:[],disasterCardIds:[]} : []})
    return route.continue()
  })
  await browser.routeWebSocket(/.*/, socket => socket.onMessage(raw => {
    const m = JSON.parse(raw)
    const reply = data => socket.send(JSON.stringify(data))
    if (m.type === 'hello') {
      reply({type:'session', sessionId:'local', accountId:'viewer', name:'观战验收', connectionGeneration:1})
      reply({type:'recoveryComplete', connectionGeneration:1})
    } else if (m.type === 'listSpectatableRooms') {
      const filtered = games.filter(g => m.mode === 'all' || g.mode === m.mode)
      const start = (m.page - 1) * 4
      reply({ type:'spectatableRooms', requestId:m.requestId - 1, page:1, total:0, rows:[] })
      reply({ type:'spectatableRooms', requestId:m.requestId, page:m.page, total:filtered.length, rows:filtered.slice(start, start+4) })
    } else if (['spectatePublicRoom', 'spectateRoom'].includes(m.type)) {
      sent.push(m)
      if (m.type === 'spectatePublicRoom') reply({type:'error',message:'该对局已结束'})
    }
  }))
  const page = await browser.newPage()
  page.setDefaultTimeout(12000)
  page.on('pageerror', e => errors.push(String(e)))
  await page.goto('http://127.0.0.1:' + server.httpServer.address().port + '/watch-fixture')
  const button = name => page.getByRole('button', {name, exact:true})
  const snap = async name => {
    await page.evaluate(async () => {
      await document.fonts.ready
      await Promise.all([...document.querySelectorAll('.mode-tab-art img,.profile')].map(img => img.decode()))
      await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))
    })
    await page.screenshot({path:path.join(out,name+'.png'),fullPage:true,animations:'disabled'})
  }
  const positions = () => page.locator('.mode-tabs button').evaluateAll(tabs => tabs.map(t => {
    const box = t.getBoundingClientRect()
    return [box.left,box.top,box.width,box.height]
  }))
  await page.setViewportSize({width:1280,height:720})
  await button('观战').waitFor()
  const before = await positions()
  await button('观战').click()
  await page.locator('.w-row').nth(3).waitFor()
  assert.deepEqual(await positions(),before)
  for (const [width,height] of [[1280,720],[1440,1000],[1024,768],[844,390],[720,768],[390,844],[360,780],[320,640]]) {
    await page.setViewportSize({width,height})
    await page.waitForFunction(mobile => [...document.querySelectorAll('.mode-tab-art img,.profile')].every(img =>
      img.complete && img.naturalWidth && (!img.closest('.mode-tabs') || (mobile ? /_m(?:\.png|-[0-9a-f]{20}\.webp)$/ : /_w(?:\.png|-[0-9a-f]{20}\.webp)$/).test(new URL(img.currentSrc).pathname))), width <= 700)
    const result = await page.evaluate(() => {
      const all = s => [...document.querySelectorAll(s)]
      const rect = el => el.getBoundingClientRect()
      const tabs = all('.mode-tabs button b')
      const photos = all('.w-row .profile')
      const names = all('.w-row .identity b')
      return {
        overflow: document.documentElement.scrollWidth - innerWidth,
        labels: tabs.map(el => el.innerText), baselines: tabs.map(el => rect(el).bottom),
        photos: photos.filter(el => getComputedStyle(el).objectFit === 'contain' && rect(el).height === rect(el).width
          && /special\/master\/.+\.png/.test(el.currentSrc) && el.naturalWidth === el.naturalHeight).length,
        font: parseFloat(getComputedStyle(names[0]).fontSize),
        sub: parseFloat(getComputedStyle(names[0].nextElementSibling).fontSize),
        firstWidth: rect(names[0]).width,
        clipped: names.map(el => el.scrollWidth > el.clientWidth),
        bottom: rect(document.querySelector('.pag')).bottom,
      }
    })
    checks.push({width,height,...result})
    if ([1280,390,320,844].includes(width)) await snap('watch-'+width)
    assert.deepEqual(result.labels,['匹配','好友房','观战','教学'])
    assert.ok(Math.max(...result.baselines)-Math.min(...result.baselines)<1)
    assert.equal(await page.locator('.policy-warning,.battle-notice').count(),0)
    assert.equal(result.overflow,0)
    assert.equal(result.photos,8)
    assert.ok(result.font>result.sub && result.font <= (width<=700 ? 13 : 16))
    assert.ok(result.firstWidth > 34)
    if (width===1280 || width===390) assert.ok(result.bottom <= height)
    assert.ok(result.clipped[0] && result.clipped[1])
    const pair = page.locator('.w-row .matchup').first()
    await pair.locator('button.identity').first().click()
    assert.deepEqual(await pair.locator('.identity b').allTextContents(),[longName, latin])
    assert.ok(await pair.locator('.identity b').evaluateAll(els => els.every(e => e.scrollWidth<=e.clientWidth && e.scrollHeight<=e.clientHeight)))
    if (width===390) await snap('names-390')
    await pair.locator('button.identity').first().click()
  }
  assert.equal(sent.length,0)
  await page.setViewportSize({width:390,height:844})
  await button('下一页').click()
  await page.getByText('2 / 2',{exact:true}).waitFor()
  assert.equal(await page.locator('.w-row').count(),1)
  await button('上一页').click()
  await button('排位').click()
  await page.getByText('共 2 场公开对局',{exact:true}).waitFor()
  await button('刷新列表').click()
  await page.locator('.w-row .watchbtn').first().click()
  assert.equal(await page.locator('dialog[open]').count(),0)
  await page.getByText('该对局已结束', {exact:true}).waitFor()
  assert.deepEqual(sent,[{type:'spectatePublicRoom',ticket:'ticket-0'}])
  await button('凭码观战').click()
  const input = page.locator('.codeform input')
  await input.fill('abc')
  assert.ok(await button('进入观战').isDisabled())
  await input.fill('ab23xy')
  await snap('code-390')
  await input.press('Enter')
  await page.locator('dialog[open]').waitFor({state:'hidden'})
  await button('好友房').first().click()
  await page.locator('.friendly-panel').waitFor()
  assert.deepEqual(sent,[{type:'spectatePublicRoom',ticket:'ticket-0'},{type:'spectateRoom',roomCode:'AB23XY',targetAccountId:null}])
  assert.deepEqual(errors,[])
  console.log('Public watch modes, long names, pagination, profile geometry and both spectator commands passed', checks.length)
} finally {
  fs.writeFileSync(path.join(out,'watch-results.json'), JSON.stringify({checks, sent, errors}, null, 2))
  await browser?.close()
  await server.close()
}
