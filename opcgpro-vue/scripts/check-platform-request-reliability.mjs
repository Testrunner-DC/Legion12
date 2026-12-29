import assert from 'node:assert/strict'
import fs from 'node:fs'
import ts from 'typescript'

const source = fs.readFileSync(new URL('../src/l12/platformRequestReliability.ts', import.meta.url), 'utf8')
const javascript = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText
const { createRequestCoordinator, RequestDeadlineError } = await import(
  `data:text/javascript;base64,${Buffer.from(javascript).toString('base64')}`
)
const tick = () => new Promise(resolve => setTimeout(resolve, 0))
let checks = 0

{
  const coordinator = createRequestCoordinator(4)
  const releases = []
  let maximumActive = 0
  let active = 0
  const requests = Array.from({ length: 8 }, (_, index) => coordinator.execute({
    key: `read-${index}`, method: 'GET', timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: async () => {
      active += 1
      maximumActive = Math.max(maximumActive, active)
      await new Promise(resolve => releases.push(resolve))
      active -= 1
      return index
    },
  }))
  await tick()
  assert.equal(coordinator.snapshot().active, 4); checks += 1
  assert.equal(coordinator.snapshot().queued, 4); checks += 1
  releases.splice(0).forEach(resolve => resolve())
  await tick()
  releases.splice(0).forEach(resolve => resolve())
  assert.deepEqual(await Promise.all(requests), [0, 1, 2, 3, 4, 5, 6, 7]); checks += 1
  assert.equal(maximumActive, 4); checks += 1
}

{
  const coordinator = createRequestCoordinator(4)
  let reads = 0
  let finish
  const request = {
    key: 'account-a\nGET\n/api/profile', method: 'GET', timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: async () => { reads += 1; await new Promise(resolve => { finish = resolve }); return { ok: true } },
  }
  const first = coordinator.execute(request)
  const second = coordinator.execute(request)
  assert.equal(first, second); checks += 1
  await tick()
  assert.equal(reads, 1); checks += 1
  finish()
  assert.deepEqual(await second, { ok: true }); checks += 1
}

{
  const coordinator = createRequestCoordinator(4)
  let writes = 0
  const finishes = []
  const request = {
    key: 'account-a\nPOST\n/api/action\n{"value":1}', method: 'POST', timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => true, retryDelayMs: () => 0,
    run: async () => { writes += 1; await new Promise(resolve => { finishes.push(resolve) }); return 'done' },
  }
  const first = coordinator.execute(request)
  const second = coordinator.execute(request)
  await tick()
  assert.equal(writes, 2); checks += 1
  finishes.splice(0).forEach(resolve => resolve())
  assert.equal(await first, 'done'); checks += 1
  assert.equal(await second, 'done'); checks += 1
}

