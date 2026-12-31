import { effectsUrl } from './current-card-effects-fixture.mjs'
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'
import { reactive, watch } from 'vue'
import { compileScript, compileTemplate, parse } from '@vue/compiler-sfc'
import './test-deck-catalog-cache.mjs'
import { TransactionFixtureStorage, databaseUrl, draftUrl, bindTransactionFaults, transactionModel } from './deck-transaction-test-fixture.mjs'

const deckSourceUrl = new URL('../src/l12/decks.ts', import.meta.url)
const editorSourceUrl = new URL('../src/l12/L12DeckEditor.vue', import.meta.url)
const deckSource = readFileSync(deckSourceUrl, 'utf8').replaceAll('\r\n', '\n')
const editorSource = readFileSync(editorSourceUrl, 'utf8').replaceAll('\r\n', '\n')
const openingHandImport = `import {
  NORMAL_OPENING_HAND_CARD_TYPES,
  bypassesNormalDrawDeck,
  isDerivedDeckSpecialCard,
  isNormalOpeningHandCard,
  normalOpeningHandCopies,
} from './openingHandEligibility'`

class MemoryStorage {
  values = new Map()
  get length() { return this.values.size }
  clear() { this.values.clear() }
  getItem(key) { return this.values.has(key) ? this.values.get(key) : null }
  key(index) { return [...this.values.keys()][index] ?? null }
  removeItem(key) { this.values.delete(key) }
  setItem(key, value) { this.values.set(key, String(value)) }
}

globalThis.localStorage = new TransactionFixtureStorage()
bindTransactionFaults(globalThis.localStorage)
// 隔离 Node 实验性 Web Locks；共享锁排序由下方确定性夹具单独覆盖。
Object.defineProperty(globalThis, 'navigator', { configurable: true, writable: true, value: {} })
const platformState = reactive({ account: null, token: '' })
let requestHandler = async () => { throw new Error('Unexpected platform request') }
let requestEntryCount = 0
async function waitForRequest(count) {
  for (let turn = 0; requestEntryCount < count && turn < 20; turn++) await new Promise(resolve => setImmediate(resolve))
  assert.ok(requestEntryCount >= count, 'The intended HTTP request must actually start before changing its handler or actor')
}
globalThis.__deckAuthorityTestPlatform = {
  platformState,
  watch,
  getEffectiveOperationsPolicy: async () => ({ defaultPresetDeckIds: [] }),
  getDeckCoverRequestHeaders: () => ({ 'X-L12-Deck-Cover': '1' }),
  getRepresentativeDeckRequestHeaders: () => ({ 'X-L12-Deck-Cover': '2' }),
  platformRequest: (...args) => { requestEntryCount++; return requestHandler(...args) },
}

const productionModuleUrl = source => 'data:text/javascript;base64,' + Buffer.from(ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText).toString('base64')
const publicDeckCounters = await import(productionModuleUrl(
  readFileSync(new URL('../src/l12/site/publicDeckEntry.ts', import.meta.url), 'utf8')))
const coverUrl = productionModuleUrl(readFileSync(new URL('../src/l12/deckCover.ts', import.meta.url), 'utf8'))
const publicDeckSummaries = await import(productionModuleUrl(
  readFileSync(new URL('../src/l12/site/publicDeckSummary.ts', import.meta.url), 'utf8')
    .replace("from '../deckCover'", "from '" + coverUrl + "'")))
const binaryUrl = productionModuleUrl(readFileSync(new URL('../src/l12/deckCodeCodec.ts', import.meta.url), 'utf8'))
const codecUrl = productionModuleUrl(readFileSync(new URL('../src/l12/deckCacheCodec.ts', import.meta.url), 'utf8')
  .replace("from './deckCodeCodec'", "from '" + binaryUrl + "'"))
const storageUrl = productionModuleUrl(readFileSync(new URL('../src/l12/deckCacheStorage.ts', import.meta.url), 'utf8')
  .replace("from './deckCodeCodec'", "from '" + binaryUrl + "'")
  .replace("from './deckCacheCodec'", "from '" + codecUrl + "'"))
const cacheStorage = await import(storageUrl)

