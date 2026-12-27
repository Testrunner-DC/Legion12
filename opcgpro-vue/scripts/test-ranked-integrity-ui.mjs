import assert from 'node:assert/strict'
import path from 'node:path'
import fs from 'node:fs'
import { createRequire } from 'node:module'
import { createServer } from 'vite'
const root = path.resolve(import.meta.dirname, '..')
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
const out = process.env.L12_WORKBENCH_EVIDENCE || process.env.L12_QA_OUT
assert.ok(out && process.env.L12_VITE_CACHE_DIR, 'Use governed QA and Vite directories')
fs.mkdirSync(out, { recursive: true })
const entry = `
import {createApp,h,effectScope} from 'vue';window.testScope=effectScope;import {createRouter,createMemoryHistory} from 'vue-router';
import Admin from '/src/l12/site/AdminRankedIntegrityPanel.vue';import Notice from '/src/l12/site/RankedIntegrityNotice.vue';import History from '/src/l12/site/RankedPenaltyHistory.vue';
import {platformState,authState} from '/src/l12/platform.ts';import {l12State} from '/src/l12/net.ts';import '/src/style.css';
platformState.account={id:'qa-owner',username:'对方测试长昵称十二军团',role:'admin',permissions:['admin.audit.read','admin.match-governance.write']};platformState.token='fixture-only';authState.verified=true;
l12State.endpoint=location.origin.replace('http','ws')+'/ws';window.qaAccount=(id)=>platformState.account={id,username:id,role:'player',permissions:[]};
const mode=new URLSearchParams(location.search).get('mode');const router=createRouter({history:createMemoryHistory(),routes:[{path:'/:pathMatch(.*)*',component:{render:()=>null}}]});
if (mode === 'historyCases') {
  const { integrityApi } = await import('/src/l12/rankedIntegrity.ts')
  const reads = window.historyReads = []
  for (const method of ['notifications', 'appeals']) {
    integrityApi[method] = () => new Promise((resolve, reject) => reads.push({ method, resolve, reject }))
  }
}
if (mode === 'readCases') {
  const { integrityApi } = await import('/src/l12/rankedIntegrity.ts')
  const reads = []
  integrityApi.notifications = () => new Promise((resolve, reject) => reads.push({ resolve, reject }))
  function start() {
    l12State.socket = { readyState: WebSocket.OPEN }
    l12State.status = 'connecting'
    l12State.connectionGeneration = 0
    l12State.resourceEpoch = ''
    l12State.resourceRevisions = {}
  }
  start()
  integrityApi.acknowledge = () => new Promise(resolve => { window.qaIntegrity.completeAck = resolve })
  window.qaIntegrity = {
    changeEpoch() { l12State.resourceEpoch = 'new-process' },
    reads,
    renew(token) { start(); platformState.token = token },
    sync(revision = 0, epoch = 'first') {
      l12State.accountId = platformState.account.id
      l12State.resourceEpoch = epoch
      l12State.resourceRevisions.rankedIntegrity = revision
      window.dispatchEvent(new CustomEvent('l12-resource-rankedIntegrity', {
        detail: { fullSync: true, integrityBaselineEpoch: revision === 0 ? epoch : undefined },
      }))
    },
    reconnect() { start(); this.sync() },
  }
}
createApp({render:()=>h(mode==='admin'?Admin:['history', 'historyCases'].includes(mode)?History:Notice)}).use(router).mount('#app');`
const server = await createServer({ root, server: { host: '127.0.0.1', port: 0 }, plugins: [{ name: 'integrity-test-fixture', resolveId(id) { if (id === '/__integrity__.js') return id }, load(id) { if (id === '/__integrity__.js') return entry }, configureServer(s) { s.middlewares.use((req, res, next) => { if (req.url?.startsWith('/__integrity__?')) { res.setHeader('Content-Type', 'text/html'); res.end('<meta name="viewport" content="width=device-width,initial-scale=1"><div id="app"></div><script type="module" src="/__integrity__.js"></script>'); return } next() }) } }] })
const effect = { accountId: 'qa-owner', username: '对方测试长昵称十二军团', scoreDelta: -240, restrictionUntil: '2026-09-24T02:00:00+08:00', rewardOutcome: '撤销已确认违规对局的收益' }
const decision = { decisionId: 'decision-fixture', disposition: 'confirmed', effectiveDisposition: 'confirmed', matchIds: ['match-fixture'], reason: '经核查存在反复极短投降并向固定账号输送收益。', evidence: '合成测试证据，不是真实玩家', actorName: '测试管理员', createdAt: '2026-09-10T02:00:00+08:00', accountEffects: [effect] }
const notification = { id: 'notice-fixture', decisionId: decision.decisionId, matchIds: decision.matchIds, outcome: 'confirmed', reason: decision.reason, decidedAt: decision.createdAt, scoreDelta: effect.scoreDelta, restrictionUntil: effect.restrictionUntil, appealGuidance: '如有异议，可在判罚历史提交申诉。申诉不会自动解除限制。', acknowledged: false }
const row = { id: 'audit-fixture', matchId: 'match-fixture', seasonId: 'fixture-season', firstAccountId: 'qa-owner', firstPlayer: '对方测试长昵称十二军团', secondAccountId: 'qa-other', secondPlayer: '合成对方', durationMs: 20000, meaningfulCommandCount: 0, conclusionKind: 'surrender', signals: [{ code: 'very-short-match', label: '异常极短对局' }], reviewRecommended: true, enforcement: 'none', createdAt: decision.createdAt }
let browser
try {
  await server.listen(); browser = await chromium.launch({ headless: true, channel: 'msedge' })
  const page = await browser.newPage(); const errors = []; const requests = []
  page.on('pageerror', e => errors.push(e.message))
  let acked = false; let failAck = true; let appealed = false
  await page.route('**/*', async route => {
    const url = new URL(route.request().url()); if (url.hostname !== '127.0.0.1') return route.abort()
    if (!url.pathname.startsWith('/api/')) return route.continue()
    const method = route.request().method(); const body = route.request().postDataJSON?.(); requests.push({ path: url.pathname, method, body })
    let value = {}; let status = 200
    if (url.pathname.endsWith('integrity-audits')) value = { items: [{ ...row, effectiveDisposition: 'unreviewed' }], nextCursor: null }
    else if (url.pathname.endsWith('/preview')) value = { revision: 1, requestId: body.requestId, disposition: body.disposition, canConfirm: true, blockingReasons: [], matchIds: body.matchIds, accountEffects: [effect] }
    else if (url.pathname.endsWith('/decisions')) value = method === 'POST' ? decision : { items: [decision], nextCursor: null }
    else if (url.pathname.endsWith('/notifications')) value = { items: url.searchParams.get('unreadOnly') === 'true' && acked ? [] : [notification], unreadCount: acked ? 0 : 1 }
    else if (url.pathname.endsWith('/ack')) { if (failAck) { failAck = false; status = 503; value = { message: '模拟网络失败' } } else { acked = true; value = { acknowledged: true } } }
    else if (url.pathname.endsWith('/appeals')) { if (method === 'POST') { appealed = true; value = { id: 'appeal-fixture' } } else value = { items: appealed ? [{ id: 'appeal-fixture', decisionId: decision.decisionId, statement: '网络异常并非故意投降，请核对连接日志。', status: 'reviewing', revision: 1, createdAt: decision.createdAt, reply: '已进入复核，正在核对记录。' }] : [] } }
    return route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(value) })
  })
  const base = `http://127.0.0.1:${server.httpServer.address().port}/__integrity__?mode=`
  await page.goto(base + 'readCases')
  await page.waitForFunction(() => window.qaIntegrity?.reads.length === 1)
  const observed = await page.evaluate(async () => {
    const qa = window.qaIntegrity
    const counts = []
    const tick = async () => { await new Promise(resolve => setTimeout(resolve, 0)); counts.push(qa.reads.length) }
    const empty = i => qa.reads[i].resolve({ items: [] })
    qa.sync(); empty(0); await tick() // unchanged, concurrent, empty
    qa.sync(); await tick() // completed replies are never cached
    qa.renew('second'); await tick() // same account, new credential while old request pending
    qa.reads[1].resolve({ items: [{ id: 'retired', reason: 'retired' }] }); await tick()
    if (document.querySelector('.integrity-notice')) throw Error('late reply crossed credential rotation')
    qa.sync(); qa.reads[2].reject(Error('offline')); await tick() // retry the coalesced signal
    qa.renew('third'); await tick()
    qa.sync(2); empty(4); await tick() // positive revision must reread
    qa.renew('fourth'); await tick()
    qa.reconnect(); empty(6); await tick() // revised socket ownership
    qa.renew('fifth'); await tick()
    qa.sync(); qa.reads[8].resolve({ items: [{ id: 'live', reason: 'live' }] }); await tick()
    if (!document.querySelector('.integrity-notice')) throw Error('nonempty notice delayed')
    window.qaAccount('other'); await tick()
    if (document.querySelector('.integrity-notice')) throw Error('previous notice leaked')
    qa.reads[9].resolve({ items: [{ id: 'retired', reason: 'retired' }] }); await tick()
    if (document.querySelector('.integrity-notice')) throw Error('late reply crossed accounts')
    qa.sync(); window.dispatchEvent(new Event('l12-integrity-changed')); empty(10); await tick()
    empty(11); await tick()
    let hidden = true
    Object.defineProperty(document, 'hidden', { configurable: true, get: () => hidden })
    window.dispatchEvent(new Event('l12-integrity-changed')); await tick()
    hidden = false; document.dispatchEvent(new Event('visibilitychange')); await tick()
    qa.reads[12].resolve({ items: [{ id: 'ack', reason: 'ack' }] }); await tick()
    document.querySelector('.integrity-notice footer button').click()
    if (!qa.completeAck) throw Error('ack did not start')
    qa.renew('sixth'); await tick()
    qa.completeAck(); await tick()
    empty(13); await tick() // late ack must not invalidate the next session
    qa.renew('seventh'); await tick()
    qa.sync(); qa.changeEpoch(); empty(14); await tick()
    return counts
  })
  assert.deepEqual(observed, [1, 2, 3, 3, 4, 5, 6, 7, 8, 9, 10, 11, 11, 12, 12, 12, 13, 13, 14, 14, 14, 15, 16])
  console.log('Integrity reads passed: overlap, completed read, failure, revision, reconnect, notice, identity, invalidation, visibility, late ack and epoch')
  await page.goto(base + 'admin'); await page.getByText('选择此局', { exact: true }).click()
  assert.equal(requests.filter(r => /\/(decisions|appeals)$/.test(r.path)).length,0)
  await page.getByRole('button', {name:'处罚与处置记录'}).click()
  await page.getByText('复核撤销').waitFor()
  await page.getByRole('button', {name:'玩家申诉'}).click()
  await page.getByText('暂无申诉', { exact:false }).waitFor()
  await page.getByRole('button', {name:/风险复核/}).click()
  assert.ok(await page.locator('.integrity-row input').first().isChecked())
  await page.locator('.integrity-actions select').selectOption('confirmed')
  await page.locator('.restriction input[type="checkbox"]').first().check()
  await page.locator('.restriction input[type="number"]').fill('14')
  await page.locator('.integrity-actions form textarea').nth(0).fill('三场重复极短对局合成证据')
  await page.locator('.integrity-actions form textarea').nth(1).fill('经复核确认存在刷分行为')
  await page.getByRole('button', { name: '预览影响', exact: true }).click()
  await page.locator('.preview').waitFor(); assert.equal(requests.find(r => r.path.endsWith('/preview')).body.restrictionDays, 14)
  await page.getByRole('button', { name: '确认执行本次处置' }).click(); await page.getByText('已登记：确认违规', { exact: false }).waitFor()
  assert.equal(requests.filter(r => r.method === 'POST' && r.path.endsWith('/decisions')).length, 1)
  for (const size of [{ width: 1280, height: 720 }, { width: 390, height: 844 }]) {
    await page.setViewportSize(size); await page.screenshot({ path: path.join(out, `admin-${size.width}.png`), fullPage: true })
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'admin overflow')
  }
  await page.goto(base + 'notice'); await page.locator('.integrity-notice').waitFor()
  await page.getByRole('button', { name: '我要申诉', exact: true }).click(); await page.locator('.ranked-appeal-form textarea').fill('网络异常并非故意投降，请核对连接日志。')
  await page.getByRole('button', { name: '提交申诉', exact: true }).click(); await page.getByText('申诉已提交。', { exact: false }).waitFor()
  assert.equal(requests.filter(r => r.method === 'POST' && r.path.endsWith('/appeals')).length, 1)
  await page.screenshot({ path: path.join(out, 'notice-390.png'), fullPage: true })
  await page.getByRole('button', { name: '我知道了' }).click(); await page.getByText('模拟网络失败', { exact: false }).waitFor(); assert.equal(await page.locator('.integrity-notice').count(), 1)
  await page.getByRole('button', { name: '我知道了' }).click(); await page.locator('.integrity-notice').waitFor({ state: 'detached' })
  await page.goto(base + 'history'); await page.getByText('已进入复核，正在核对记录。', { exact: false }).waitFor(); assert.equal(await page.locator('.penalty-history .history-scroll').first().locator('article').count(), 1, 'ack must retain history')
  await page.screenshot({ path: path.join(out, 'history-390.png'), fullPage: true })
  // Both reads support retry. Stale callbacks cannot finish the next account's pending read.
  await page.goto(base + 'historyCases')
  const history = page.locator('.penalty-history')
  const retry = history.getByRole('button', { name: '刷新' })
  async function answer(index, method, items = null) {
    await page.waitForFunction(i => window.historyReads?.length > i, index)
    const requested = await page.evaluate(async ({ index, items }) => {
      const read = window.historyReads[index]
      if (items) read.resolve({ items })
      else read.reject(new Error('读取失败'))
      await new Promise(resolve => setTimeout(resolve, 0))
      return read.method
    }, { index, items })
    assert.equal(requested, method)
  }
  await answer(0, 'notifications')
  await history.getByRole('alert').waitFor()
  assert.doesNotMatch(await history.innerText(), /暂无|我的申诉/)
  await retry.click()
  await answer(1, 'notifications', [notification])
  await answer(2, 'appeals')
  await history.getByRole('alert').waitFor()
  assert.equal(await history.locator('article').count(), 1)
  assert.doesNotMatch(await history.innerText(), /暂无|我的申诉/)
  await retry.click()
  await page.waitForFunction(() => window.historyReads.length === 4)
  await page.evaluate(() => window.qaAccount('qa-next'))
  await page.waitForFunction(() => window.historyReads.length === 5)
  await answer(3, 'notifications', [notification])
  assert.equal(await retry.isDisabled(), true)
  assert.equal(await history.locator('article').count(), 0)
  await answer(4, 'notifications', [])
  await answer(5, 'appeals', [])
  assert.match(await history.innerText(), /暂无处置记录/)
  assert.match(await history.innerText(), /暂无申诉/)
  assert.equal(await retry.isEnabled(), true)
  assert.equal(await history.getByRole('alert').count(), 0)
  await retry.click()
  await answer(6, 'notifications', [notification])
  await answer(7, 'appeals')
  assert.doesNotMatch(await history.innerText(), /暂无|我的申诉/)
  assert.equal(await history.locator('article').count(), 1)
  await retry.click()
  await answer(8, 'notifications', [notification])
  await page.waitForFunction(() => window.historyReads.length === 10)
  await page.evaluate(() => window.dispatchEvent(new Event('l12-integrity-changed')))
  await answer(10, 'notifications', [notification])
  await answer(11, 'appeals', [{id:'latest', status:'open', createdAt:notification.decidedAt, statement:'更新后申诉'}])
  await answer(9, 'appeals', [])
  assert.match(await history.innerText(), /更新后申诉/)
  assert.doesNotMatch(await history.innerText(), /暂无申诉/)
  // A delayed command must neither hold the next user's lock nor unlock their newer command.
  const lockStates = await page.evaluate(async () => {
    const { useAdminRiskAction } = await import('/src/l12/site/useAdminRiskAction.ts')
    const scope = window.testScope()
    const controls = scope.run(() => useAdminRiskAction())
    const pending = []
    const confirm = () => {
      controls.requestRiskAction({
        title: '测试', impact: '仅测试', review: { id: 'fixture' }, allowed: () => true,
        inputs: () => [], run: () => new Promise(resolve => pending.push(resolve)),
      })
      return controls.confirmRiskAction()
    }
    try {
      const first = confirm()
      const states = [controls.riskBusy.value]
      window.qaAccount('second')
      states.push(controls.riskBusy.value)
      const second = confirm()
      states.push(controls.riskBusy.value)
      pending[0]()
      await first
      states.push(controls.riskBusy.value)
      pending[1]()
      await second
      states.push(controls.riskBusy.value)
      return states
    } finally { scope.stop() }
  })
  assert.deepEqual(lockStates, [true, false, true, true, false])
  assert.deepEqual(errors, []); console.log('Ranked integrity UI passed: admin 14-day preview/confirm, long-name containment, notice retry/ack, private history and appeal submission/reply.')
} finally { await browser?.close(); await server.close() }