{
  const coordinator = createRequestCoordinator(2)
  let attempts = 0
  const result = await coordinator.execute({
    key: 'retry-read', method: 'GET', timeoutMs: 1_000, maxAttempts: 3,
    shouldRetry: error => error instanceof TypeError, retryDelayMs: () => 0,
    run: async () => { attempts += 1; if (attempts < 3) throw new TypeError('offline'); return 'fresh' },
  })
  assert.equal(result, 'fresh'); checks += 1
  assert.equal(attempts, 3); checks += 1

  let mutationAttempts = 0
  await assert.rejects(coordinator.execute({
    key: 'one-write', method: 'POST', timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => true, retryDelayMs: () => 0,
    run: async () => { mutationAttempts += 1; throw new TypeError('offline') },
  }), TypeError)
  assert.equal(mutationAttempts, 1); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let attempts = 0
  const result = await coordinator.execute({
    key: 'replayable-write', method: 'POST', correlationId: 'replayable-write-correlation',
    timeoutMs: 1_000, maxAttempts: 3,
    shouldRetry: error => error instanceof TypeError, retryDelayMs: () => 0,
    run: async () => { attempts += 1; if (attempts < 3) throw new TypeError('temporary'); return 'applied' },
  })
  assert.equal(result, 'applied'); checks += 1
  assert.equal(attempts, 3); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let attempts = 0
  const result = await coordinator.execute({
    key: 'replayable-timeout', method: 'PUT', correlationId: 'replayable-timeout-correlation',
    timeoutMs: 10, maxAttempts: 2, retryOnDeadline: true,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: signal => {
      attempts += 1
      if (attempts === 2) return Promise.resolve('after-timeout-replay')
      return new Promise((_, reject) => signal.addEventListener('abort', () => {
        reject(new DOMException('aborted', 'AbortError'))
      }, { once: true }))
    },
  })
  assert.equal(result, 'after-timeout-replay'); checks += 1
  assert.equal(attempts, 2); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let attempts = 0
  const result = await coordinator.execute({
    key: 'read-timeout-replay', method: 'GET', correlationId: 'read-timeout-correlation',
    timeoutMs: 10, maxAttempts: 2, retryOnDeadline: true,
    shouldRetry: () => true, retryDelayMs: () => 0,
    run: signal => {
      attempts += 1
      if (attempts === 2) return Promise.resolve('read-after-timeout-replay')
      return new Promise((_, reject) => signal.addEventListener('abort', () => {
        reject(new DOMException('aborted', 'AbortError'))
      }, { once: true }))
    },
  })
  assert.equal(result, 'read-after-timeout-replay'); checks += 1
  assert.equal(attempts, 2); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let attempts = 0
  await assert.rejects(coordinator.execute({
    key: 'retry-deadline-correlation', method: 'GET', correlationId: 'retry-correlation',
    timeoutMs: 15, maxAttempts: 3,
    shouldRetry: error => error instanceof TypeError, retryDelayMs: () => 0,
    run: signal => {
      attempts += 1
      if (attempts === 1) throw new TypeError('retry-me')
      return new Promise((_, reject) => signal.addEventListener('abort', () => {
        reject(new DOMException('aborted', 'AbortError'))
      }, { once: true }))
    },
  }), error => error instanceof RequestDeadlineError && error.correlationId === 'retry-correlation')
  assert.equal(attempts, 2); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let observedAbort = false
  await assert.rejects(coordinator.execute({
    key: 'deadline', method: 'GET', timeoutMs: 10, maxAttempts: 1,
    correlationId: 'deadline-correlation',
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: signal => new Promise((_, reject) => signal.addEventListener('abort', () => {
      observedAbort = true
      reject(new DOMException('aborted', 'AbortError'))
    }, { once: true })),
  }), error => error instanceof RequestDeadlineError && error.correlationId === 'deadline-correlation'
    && error.attempt === 1 && error.queueWaitMs >= 0)
  assert.equal(observedAbort, true); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let releaseFirst
  let queuedRuns = 0
  const first = coordinator.execute({
    key: 'first', method: 'GET', timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: () => new Promise(resolve => { releaseFirst = resolve }),
  })
  await tick()
  const controller = new AbortController()
  const queued = coordinator.execute({
    method: 'GET', signal: controller.signal, timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: async () => { queuedRuns += 1; return 'unexpected' },
  })
  controller.abort()
  await assert.rejects(queued, error => error?.name === 'AbortError')
  assert.equal(queuedRuns, 0); checks += 1
  releaseFirst('released')
  assert.equal(await first, 'released'); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let releaseFirst
  let queuedRuns = 0
  const first = coordinator.execute({
    key: 'queue-holder', method: 'GET', timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: () => new Promise(resolve => { releaseFirst = resolve }),
  })
  await tick()
  const queued = coordinator.execute({
    method: 'GET', timeoutMs: 10, maxAttempts: 1,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: async () => { queuedRuns += 1; return 'queued-success' },
  })
  // A request may wait behind the concurrency gate without consuming its
  // network deadline. This is the regression for the false timeout burst.
  releaseFirst('released')
  await first
  assert.equal(await queued, 'queued-success'); checks += 1
  assert.equal(queuedRuns, 1); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let attempts = 0
  const startedAt = Date.now()
  await assert.rejects(coordinator.execute({
    key: 'total-deadline', method: 'GET', timeoutMs: 35, maxAttempts: 3,
    shouldRetry: () => true, retryDelayMs: () => 30,
    run: async () => { attempts += 1; throw new TypeError('offline') },
  }), RequestDeadlineError)
  assert.equal(attempts, 2); checks += 1
  assert(Date.now() - startedAt < 80); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  let calls = 0
  const request = {
    key: 'cleared-after-failure', method: 'GET', timeoutMs: 1_000, maxAttempts: 1,
    shouldRetry: () => false, retryDelayMs: () => 0,
    run: async () => { calls += 1; if (calls === 1) throw new Error('first failed'); return 'second succeeded' },
  }
  await assert.rejects(coordinator.execute(request), /first failed/)
  assert.equal(await coordinator.execute(request), 'second succeeded'); checks += 1
  assert.deepEqual(coordinator.snapshot(), { active: 0, queued: 0, reads: 0, mutations: 0 }); checks += 1
}