const executableSource = "const normalizeFactionKey = value => value; const isOfficialFaction = () => true; const factionLabel = value => value;\n" + deckSource
  .replace("from './data/currentCardEffects'", "from '" + effectsUrl + "'")
  .replace("from './deckCacheDatabase'", `from '${databaseUrl}'`)
  .replace("from './site/deckEditorDraft'", `from '${draftUrl}'`)
  .replace("from './browserStorage'", "from '" + productionModuleUrl(readFileSync(new URL('../src/l12/browserStorage.ts', import.meta.url), 'utf8')) + "'")
  .replace("from './deckCover'", "from '" + coverUrl + "'")
  .replace("import { watch } from 'vue'", 'const { watch } = globalThis.__deckAuthorityTestPlatform')
  .replace("from './deckCacheStorage'", "from '" + storageUrl + "'")
  .replace("from './deckCacheCodec'", "from '" + codecUrl + "'")
  .replace("import { normalizeLookupCardType } from './cardPresentation'", "const normalizeLookupCardType = value => value")
  .replace("import { factionLabel, isOfficialFaction, normalizeFactionKey } from './factionPresentation'", "")
  // Keep the isolated fixture resilient to formatter/newline changes in the
  // production import while preserving the real source module untouched.
  .replace(/import\s*\{\s*factionLabel\s*,\s*isOfficialFaction\s*,\s*normalizeFactionKey\s*\}\s*from\s*['\"]\.\/factionPresentation['\"]/m,
    "")
  .replace(
    "import { getDeckCoverRequestHeaders, getRepresentativeDeckRequestHeaders, getEffectiveOperationsPolicy, platformRequest, platformState, type OperationsCardRestriction } from './platform'",
    "const { getDeckCoverRequestHeaders, getRepresentativeDeckRequestHeaders, getEffectiveOperationsPolicy, platformRequest, platformState } = globalThis.__deckAuthorityTestPlatform",
  )
  .replace("import { deploymentPath, deploymentBasePath } from './deploymentBase'", "const deploymentPath = value => value; const deploymentBasePath = '/'")
  .replace("import moraleIdentityData from '../../../服务端WebSocket/TwelveLegions/Data/morale-identities.json'", 'const moraleIdentityData = []')
  .replace("import cardProductInclusionsData from '../../../服务端WebSocket/TwelveLegions/Data/card-product-inclusions.json'", 'const cardProductInclusionsData = { products: [], cards: [] }')
  .replace("import cardArchiveAssetsData from '../../../服务端WebSocket/TwelveLegions/Data/card-archive-assets.json'", 'const cardArchiveAssetsData = { cards: [] }')
  .replace("import thirdSeason from '../../../服务端WebSocket/TwelveLegions/Data/cards.s3.json'", 'const thirdSeason = []')
  .replace("import ex02 from '../../../服务端WebSocket/TwelveLegions/Data/cards.ex02.json'", 'const ex02 = []')
  .replace("import seasonTwoRulesData from '../../../服务端WebSocket/TwelveLegions/Data/cards.s2.json'", 'const seasonTwoRulesData = []')
  .replace(openingHandImport, `const NORMAL_OPENING_HAND_CARD_TYPES = new Set(['legion', 'tactic', 'artifact'])
const isDerivedDeckSpecialCard = card => card?.cardType === 'token' || card?.id === 'S02-01S1' || card?.id === 'S02-06S2'
const bypassesNormalDrawDeck = card => isDerivedDeckSpecialCard(card) || Boolean(card?.effect?.includes('构筑时不计入卡组数量'))
const isNormalOpeningHandCard = card => Boolean(card && NORMAL_OPENING_HAND_CARD_TYPES.has(card.cardType) && !bypassesNormalDrawDeck(card))
const normalOpeningHandCopies = (copies, cardForCopy) => copies.filter(copy => isNormalOpeningHandCard(cardForCopy(copy)))`)
const executableJavaScript = ts.transpileModule(executableSource, {
  compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
}).outputText
const decksModule = await import(`data:text/javascript;base64,${Buffer.from(executableJavaScript).toString('base64')}`).catch(error => { throw new Error('Production deck module failed: ' + error.message) })

function deck(name, updatedAt = '2026-09-09T00:00:00.000Z') {
  return { name, masterId: 'S01-01M1', cardIds: [], moraleIds: [], specialIds: [], updatedAt }
}

function owned(name, updatedAt = '2026-09-09T00:00:00.000Z', revision = 1, id = `id-${name}`) {
  return { ...deck(name, updatedAt), id, revision }
}

function accountKey(accountId = 'account-a') {
  return `l12-custom-decks-v1:${accountId}`
}

function seedAccountDecks(entries, accountId = 'account-a') {
  localStorage.setItem(accountKey(accountId), JSON.stringify(Object.fromEntries(entries.map(item =>
    [item.name, item.id ? item : { ...item, id: `id-${item.name}`, revision: 1 }]))))
}

function readAccountDecks(accountId = 'account-a') {
  return cacheStorage.requireDeckCache(cacheStorage.readDeckCache(localStorage, accountKey(accountId), 'account:' + accountId)).decks
}

function authenticate() {
  platformState.account = { id: 'account-a' }
  platformState.token = 'token-a'
}

function deferred() {
  let resolve
  let reject
  const promise = new Promise((onResolve, onReject) => { resolve = onResolve; reject = onReject })
  return { promise, resolve, reject }
}

async function authenticatedSyncUsesServerAuthority() {
  localStorage.clear()
  authenticate()
  seedAccountDecks([deck('已在服务器删除的旧预组')])
  const requests = []
  requestHandler = async (path, init = {}) => {
    requests.push([path, init.method ?? 'GET'])
    if (path === '/api/decks' && !init.method) return []
    throw new Error('同步不得上传本地陈旧牌库')
  }
  const result = await decksModule.syncSavedDecksFromAccount()
  assert.deepEqual(requests, [['/api/decks', 'GET']], '登录同步只能读取服务器，不能 PUT 远端缺失的旧缓存')
  assert.deepEqual(result, {})
  assert.deepEqual(readAccountDecks(), {}, '成功同步后服务器缺失项必须从账号缓存消失')
}

function authenticatedLoadDoesNotImplicitlyMigrateGuestCache() {
  localStorage.clear()
  authenticate()
  localStorage.setItem('l12-custom-decks-v1', JSON.stringify({ 游客旧牌库: deck('游客旧牌库') }))
  assert.deepEqual(decksModule.loadSavedDecks(), {}, '登录读取不得把全局游客/旧缓存自动复制到账号命名空间')
  assert.equal(localStorage.getItem(accountKey()), null)
}

async function deleteWaitsForServerAndPreservesFailure() {
  localStorage.clear()
  authenticate()
  seedAccountDecks([deck('待删除')])
  localStorage.setItem('l12-selected-custom-deck:account-a', '待删除')
  const pending = deferred()
  requestHandler = (path, init = {}) => {
    assert.equal(path, '/api/decks/by-id/id-%E5%BE%85%E5%88%A0%E9%99%A4?expectedRevision=1')
    assert.equal(init.method, 'DELETE')
    return pending.promise
  }
  const deletion = decksModule.deleteDeck('待删除')
  assert.ok(deletion instanceof Promise, '删除 API 必须可等待')
  assert.ok(readAccountDecks()['待删除'], '服务器响应前不得先删本地缓存')
  pending.resolve({})
  await deletion
  assert.deepEqual(readAccountDecks(), {})
  assert.equal(decksModule.loadSelectedDeckName('ranked', decksModule.loadSavedDecks()), '', 'Deleted selection is unresolved by the same atomic cache commit')
  assert.equal(localStorage.getItem('l12-selected-custom-deck:account-a'), '待删除', 'Selection physical key remains unchanged')

  seedAccountDecks([deck('删除失败保留')])
  localStorage.setItem('l12-selected-custom-deck:account-a', '删除失败保留')
  requestHandler = async () => { throw new Error('simulated DELETE 500') }
  await assert.rejects(decksModule.deleteDeck('删除失败保留'), /simulated DELETE 500/)
  assert.ok(readAccountDecks()['删除失败保留'], 'DELETE 失败必须保留牌库缓存')
  assert.equal(localStorage.getItem('l12-selected-custom-deck:account-a'), '删除失败保留')
}

async function deleteUsesSelectedIdentityAndRejectsStaleRevision() {
  localStorage.clear()
  authenticate()
  seedAccountDecks([owned('旧名称', undefined, 1, 'id-original')])
  const staleSelection = readAccountDecks()['旧名称']
  seedAccountDecks([
    owned('旧名称', undefined, 1, 'id-reused'),
    owned('已改名', undefined, 2, 'id-original'),
  ])
  requestHandler = async () => { throw new Error('陈旧选择不得发出删除请求') }
  await assert.rejects(decksModule.deleteDeck(staleSelection), /其他操作更新/)
  assert.equal(Object.keys(readAccountDecks()).length, 2)

  const selected = readAccountDecks()['已改名']
  requestHandler = async (path, init = {}) => {
    assert.equal(path, '/api/decks/by-id/id-original?expectedRevision=2')
    assert.equal(init.method, 'DELETE')
    return {}
  }
  await decksModule.deleteDeck(selected)
  assert.deepEqual(Object.keys(readAccountDecks()), ['旧名称'], '按 ID 删除不能误删复用旧名称的新牌库')
  assert.equal(readAccountDecks()['旧名称'].id, 'id-reused')
}

async function allSelectionScopesRemainIsolatedAfterAtomicDeletion() {
  assert.deepEqual(decksModule.L12_DECK_SELECTION_SCOPES,
    ['ranked', 'casual', 'friendly', 'sandbox-player', 'sandbox-opponent'])
  for (const actor of ['guest', 'account']) {
    localStorage.clear()
    if (actor === 'account') authenticate()
    else { platformState.account = null; platformState.token = '' }
    const cacheKey = actor === 'account' ? accountKey() : 'l12-custom-decks-v1'
    const selectionKey = actor === 'account' ? 'l12-selected-custom-deck:account-a' : 'l12-selected-custom-deck'
    const original = owned('所有模式待删除', undefined, 1, 'selection-original')
    const survivor = owned('其他模式保留', undefined, 1, 'selection-survivor')
    localStorage.setItem(cacheKey, JSON.stringify({ [original.name]: original, [survivor.name]: survivor }))
    const scopes = decksModule.L12_DECK_SELECTION_SCOPES
    for (const [index, scope] of scopes.entries()) {
      await decksModule.saveSelectedDeckName(scope, index % 2 ? survivor.name : original.name)
    }
    localStorage.setItem(selectionKey, original.id)
    const otherOwnerKey = 'l12-selected-custom-deck:account-b:ranked'
    localStorage.setItem(otherOwnerKey, 'other-owner-id')
    const pointers = new Map([selectionKey, ...scopes.map(scope => `${selectionKey}:${scope}`)]
      .map(key => [key, localStorage.getItem(key)]))
    requestHandler = async (path, init = {}) => {
      assert.equal(path, '/api/decks/by-id/selection-original?expectedRevision=1')
      assert.equal(init.method, 'DELETE')
      return {}
    }
    await decksModule.deleteDeck(original)
    const afterDelete = decksModule.loadSavedDecks()
    for (const [index, scope] of scopes.entries()) {
      assert.equal(decksModule.loadSelectedDeckName(scope, afterDelete), index % 2 ? survivor.name : '',
        `${actor}/${scope}: only deleted references become unresolved`)
    }
    for (const [key, raw] of pointers) assert.equal(localStorage.getItem(key), raw,
      `${actor}: selection keys must not be separately rewritten`)
    assert.equal(localStorage.getItem(otherOwnerKey), 'other-owner-id')
    requestHandler = async (path, init = {}) => {
      assert.equal(path, '/api/decks'); assert.equal(init.method, 'POST')
      return owned(original.name, undefined, 1, 'selection-replacement')
    }
    await decksModule.saveDeck(deck(original.name))
    const afterReplacement = decksModule.loadSavedDecks()
    for (const [index, scope] of scopes.entries()) assert.equal(
      decksModule.loadSelectedDeckName(scope, afterReplacement), index % 2 ? survivor.name : '',
      `${actor}/${scope}: reusing a deleted name must not revive its old selection`)
    await decksModule.saveSelectedDeckName('ranked', original.name)
    assert.equal(decksModule.loadSelectedDeckName('ranked', afterReplacement), original.name)
    for (const [index, scope] of scopes.entries()) {
      if (scope === 'ranked') continue
      assert.equal(decksModule.loadSelectedDeckName(scope, afterReplacement), index % 2 ? survivor.name : '',
        `${actor}/${scope}: explicit ranked selection cannot change another mode`)
    }
    assert.equal(localStorage.getItem(otherOwnerKey), 'other-owner-id')
  }
}

async function saveWaitsForServerAndPreservesFailure() {
  localStorage.clear()
  authenticate()
  seedAccountDecks([deck('原牌库')])
  localStorage.setItem('l12-selected-custom-deck:account-a', 'id-原牌库')
  localStorage.setItem('l12-selected-custom-deck:account-a:ranked', 'id-原牌库')
  const pending = deferred()
  requestHandler = () => pending.promise
  const saving = decksModule.saveDeck(deck('新牌库', '2026-09-09T01:00:00.000Z'))
  assert.ok(saving instanceof Promise, '保存 API 必须可等待')
  assert.equal(readAccountDecks()['新牌库'], undefined, '服务器响应前不得宣告本地保存成功')
  pending.resolve(owned('新牌库', '2026-09-09T01:00:01.000Z'))
  await saving
  assert.equal(readAccountDecks()['新牌库'].updatedAt, '2026-09-09T01:00:01.000Z', '缓存应采用服务器确认的版本')
  assert.equal(localStorage.getItem('l12-selected-custom-deck:account-a'), 'id-原牌库', '新建或复制不得改动旧版全局选择')
  assert.equal(localStorage.getItem('l12-selected-custom-deck:account-a:ranked'), 'id-原牌库', '新建或复制不得暗改排位选择')

  requestHandler = async () => { throw new Error('simulated PUT 500') }
  await assert.rejects(decksModule.saveDeck(deck('失败牌库')), /simulated PUT 500/)
  assert.equal(readAccountDecks()['失败牌库'], undefined, 'PUT 失败不得留下只在本地的假成功牌库')
  assert.ok(readAccountDecks()['原牌库'])
}

async function staleSyncResponsesCannotOverwriteNewerState() {
  localStorage.clear()
  authenticate()
  seedAccountDecks([deck('删除目标')])
  const staleDeleteSync = deferred()
  requestHandler = () => staleDeleteSync.promise
  const deleteStart = requestEntryCount
  const syncingBeforeDelete = decksModule.syncSavedDecksFromAccount()
  await waitForRequest(deleteStart + 1)
  requestHandler = async (_path, init = {}) => {
    assert.equal(init.method, 'DELETE')
    return {}
  }
  await decksModule.deleteDeck('删除目标')
  staleDeleteSync.resolve([deck('删除目标')])
  await syncingBeforeDelete
  assert.equal(readAccountDecks()['删除目标'], undefined, 'DELETE 成功后，较早 GET 的迟到响应不得恢复缓存')

  seedAccountDecks([deck('保存目标', '2026-09-09T00:00:00.000Z')])
  const staleSaveSync = deferred()
  requestHandler = () => staleSaveSync.promise
  const saveStart = requestEntryCount
  const syncingBeforeSave = decksModule.syncSavedDecksFromAccount()
  await waitForRequest(saveStart + 1)
  requestHandler = async (_path, init = {}) => {
    assert.equal(init.method, 'PUT')
    return owned('保存目标', '2026-09-09T03:00:00.000Z', 2)
  }
  await decksModule.saveDeck({ ...readAccountDecks()['保存目标'], updatedAt: '2026-09-09T02:00:00.000Z' })
  staleSaveSync.resolve([deck('保存目标', '2026-09-09T00:00:00.000Z')])
  await syncingBeforeSave
  assert.equal(readAccountDecks()['保存目标'].updatedAt, '2026-09-09T03:00:00.000Z', 'PUT 成功后，较早 GET 不得覆盖确认版本')

  seedAccountDecks([deck('账号甲')], 'account-a')
  seedAccountDecks([deck('账号乙')], 'account-b')
  const oldAccountSync = deferred()
  requestHandler = () => oldAccountSync.promise
  const accountStart = requestEntryCount
  const syncingOldAccount = decksModule.syncSavedDecksFromAccount()
  await waitForRequest(accountStart + 1)
  platformState.account = { id: 'account-b' }
  platformState.token = 'token-b'
  oldAccountSync.resolve([deck('账号甲远端')])
  const visible = await syncingOldAccount
  assert.deepEqual(Object.keys(visible), ['账号乙'], '切换账号后，旧账号 GET 结果不得返回给当前页面')
}

async function guestPresetSeedingCannotCrossAnAccountSwitch() {
  localStorage.clear()
  platformState.account = null
  platformState.token = ''
  seedAccountDecks([deck('账号乙')], 'account-b')
  const presetResponses = [deferred(), deferred()]
  let fetchIndex = 0
  globalThis.fetch = () => presetResponses[fetchIndex++].promise
  const ensuring = decksModule.ensureOfficialPrebuiltDecks()
  for (let turn = 0; fetchIndex < 2 && turn < 20; turn++) await new Promise(resolve => setImmediate(resolve))
  assert.equal(fetchIndex, 2, 'guest preset loading should be in flight')
  platformState.account = { id: 'account-b' }
  platformState.token = 'token-b'
  presetResponses[0].resolve({ ok: true, json: async () => [deck('游客官方预组')] })
  presetResponses[1].resolve({ ok: true, json: async () => [] })
  const visible = await ensuring
  assert.deepEqual(Object.keys(visible), ['账号乙'])
  assert.deepEqual(Object.keys(readAccountDecks('account-b')), ['账号乙'], '游客预组异步结果不得写入刚登录的账号缓存')
}

async function stableIdentityRenameAndSelectionMigration() {
  localStorage.clear()
  authenticate()
  const original = owned('原名')
  seedAccountDecks([original])
  localStorage.setItem('l12-selected-custom-deck:account-a:ranked', original.id)
  requestHandler = async (path, init = {}) => {
    assert.equal(path, '/api/decks/by-id/id-%E5%8E%9F%E5%90%8D')
    assert.equal(init.method, 'PUT')
    assert.equal(JSON.parse(init.body).expectedRevision, 1)
    return owned('新名', '2026-09-09T04:00:00.000Z', 2, original.id)
  }
  await decksModule.saveDeck({ ...original, name: '新名' })
  assert.deepEqual(Object.keys(readAccountDecks()), ['新名'], '原名不得留下第二副牌库')
  assert.equal(readAccountDecks()['新名'].id, original.id)
  assert.equal(localStorage.getItem('l12-selected-custom-deck:account-a:ranked'), original.id)
  assert.equal(decksModule.loadSelectedDeckName('ranked', decksModule.loadSavedDecks()), '新名')

  requestHandler = async () => { throw new Error('旧版本冲突') }
  await assert.rejects(decksModule.saveDeck({ ...readAccountDecks()['新名'], name: '再次改名' }), /旧版本冲突/)
  assert.deepEqual(Object.keys(readAccountDecks()), ['新名'], '冲突不得篡改已确认缓存')

  const copy = { ...readAccountDecks()['新名'], id: undefined, revision: undefined, name: '副本' }
  requestHandler = async (path, init = {}) => {
    assert.equal(path, '/api/decks')
    assert.equal(init.method, 'POST')
    assert.equal(JSON.parse(init.body).id, undefined)
    return owned('副本', undefined, 1, 'id-copy')
  }
  await decksModule.saveDeck(copy)
  assert.equal(readAccountDecks()['新名'].id, original.id)
  assert.equal(readAccountDecks()['副本'].id, 'id-copy')

  localStorage.clear()
  seedAccountDecks([deck('旧名')])
  localStorage.setItem(accountKey(), JSON.stringify({ 旧名: deck('旧名') }))
  localStorage.setItem('l12-selected-custom-deck:account-a:casual', '旧名')
  requestHandler = async () => [owned('旧名')]
  const migrated = await decksModule.syncSavedDecksFromAccount()
  assert.equal(localStorage.getItem('l12-selected-custom-deck:account-a:casual'), '旧名', 'Migration must not perform separate selection-key writes')
  assert.equal(decksModule.loadSelectedDeckName('casual', migrated), '旧名')
  requestHandler = async () => [owned('远端改名', undefined, 2, 'id-旧名')]
  const renamed = await decksModule.syncSavedDecksFromAccount()
  assert.equal(decksModule.loadSelectedDeckName('casual', renamed), '远端改名')
}

function editorAwaitsAtomicMutation() {
  const saveBlock = editorSource.match(/async function onSave\(\)[\s\S]*?\n}\n\nasync function onSaveAs/)
  assert.ok(saveBlock, '编辑器保存入口必须是异步事务')
  assert.match(saveBlock[0], /await saveDeck\(/, '必须等待权威保存结果')
  assert.doesNotMatch(saveBlock[0], /deleteDeck\(/, '改名不得再另存后删除旧牌库')
  assert.match(editorSource, /activeDeckId\.value/, '编辑器必须保留稳定身份')
  assert.match(saveBlock[0], /catch\s*\(/, '保存或改名失败必须进入显式错误提示')

  const deleteBlock = editorSource.match(/async function confirmDelete\(\)[\s\S]*?\n}/)
  assert.ok(deleteBlock, '编辑器删除入口必须是异步事务')
  assert.match(deleteBlock[0], /await deleteDeck\(/)
  assert.match(deleteBlock[0], /catch\s*\(/, '删除失败必须显示错误且不能关闭为成功')
}

function everyUiSaveCallAwaitsConfirmation() {
  const callers = [
    '../src/l12/L12DeckEditor.vue',
    '../src/l12/site/DeckLibraryPage.vue',
    '../src/l12/site/AdminMatchesPanel.vue',
  ]
  for (const relativePath of callers) {
    const source = readFileSync(new URL(relativePath, import.meta.url), 'utf8').replaceAll('\r\n', '\n')
    const calls = source.split('\n').filter(line => line.includes('saveDeck(') && !line.includes('function saveDeck('))
    for (const line of calls) assert.match(line, /await saveDeck\(/, `${relativePath} 存在未等待的牌库保存：${line.trim()}`)
  }
}

function changedDeckComponentsRemainSyntacticallyValid() {
  const callers = [
    '../src/l12/L12DeckEditor.vue',
    '../src/l12/site/DeckLibraryPage.vue',
    '../src/l12/site/AdminMatchesPanel.vue',
  ]
  for (const relativePath of callers) {
    const filename = new URL(relativePath, import.meta.url).pathname
    const source = readFileSync(new URL(relativePath, import.meta.url), 'utf8')
    const parsed = parse(source, { filename })
    assert.deepEqual(parsed.errors, [], `${relativePath} SFC parse errors`)
    compileScript(parsed.descriptor, { id: relativePath })
    const template = compileTemplate({
      source: parsed.descriptor.template.content,
      filename,
      id: relativePath,
      compilerOptions: { expressionPlugins: ['typescript'] },
    })
    assert.deepEqual(template.errors, [], `${relativePath} template compile errors`)
  }
}

async function staleGuestSaveCannotOverwriteOrResurrect() {
  localStorage.clear()
  platformState.account = null
  platformState.token = ''
  const original = await decksModule.saveDeck(deck('双标签游客'))
  const latest = await decksModule.saveDeck({ ...original, name: '标签A的新名' })
  await assert.rejects(decksModule.saveDeck(original), /更新|变化/, '标签B的旧版本必须被拒绝')
  assert.equal(decksModule.loadSavedDecks()['标签A的新名'].revision, latest.revision)
  await decksModule.deleteDeck(latest)
  await assert.rejects(decksModule.saveDeck(original), /更新|变化/, '旧标签不得复活已删除牌库')
  const a = await decksModule.saveDeck(deck('Deck-A'))
  const b = await decksModule.saveDeck(deck('Deck-B'))
  await assert.rejects(decksModule.saveDeck({ ...a, name: 'deck-b' }), /同名/, '改名不得删除另一稳定ID')
  await assert.rejects(decksModule.saveDeck(deck('deck-b')), /更新|同名/, '大小写变体新建不得覆盖原对象')
  await assert.rejects(decksModule.saveDeck({ ...b, revision: undefined }), /更新/, '不得用缺失的版本号更新')
  assert.deepEqual(Object.values(decksModule.loadSavedDecks()).map(value => value.id).sort(), [a.id, b.id].sort())
}

async function guestDeleteAndSaveShareTransaction() {
  localStorage.clear()
  platformState.account = null
  platformState.token = ''
  const original = await decksModule.saveDeck(deck('并发删除'))
  let release
  transactionModel.pauseNextWriteCommit(complete => { release = complete })
    const deleting = decksModule.deleteDeck(original)
    const saving = decksModule.saveDeck(original)
    const rejected = assert.rejects(saving, /变化|更新/)
    while (!release) await new Promise(resolve => setImmediate(resolve))
    assert.equal(Object.keys(decksModule.loadSavedDecks()).length, 1, '事务未提交时删除不得提前显示成功')
    release()
    await deleting
    await rejected
    assert.deepEqual(decksModule.loadSavedDecks(), {})
}

async function guestPresetIdentityMigration() {
  localStorage.clear()
  platformState.account = null
  platformState.token = ''
  globalThis.fetch = async () => ({ ok: true, json: async () => [deck('默认预组')] })
  const first = await decksModule.ensureOfficialPrebuiltDecks()
  assert.ok(first['默认预组'].id)
  assert.equal(first['默认预组'].revision, 1)
  await decksModule.deleteDeck(first['默认预组'])
  assert.deepEqual(await decksModule.ensureOfficialPrebuiltDecks(), {}, '删除过的预组不得重新播种')
  localStorage.setItem('l12-custom-decks-v1', JSON.stringify({ 旧游客牌库: deck('旧游客牌库') }))
  localStorage.setItem('l12-selected-custom-deck', '旧游客牌库')
  for (const scope of decksModule.L12_DECK_SELECTION_SCOPES) localStorage.setItem(`l12-selected-custom-deck:${scope}`, '旧游客牌库')
  const migrated = await decksModule.ensureOfficialPrebuiltDecks()
  assert.ok(migrated['旧游客牌库'].id)
  assert.equal(migrated['旧游客牌库'].revision, 1)
  assert.equal(localStorage.getItem('l12-selected-custom-deck'), '旧游客牌库', 'Guest migration commits interpretation in the cache, never another key')
  for (const scope of decksModule.L12_DECK_SELECTION_SCOPES) {
    assert.equal(decksModule.loadSelectedDeckName(scope, migrated), '旧游客牌库')
    assert.equal(localStorage.getItem(`l12-selected-custom-deck:${scope}`), '旧游客牌库', 'All physical selection keys remain byte-for-byte')
  }
  assert.equal((await decksModule.ensureOfficialPrebuiltDecks())['旧游客牌库'].id, migrated['旧游客牌库'].id)
}

await staleGuestSaveCannotOverwriteOrResurrect()
await guestDeleteAndSaveShareTransaction()
await guestPresetIdentityMigration()
await authenticatedSyncUsesServerAuthority()
authenticatedLoadDoesNotImplicitlyMigrateGuestCache()
await deleteWaitsForServerAndPreservesFailure()
await deleteUsesSelectedIdentityAndRejectsStaleRevision()
await allSelectionScopesRemainIsolatedAfterAtomicDeletion()
await saveWaitsForServerAndPreservesFailure()
await staleSyncResponsesCannotOverwriteNewerState()
await guestPresetSeedingCannotCrossAnAccountSwitch()
await stableIdentityRenameAndSelectionMigration()
editorAwaitsAtomicMutation()
everyUiSaveCallAwaitsConfirmation()
changedDeckComponentsRemainSyntacticallyValid()
async function accountLateMutationCannotCrossIdentity() {
  for (const operation of ['save', 'delete']) {
    localStorage.clear(); authenticate()
    seedAccountDecks([owned('原牌库')])
    const beforeA = localStorage.getItem(accountKey())
    const pending = deferred(); requestHandler = () => pending.promise
    const requestStart = requestEntryCount
    const task = operation === 'save' ? decksModule.saveDeck(deck('迟到保存')) : decksModule.deleteDeck('原牌库')
    const captured = task.then(() => { throw Error('Late mutation unexpectedly succeeded') }, error => error)
    await waitForRequest(requestStart + 1)
    platformState.account = { id: 'account-b' }; platformState.token = 'token-b'
    seedAccountDecks([owned('乙牌库')], 'account-b')
    const beforeB = localStorage.getItem(accountKey('account-b'))
    pending.resolve(operation === 'save' ? owned('迟到保存') : {})
    const error = await captured
    assert.match(error.message, /服务器已确认.*账号已切换/)
    assert.equal(error.serverConfirmed, true)
    assert.equal(decksModule.deckErrorBelongsToCurrentAccount(error), false)
    assert.equal(localStorage.getItem(accountKey()), beforeA)
    assert.equal(localStorage.getItem(accountKey('account-b')), beforeB)
  }
}
async function confirmedSaveQuotaPreservesOriginalAndDraft() {
  localStorage.clear(); authenticate(); seedAccountDecks([owned('原牌库')])
  localStorage.setItem('l12-selected-custom-deck:account-a:ranked', 'id-原牌库')
  localStorage.setItem('l12:deck-editor-draft:v1:account%3Aaccount-a', '本机独有草稿')
  const before = localStorage.getItem(accountKey())
  localStorage.rejectWrite = key => key === accountKey()
  let requests = 0
  requestHandler = async () => { requests++; return owned('云端已保存') }
  try {
    await assert.rejects(decksModule.saveDeck(deck('云端已保存')), error => {
      assert.equal(error.serverConfirmed, true)
      assert.match(error.message, /服务器已确认.*缓存写入失败.*Quota/)
      return true
    })
  } finally { localStorage.rejectWrite = null }
  assert.equal(requests, 1, 'Local failure must not automatically repeat POST')
  assert.equal(localStorage.getItem(accountKey()), before)
  assert.equal(localStorage.getItem('l12-selected-custom-deck:account-a:ranked'), 'id-原牌库')
  assert.equal(localStorage.getItem('l12:deck-editor-draft:v1:account%3Aaccount-a'), '本机独有草稿')
}
async function lateSameAccountAckCannotResurrectOrDowngrade() {
  localStorage.clear(); authenticate(); seedAccountDecks([owned('同ID')])
  const original = readAccountDecks()['同ID']
  const pending = deferred()
  requestHandler = (_path, init) => init.method === 'PUT' ? pending.promise : Promise.resolve({})
  const requestStart = requestEntryCount
  const saving = decksModule.saveDeck(original)
  const captured = saving.then(() => { throw Error('Old save unexpectedly won') }, error => error)
  await waitForRequest(requestStart + 1)
  await decksModule.deleteDeck(original)
  const afterDelete = localStorage.getItem(accountKey())
  pending.resolve(owned('同ID', undefined, 2, original.id))
  assert.match((await captured).message, /服务器已确认.*迟到/)
  assert.equal(localStorage.getItem(accountKey()), afterDelete)
  assert.deepEqual(readAccountDecks(), {})

  seedAccountDecks([owned('同ID', undefined, 4, original.id)])
  const before = localStorage.getItem(accountKey())
  requestHandler = async () => owned('同ID', undefined, 3, original.id)
  await assert.rejects(decksModule.saveDeck(readAccountDecks()['同ID']), /低修订/)
  assert.equal(localStorage.getItem(accountKey()), before)
}
async function cacheUnavailableCannotSeedSaveOrDelete() {
  localStorage.clear(); platformState.account = null; platformState.token = ''
  const raw = JSON.stringify({ good: deck('good'), bad: { ...deck('bad'), futureField: true } })
  localStorage.setItem('l12-custom-decks-v1', raw)
  const snapshot = decksModule.loadSavedDecksState()
  assert.equal(snapshot.status, 'unavailable'); assert.equal(snapshot.decks, null)
  assert.throws(() => decksModule.loadSavedDecks(), /缓存/)
  let requests = 0; requestHandler = async () => { requests++; throw Error('Unexpected API') }
  const fetch = globalThis.fetch; globalThis.fetch = async () => { requests++; throw Error('Unexpected fetch') }
  try {
    await assert.rejects(decksModule.ensureOfficialPrebuiltDecks(), /缓存/)
    await assert.rejects(decksModule.saveDeck(deck('新牌库')), /缓存/)
    await assert.rejects(decksModule.deleteDeck('good'), /缓存/)
  } finally { globalThis.fetch = fetch }
  assert.equal(requests, 0); assert.equal(localStorage.getItem('l12-custom-decks-v1'), raw)
}
async function exactMetadataAndMigrationQuota() {
  localStorage.clear(); platformState.account = null; platformState.token = ''
  const full = { ...owned(' 无损元数据 ', undefined, 4), masterId: ' s01-01M1 ',
    cardIds: ['B', 'A', 'B'], moraleIds: [' r ', 'R'], specialIds: ['✨', ''], benchIds: ['B', 'A', 'B'],
    publicationId: null, publicationVersion: null, alternateArtSelections: { A: ' art ' }, alternateArtCopies: { A: ['', 'art', ''] } }
  const raw = JSON.stringify({ [full.name]: full })
  localStorage.setItem('l12-custom-decks-v1', raw)
  localStorage.setItem('l12-selected-custom-deck:friendly', full.name)
  localStorage.rejectWrite = key => key === 'l12-custom-decks-v1'
  try { await assert.rejects(decksModule.ensureOfficialPrebuiltDecks(), /写入失败/) }
  finally { localStorage.rejectWrite = null }
  assert.equal(localStorage.getItem('l12-custom-decks-v1'), raw)
  assert.equal(localStorage.getItem('l12-selected-custom-deck:friendly'), full.name)
  const migrated = await decksModule.ensureOfficialPrebuiltDecks()
  assert.deepEqual(migrated[full.name], full)
  assert.equal(decksModule.loadSelectedDeckName('friendly', migrated), full.name)
  assert.equal(localStorage.getItem('l12-selected-custom-deck:friendly'), full.name)
  const persisted = localStorage.getItem('l12-custom-decks-v1')
  await decksModule.ensureOfficialPrebuiltDecks()
  assert.equal(localStorage.getItem('l12-custom-decks-v1'), persisted, 'One-time migration does not write again')
}
async function specialDictionaryNamesStayData() {
  localStorage.clear(); platformState.account = null; platformState.token = ''
  const saved = await decksModule.saveDeck(deck('__proto__'))
  assert.equal(Object.getPrototypeOf(decksModule.loadSavedDecks()), Object.prototype)
  assert.equal(Object.hasOwn(decksModule.loadSavedDecks(), '__proto__'), true)
  assert.equal(decksModule.loadSavedDecks()['__proto__'].id, saved.id)
}
async function unavailableReadConsumersRemainVisible() {
  for (const relative of ['../src/l12/site/BattleHubPage.vue']) {
    const notice = { notice: '' }
    const run = actualHandler(relative, 'visibleDecks', {
      loadSavedDecksState: () => ({ status: 'unavailable', decks: null, error: Error('本机牌库不可用') }), l12State: notice,
    })
    const result = run()
    assert.deepEqual(result, {}); assert.equal(notice.notice, '本机牌库不可用', 'Unavailable UI collection has an explicit visible error')
  }
  for (const component of ['OfficialHomePage', 'BattleResumeActions']) {
    const source = readFileSync(new URL(`../src/l12/site/${component}.vue`, import.meta.url), 'utf8')
    assert.ok(!source.includes('loadSavedDecksState') && !source.includes('loadPrivateDeckSummaryPage')
      && !source.includes('refreshRecent'), component + ' must not restore private deck shortcuts')
  }
}

await accountLateMutationCannotCrossIdentity()
await confirmedSaveQuotaPreservesOriginalAndDraft()
await lateSameAccountAckCannotResurrectOrDowngrade()
await cacheUnavailableCannotSeedSaveOrDelete()
await exactMetadataAndMigrationQuota()
await specialDictionaryNamesStayData()
await unavailableReadConsumersRemainVisible()
function actualScript(relative) {
  const text = parse(readFileSync(new URL(relative, import.meta.url), 'utf8')).descriptor.scriptSetup.content
  return ts.createSourceFile(relative, text, ts.ScriptTarget.ES2022, true, ts.ScriptKind.TS)
}
function actualHandler(relative, name, environment) {
  const script = actualScript(relative)
  const declaration = script.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === name)
  assert.ok(declaration, `Production handler ${name} exists`)
  const code = ts.transpileModule(declaration.getText(script), { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  return new Function(...Object.keys(environment), code + '; return ' + name)(...Object.values(environment))
}
async function queuedPublicCopyUsesOriginalAuthenticationGeneration() {
  for (const change of ['account', 'token', 'aba', 'unchanged']) {
    localStorage.clear(); authenticate(); seedAccountDecks([owned('原始牌库')])
    const beforeA = localStorage.getItem(accountKey())
    const gate = deferred(); let callback, posts = 0, copies = 0, actionActive = false
    const entry = { value: { id: 'public-qa', publicCode: '23456789ABCD', source: 'public', readToken: 'a'.repeat(64), canEdit: false, deck: deck('公开复制') } }
    const originalBody = entry.value.deck
    const notice = { value: '' }
    requestHandler = async () => { posts++; return owned('公开复制') }
    const captureCounterContext = actualHandler('../src/l12/site/PublicDeckDetailPage.vue', 'captureCounterContext', {
      capturePublicDeckCounterGuard: publicDeckCounters.capturePublicDeckCounterGuard,
      captureDeckAccountGuard: decksModule.captureDeckAccountGuard,
      counterDocumentEpoch: 0, route: { fullPath: '/decks/23456789ABCD' }, entry,
      actionPending: () => actionActive,
    })
    const handler = actualHandler('../src/l12/site/PublicDeckDetailPage.vue', 'copyToMine', {
      entry, notice, platformState,
      captureDeckAccountGuard: decksModule.captureDeckAccountGuard,
      captureCounterContext,
      isOfficialPublicDeckCounterTarget: publicDeckCounters.isOfficialPublicDeckCounterTarget,
      mergePublicDeckCounters: publicDeckCounters.mergePublicDeckCounters,
      publicDeckActionKey: () => 'public-qa-action',
      runAction: (_key, work) => { actionActive = true; callback = work; return gate.promise },
      uniqueName: value => value, saveDeck: decksModule.saveDeck,
      publicDeckApi: { counter: async (reference, kind) => {
        assert.equal(reference, entry.value.publicCode); assert.equal(kind, 'copy'); copies++
        return { id: entry.value.id, publicCode: entry.value.publicCode, views: 0, likes: 0,
          copies, viewerLiked: false, canEdit: false }
      } },
      publicDeckReference: actualHandler('../src/l12/site/PublicDeckDetailPage.vue', 'publicDeckReference', {}),
      deckErrorBelongsToCurrentAccount: decksModule.deckErrorBelongsToCurrentAccount,
    })
    const running = handler()
    assert.equal(typeof callback, 'function')
    if (change === 'account' || change === 'aba') { platformState.account = { id: 'account-b' }; platformState.token = 'token-b' }
    if (change === 'token') platformState.token = 'renewed-a'
    if (change === 'aba') { platformState.account = { id: 'account-a' }; platformState.token = 'token-a' }
    await callback(); actionActive = false; gate.resolve(); await running
    assert.strictEqual(entry.value.deck, originalBody, 'Counter completion preserves the current body reference')
    if (change === 'unchanged') {
      assert.equal(posts, 1); assert.equal(copies, 1); assert.match(notice.value, /已复制/)
    } else {
      assert.equal(posts, 0, 'Queued copy must not issue POST for a successor authentication generation')
      assert.equal(copies, 0); assert.equal(notice.value, '')
      assert.equal(localStorage.getItem(accountKey()), beforeA)
    }
  }
}
async function authenticationABARejectsRealLateSaveAndDelete() {
  for (const action of ['save', 'delete']) {
    localStorage.clear(); authenticate(); seedAccountDecks([owned('ABA原文')])
    const before = localStorage.getItem(accountKey()), pending = deferred()
    requestHandler = () => pending.promise
    const requestStart = requestEntryCount
    const operation = action === 'save' ? decksModule.saveDeck(deck('ABA迟到')) : decksModule.deleteDeck('ABA原文')
    const caught = operation.then(() => { throw Error('Authentication ABA was accepted') }, error => error)
    await waitForRequest(requestStart + 1)
    platformState.account = { id: 'account-b' }; platformState.token = 'token-b'
    platformState.account = { id: 'account-a' }; platformState.token = 'token-a'
    pending.resolve(action === 'save' ? owned('ABA迟到') : {})
    const error = await caught
    assert.match(error.message, /服务器已确认.*账号已切换/)
    assert.equal(decksModule.deckErrorBelongsToCurrentAccount(error), false)
    assert.equal(localStorage.getItem(accountKey()), before)
  }
}
function confirmedEditorCatchUsesAccurateStage() {
  const script = actualScript('../src/l12/L12DeckEditor.vue')
  for (const name of ['onSave', 'onSaveAs', 'confirmDelete']) {
    const method = script.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === name)
    const attempt = method.body.statements.find(ts.isTryStatement)
    const body = ts.transpileModule(attempt.catchClause.block.getText(script), { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
    const run = new Function('error', 'context', 'notice', 'isCurrentEditorContext', 'deckErrorBelongsToCurrentAccount', 'mutationError', 'deck', body)
    const confirmed = Object.assign(Error('服务器已确认本次操作；本机缓存未更新'), { serverConfirmed: true })
    const notice = { value: '' }
    run(confirmed, {}, notice, () => true, () => true, error => error.message, { name: '具名牌库' })
    assert.equal(notice.value, confirmed.message, 'A confirmed cloud operation is not described as a failed save/delete')
    run(Error('模拟未确认失败'), {}, notice, () => true, () => true, error => error.message, { name: '具名牌库' })
    assert.match(notice.value, /失败.*模拟未确认失败/, 'Unconfirmed failure keeps the existing failure presentation')
    notice.value = '新身份提示'
    run(confirmed, {}, notice, () => true, () => false, error => error.message, { name: '具名牌库' })
    assert.equal(notice.value, '新身份提示')
  }
}
async function unavailablePrivateCacheDoesNotBlockPublicLibrary() {
  localStorage.clear(); platformState.account = null; platformState.token = ''
  const raw = JSON.stringify({ bad: { ...deck('bad'), unsupported: true } })
  localStorage.setItem('l12-custom-decks-v1', raw)
  let posts = 0; requestHandler = async () => { posts++; throw Error('Must not issue a private API operation') }
  const script = actualScript('../src/l12/site/DeckLibraryPage.vue')
  const mounted = script.statements.find(item => ts.isExpressionStatement(item) && ts.isCallExpression(item.expression)
    && item.expression.expression.getText(script) === 'onMounted')
  const callback = mounted.expression.arguments[0]
  const notify = script.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === 'notify')
  const code = ts.transpileModule(notify.getText(script) + '\nconst initialize = ' + callback.getText(script), { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  const catalog = { value: [] }, saved = { value: [] }, published = { value: [] }, notice = { value: '' }, arts = { value: [] }, policy = { value: null }
  // Only the public-init fixture changes: execute the real paged loader and
  // validator. Keep the original corrupt cache, zero private requests, retained
  // bytes and independent public rendering assertions below.
  const summaryItem = (id, source) => ({ id, source, name: '公开摘要', masterId: 'M', masterName: '主宰', faction: 'fate', author: '作者',
    publicCode: source === 'public' ? 'CODE12' : null, publicationVersion: null, createdAt: null, updatedAt: null,
    counts: { main: 0, uncountedMain: 0, morale: 0, special: 0, bench: 0 }, legal: true, legalityReason: null,
    environment: { status: 'known', value: '2.5', reason: null }, views: 0, likes: 0, copies: 0,
    viewerLiked: false, canEdit: false, readToken: source === 'public' ? 'a'.repeat(64) : null })
  const summaryPage = { value: null }, facetPage = { value: null }, hotSummaries = { value: [] },
    publicLoadState = { value: 'idle' }, publicLoadError = { value: '' }, plazaPage = { value: 1 }
  const loaderEnvironment = { libraryMounted: true, libraryDisposed: false,
    summaryQuery: () => ({ source: 'all', page: 1, pageSize: 30, sort: 'trend' }),
    summaryGate: publicDeckSummaries.createSummaryRequestGate(() => 'same-public-init-context'),
    publicLoadState, publicLoadError, published, summaryPage, facetPage, hotSummaries, plazaPage, PAGE_SIZE: 30,
    validateSummaryPage: publicDeckSummaries.validateSummaryPage,
    deckLibraryApi: { summaries: async query => ({
      items: [summaryItem('official:' + 'b'.repeat(64), 'official'), summaryItem('public-card', 'public')],
      total: 2, page: query.page, pageSize: query.pageSize, generation: 'a'.repeat(64), catalogVersion: 'catalog', policyVersion: 1,
      sourceAvailability: { public: 'available', official: 'available' },
      facets: { sources: [{ value: 'public', count: 1 }, { value: 'official', count: 1 }], masters: [{ value: 'M', count: 2 }],
        factions: [{ value: 'fate', count: 2 }], environments: [{ value: '2.5', count: 2 }], cards: [], legal: 2, illegal: 0 },
    }) } }
  const loaderNode = script.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === 'loadSummarySources')
  assert.ok(loaderNode, 'The real paged public loader must exist')
  const loaderCode = ts.transpileModule(loaderNode.getText(script), { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  const loadSummarySources = new Function(...Object.keys(loaderEnvironment), loaderCode + '; return loadSummarySources')(...Object.values(loaderEnvironment))
  const publicWork = []
  const environment = {
    restoreFiltersFromRoute: () => {}, libraryContext: () => ({}), libraryContextCurrent: () => true,
    window: { addEventListener() {} }, initializeDeckCache: decksModule.initializeDeckCache,
    libraryMounted: false, libraryDisposed: false, loadSummarySources: () => { const task = loadSummarySources(); publicWork.push(task); return task }, loadOwnReferences: () => {},
    catalog, saved, published, notice, noticeKind: { value: 'info' }, ownedAlternateArts: arts, operationsPolicy: policy, platformState,
    privateLoadState: { value: 'loading' },
    loadDeckCatalog: async () => ['PUBLIC-CATALOG'], ensureOfficialPrebuiltDecks: decksModule.ensureOfficialPrebuiltDecks,
    alternateArtApi: { mine: async () => [] },
    loadOfficialPresetDecks: async () => [deck('公开预组')],
    publicDeckApi: { list: async () => [{ id: 'public-card', deck: deck('公开牌库') }] },
    getEffectiveOperationsPolicy: async () => ({ defaultPresetDeckIds: [] }),
    acceptInitialPolicy: value => { policy.value = value },
    deckErrorBelongsToCurrentAccount: decksModule.deckErrorBelongsToCurrentAccount,
    loadSavedDecksState: decksModule.loadSavedDecksState,
    // 2026-11-26 起首次快照前先等本机牌库就绪：这层夹具用真实实现即可（未初始化时会自行失败）。
    whenDeckCacheReady: decksModule.whenDeckCacheReady,
    loadMineDirectory: async () => {},
    nextTick: async () => {}, sessionStorage: { getItem: () => null }, route: { fullPath: '/decks' },
  }
  const applyCache = script.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === 'applyLibraryCacheSnapshot')
  assert.ok(applyCache)
  const initialize = new Function(...Object.keys(environment), applyCache.getText(script) + ';' + code + '; return initialize')(...Object.values(environment))
  await initialize()
  await Promise.all(publicWork)
  assert.deepEqual(catalog.value, ['PUBLIC-CATALOG'])
  assert.equal(published.value.length, 2); assert.equal(published.value[1].id, 'public-card')
  assert.equal(publicLoadState.value, 'available'); assert.equal(publicLoadError.value, '')
  assert.match(notice.value, /缓存/); assert.deepEqual(saved.value, {})
  assert.equal(decksModule.loadSavedDecksState().status, 'unavailable')
  assert.equal(localStorage.getItem('l12-custom-decks-v1'), raw); assert.equal(posts, 0)
}

// An older server can confirm the deck but silently discard an unknown optional field.
// The caller must retain its working selection and receive a confirmed-stage warning.
{
  localStorage.clear(); authenticate(); const original = { ...owned('旧服务器'), cardIds: ['A', 'B', 'C'] }
  seedAccountDecks([original]); const before = localStorage.getItem(accountKey())
  requestHandler = async () => ({ ...original, revision: 2 })
  await assert.rejects(decksModule.saveDeck({ ...original, representativeCardIds: ['B', 'A'] }), error => {
    assert.equal(error.serverConfirmed, true)
    assert.match(error.message, /服务器已确认.*服务器未确认代表卡/)
    return true
  })
  assert.equal(localStorage.getItem(accountKey()), before, 'Unconfirmed representatives must not enter cache')
}
await queuedPublicCopyUsesOriginalAuthenticationGeneration()
await authenticationABARejectsRealLateSaveAndDelete()
confirmedEditorCatchUsesAccurateStage()
await unavailablePrivateCacheDoesNotBlockPublicLibrary()
// Execute the real mount callback: the two bounded public reads finish before
// the existing three-source private/catalog/art batch. A superseded mount must
// not launch that second batch for a successor actor or a disposed document.
{
  const script = actualScript('../src/l12/site/DeckLibraryPage.vue')
  const mounted = script.statements.find(item => ts.isExpressionStatement(item) && ts.isCallExpression(item.expression)
    && item.expression.expression.getText(script) === 'onMounted')
  const notify = script.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === 'notify')
  const body = ts.transpileModule(notify.getText(script) + '\nconst initialize = ' + mounted.expression.arguments[0].getText(script),
    { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  for (const scenario of ['same-context', 'actor-changed', 'disposed']) {
    const publicRead = deferred(), snapshot = { value: [] }, notice = { value: '' }
    const cacheReady = deferred()
    let contextCurrent = true, privateStarts = 0, summaryStarts = 0
    const environment = {
      restoreFiltersFromRoute: () => {}, libraryMounted: false,
      window: { addEventListener() {} }, initializeDeckCache: async () => {}, whenDeckCacheReady: () => cacheReady.promise,
      libraryContext: () => ({}), libraryContextCurrent: () => contextCurrent,
      loadSummarySources: () => { summaryStarts++; return publicRead.promise }, loadOwnReferences: () => {},
      loadDeckCatalog: async () => { privateStarts++; return [] },
      ensureOfficialPrebuiltDecks: async () => { privateStarts++; return {} },
      loadMineDirectory: async () => { privateStarts++ },
      loadSavedDecksState: () => ({ status: 'available', decks: {} }),
      privateLoadState: { value: 'loading' },
      alternateArtApi: { mine: async () => { privateStarts++; return [] } },
      catalog: snapshot, saved: { value: {} }, ownedAlternateArts: snapshot, operationsPolicy: snapshot, notice, noticeKind: { value: 'info' },
      platformState: { account: { id: 'synthetic-owner' } }, deckErrorBelongsToCurrentAccount: () => true,
      getEffectiveOperationsPolicy: async () => null, nextTick: async () => {},
      acceptInitialPolicy: value => { snapshot.value = value },
      sessionStorage: { getItem: () => null }, route: { fullPath: '/decks' },
    }
    const applyCache = script.statements.find(item => ts.isFunctionDeclaration(item) && item.name?.text === 'applyLibraryCacheSnapshot')
    assert.ok(applyCache)
    const runtime = new Function(...Object.keys(environment), 'let libraryDisposed=false;' + applyCache.getText(script) + ';' + body
      + ';return {initialize,dispose(){libraryDisposed=true;}}')(...Object.values(environment))
    const running = runtime.initialize()
    await Promise.resolve()
    assert.equal(summaryStarts, 1, 'Public directory starts before local cache is ready')
    cacheReady.resolve(true)
    await Promise.resolve(); await Promise.resolve()
    assert.equal(privateStarts, 0, 'No private/catalog/art batch starts while public directory reads are pending')
    if (scenario === 'actor-changed') contextCurrent = false
    if (scenario === 'disposed') runtime.dispose()
    publicRead.resolve(); await running
    assert.equal(privateStarts, scenario === 'same-context' ? 3 : 0)
    assert.equal(notice.value, '')
  }
}
// An account switch can supersede the initial mount before the static catalog
// started. Its replacement batch still needs cards, without stale account data.
{
  const script = actualScript('../src/l12/site/DeckLibraryPage.vue')
  const watcher = script.statements.find(node => ts.isExpressionStatement(node) && ts.isCallExpression(node.expression)
    && node.expression.expression.getText(script) === 'watch'
    && node.expression.arguments[0]?.getText(script).includes('platformState.account?.id, platformState.token'))
  const code = ts.transpileModule('const switchAccount = ' + watcher.expression.arguments[1].getText(script),
    { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
  for (const stale of [false, true]) {
    let current = true, catalogStarts = 0, snapshots = 0
    const catalog = { value: [] }, arts = { value: [] }, pending = deferred()
    const variables = ['privateSummaryPage', 'privateLoadState', 'privateLoadError', 'deletingMine', 'publishName',
      'showPublish', 'ownReferences', 'referenceState', 'referenceError', 'noticeKind', 'saved']
    const env = {
      ...Object.fromEntries(variables.map(key => [key, { value: null }])),
      notice: { value: 'previous account notice' },
      libraryAccountEpoch: 0, privateDirectorySequence: 0, privateDirectoryRequests: new Map(),
      mineBodyReadSequence: 0, publishRequestSequence: 0, pendingPublicDeckPublish: null,
      libraryMounted: true, libraryDisposed: false, platformState: { account: { id: 'synthetic' } },
      whenDeckCacheReady: async () => true, libraryContext: () => ({}), libraryContextCurrent: () => current,
      applyLibraryCacheSnapshot: () => { snapshots++ }, initializeDeckCache: async () => {}, closeImagePreview: () => {},
      loadSummarySources: async () => {}, loadMineDirectory: async () => {}, loadOwnReferences: async () => {},
      ownedAlternateArts: arts, alternateArtApi: { mine: async () => ['synthetic-art'] }, catalog,
      loadDeckCatalog: async () => { catalogStarts++; return pending.promise },
      deckErrorBelongsToCurrentAccount: () => true,
    }
    const switchAccount = new Function(...Object.keys(env), code + ';return switchAccount')(...Object.values(env))
    const running = switchAccount()
    await new Promise(resolve => setImmediate(resolve))
    assert.equal(snapshots, 2); assert.equal(catalogStarts, 1)
    current = !stale
    pending.resolve(['synthetic-card'])
    await running
    assert.deepEqual(catalog.value, stale ? [] : ['synthetic-card'])
    assert.deepEqual(arts.value, stale ? [] : ['synthetic-art'])
    assert.equal(env.notice.value, '', 'switch clears old notices and late responses cannot restore them')
  }
}
console.log('Deck authority/migration/Quota/unavailable, real queued public copies, authentication ABA, editor stage and public-init isolation passed')
// Run the new protocol in its own JS realm: the historical scenario fixture's
// logical-record seeding must not replace the independent legacy source ports.
const transactional = spawnSync(process.execPath, [fileURLToPath(new URL('./test-deck-transactional-consumers.mjs', import.meta.url))], {
  encoding: 'utf8', env: process.env,
})
if (transactional.stdout) process.stdout.write(transactional.stdout)
if (transactional.stderr) process.stderr.write(transactional.stderr)
assert.equal(transactional.status, 0, 'Independent production IDB/legacy-source/draft regressions must pass in the normal deck gate')