{
  const coordinator = createRequestCoordinator(1)
  const abort = new AbortController()
  let attempts = 0
  const config = {
    key: 'slow', method: 'GET', signal: abort.signal, timeoutMs: 500, maxAttempts: 3, retryOnDeadline: true,
    shouldRetry: () => true, retryDelayMs: () => 500,
    run: async () => { attempts++; throw new TypeError('offline') },
  }
  const first = coordinator.execute(config)
  await tick()
  assert.equal(coordinator.snapshot().active, 0)
  assert.equal(coordinator.execute(config), first)
  assert.equal(await coordinator.execute({ ...config, key: 'next', run: async () => 'ready' }), 'ready')
  abort.abort()
  await assert.rejects(first, { name: 'AbortError' })
  assert.equal(attempts, 1)
  checks += 5
}

const platform = fs.readFileSync(new URL('../src/l12/platform.ts', import.meta.url), 'utf8')
const siteContentPanel = fs.readFileSync(new URL('../src/l12/site/AdminSiteContentPanel.vue', import.meta.url), 'utf8')
const draftVersionHelpers = platform.replace(/\r\n/g, '\n').match(/function contentDraftUsesEntryVersion\(key: string\) \{[\s\S]*?\n\}\n+function contentDraftExpectedVersion\(key: string, expectedVersion\?: number\) \{[\s\S]*?\n\}/)
assert(draftVersionHelpers); checks += 1
const draftVersionJavaScript = ts.transpileModule('export ' + draftVersionHelpers[0].replace(/\nfunction contentDraftExpectedVersion/, '\nexport function contentDraftExpectedVersion'), {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText
const { contentDraftUsesEntryVersion, contentDraftExpectedVersion } = await import(
  `data:text/javascript;base64,${Buffer.from(draftVersionJavaScript).toString('base64')}`
)
for (const key of ['rules.center', 'rules.rulings']) {
  assert.equal(contentDraftUsesEntryVersion(key), true); checks += 1
  assert.equal(contentDraftExpectedVersion(key, 33), 33); checks += 1
}
for (const key of ['home.composition', 'home.headline', 'rules.notice', 'site.legal']) {
  assert.equal(contentDraftUsesEntryVersion(key), false); checks += 1
  assert.equal(contentDraftExpectedVersion(key, 33), undefined); checks += 1
}
const serverRoot = new URL('../../服务端WebSocket/TwelveLegions/', import.meta.url)
const serverConflictText = fs.readdirSync(serverRoot, { withFileTypes: true })
  .filter(entry => entry.isFile() && entry.name.endsWith('.cs'))
  .map(entry => fs.readFileSync(new URL(entry.name, serverRoot), 'utf8'))
  .join('\n')
assert(platform.includes('PLATFORM_MAX_CONCURRENT_REQUESTS = 4')); checks += 1
assert(platform.includes('PLATFORM_REPLAYABLE_MUTATION_MAX_ATTEMPTS = 3')); checks += 1
assert(platform.includes('function hasIdempotencyKey(init: RequestInit)')); checks += 1
assert(platform.includes('init.body instanceof FormData')); checks += 1
assert(platform.includes('const replayableMutation = !safeRead && hasIdempotencyKey(fetchInit)')); checks += 1
assert(platform.includes('retryOnDeadline: safeRead || replayableMutation')); checks += 1
assert(!platform.includes('请求超时，请稍后重试')); checks += 1
assert(!serverConflictText.includes('资源版本已变化，请刷新后重试')); checks += 1
assert(!serverConflictText.includes('请刷新后重试')); checks += 1
assert(platform.includes('retryBaseDelayMs')); checks += 1
assert(platform.includes('操作结果尚未确认，请刷新页面查看，勿重复提交')); checks += 1
assert(platform.includes('加载失败，请刷新页面') && !platform.includes('读取执行超时')); checks += 1
assert(platform.includes('const logicalCorrelationId = newLogicalCorrelationId()')); checks += 1
assert(platform.includes("timeout ? error.correlationId : logicalCorrelationId")); checks += 1
assert(platform.includes('async function saveContentDraftWithRecovery')); checks += 1
assert(platform.includes('async function saveContentDraftBatchWithRecovery')); checks += 1
assert(platform.includes("const idempotencyKey = commandKey('draft-rebase')")
  || platform.includes("idempotencyKey = commandKey('draft-rebase')")); checks += 1
assert(platform.includes('contentDraftExpectedVersion(key, expectedVersion)')); checks += 1
assert(platform.includes('if (!usesEntryVersion || !isContentVersionConflict(error)) throw error')); checks += 1
assert(siteContentPanel.includes('adminApi.saveContentDraft(homeCompositionKey, serializeHomeComposition(composition))')); checks += 1
assert(!siteContentPanel.includes('saveContentDraft(homeCompositionKey, serializeHomeComposition(composition), contentEntries')); checks += 1
assert(platform.includes('PLATFORM_READ_MAX_ATTEMPTS = 3') && platform.includes('Math.min(reliability.maxAttempts ?? readLimit, readLimit)')); checks += 1
assert(platform.includes('Math.min(reliability.timeoutMs ?? maximumTimeoutMs, maximumTimeoutMs)')); checks += 1
assert(!platform.includes('dedupe?: boolean')); checks += 1
assert(platform.includes("'stale_session'")); checks += 1
assert(platform.includes('retryAfterMilliseconds(response)')); checks += 1
assert(!/\[408, 425, 429, 500, 502, 503, 504\]/.test(platform)); checks += 1
assert(/\[408, 425, 500, 502, 503, 504\]/.test(platform)); checks += 1
assert(platform.includes("subtle.digest('SHA-256'")); checks += 1
assert(platform.includes('safeRead && !fetchInit.signal')); checks += 1
assert(!platform.includes('requestBodyKey(fetchInit.body)')); checks += 1
assert(platform.includes("pageView: method === 'POST' && path === '/api/telemetry/page-view'")); checks += 1

{
  const coordinator = createRequestCoordinator(4)
  const started = []
  const releases = new Map()
  const start = (id, pageView, signal) => coordinator.execute({
    method: pageView ? 'POST' : 'GET', pageView, signal, timeoutMs: 2000, maxAttempts: 1,
    retryOnDeadline: !pageView, shouldRetry: () => false, retryDelayMs: () => 0,
    run: () => new Promise(resolve => {
      started.push(id)
      releases.set(id, () => resolve(id))
    }),
  })
  const cancel = new AbortController()
  const first = start('pv1', true)
  const cancelled = start('pv2', true, cancel.signal)
  const rest = [start('pv3', true), start('pv4', true)]
  const reads = ['login', 'deck', 'friends', 'rank'].map(id => start(id, false))
  await tick()
  assert.deepEqual(started, ['pv1', 'login', 'deck', 'friends']); checks += 1
  cancel.abort()
  await assert.rejects(cancelled, error => error.name === 'AbortError'); checks += 1
  releases.get('deck')()
  await tick()
  assert.equal(started.at(-1), 'rank'); checks += 1
  for (const id of ['login', 'friends', 'rank']) releases.get(id)()
  await Promise.all(reads)
  assert.equal(coordinator.snapshot().active, 1); checks += 1
  releases.get('pv1')()
  await first
  await tick()
  assert.deepEqual(started.slice(5), ['pv3']); checks += 1
  releases.get('pv3')()
  await tick()
  releases.get('pv4')()
  assert.deepEqual(await Promise.all(rest), ['pv3', 'pv4']); checks += 1
  assert.deepEqual(coordinator.snapshot(), { active: 0, queued: 0, reads: 0, mutations: 0 }); checks += 1
}

console.log(`Platform request reliability: ${checks}/${checks} checks passed`)
