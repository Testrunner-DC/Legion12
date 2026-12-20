import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { createRequire } from 'node:module'
import path from 'node:path'
import { createServer } from 'vite'

const root = path.resolve(import.meta.dirname, '..')
const cacheDir = process.env.L12_VITE_CACHE_DIR
const profile = process.env.L12_BROWSER_PROFILE
assert.ok(cacheDir && profile && process.env.TEMP)
execFileSync(process.env.L12_PWSH || 'pwsh.exe', ['-NoProfile', '-Command',
  '. $env:L12_STORAGE_GUARD; @($env:L12_VITE_CACHE_DIR,$env:L12_BROWSER_PROFILE,$env:TEMP) | ForEach-Object { Assert-L12GeneratedPath -Path $_ -Purpose "Single card browser QA" }'],
{ env: { ...process.env, L12_STORAGE_GUARD: path.resolve(root, '../ops/windows/L12GeneratedStorage.ps1') } })
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT ||
  'C:/Users/neptu/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright')
const entry = `import {createApp, h, reactive} from 'vue'
import '/src/style.css'
import '/src/l12/site/uiSystem.css'
import Field from '/src/l12/CardChoiceField.vue'
import Sheet from '/src/l12/site/MobileFilterSheet.vue'
import Study from '/src/l12/site/AdminMasterStudy.vue'
import Rules from '/src/l12/site/ConstructionRuleEditor.vue'
import Obs from '/src/l12/site/AdminDisasterObservation.vue'
import Saved from '/src/l12/SavedDeckSelector.vue'
import Gm from '/src/l12/game/GmPanel.vue'
const card=(id,nameZh,cardType='master')=>({id,number:id,cardType,nameZh,cost:2,faction:'fate',effect:'合成效果'})
const cards=[card('A','甲'),card('B','乙'),card('S01-02M2','例外'),card('D','候选','destruction'),card('H','隐私哨兵','destruction')]
const inst=(instanceId,hidden=false)=>({instanceId,cardId:'L',name:hidden?'暗牌哨兵':'同名军团',cardType:'legion',troops:4000,hidden})
const player=field=>({field:[field,[null,null,null]],hand:[],master:{hp:10}})
const state=window.model=reactive({page:'study',sheet:false,chosen:'all',rules:[],calls:[],commands:[],hidden:true,referee:false,
  game:{you:0,disasterValue:0,players:[player([inst('u1'),inst('u2'),inst('u3',true)]),player([inst('v1'),inst('v2',true),null])]}})
const field=()=>h(Field,{label:'主宰',cards,masterOnly:true,placeholder:'全部主宰',emptyValue:'all',modelValue:state.chosen,'onUpdate:modelValue':id=>state.chosen=id})
const screens={
  study:()=>h(Study,{cards,minimum:30,scope:{masterId:'A'}}),
  sheet:()=>h(Sheet,{alwaysVisible:true,modelValue:state.sheet,'onUpdate:modelValue':v=>state.sheet=v},{default:field}),
  rules:()=>h(Rules,{cards,modelValue:state.rules,'onUpdate:modelValue':v=>state.rules=v}),
  disaster:()=>h(Obs,{cards,masterId:'A',minimum:30,data:{selectedMasterId:'A',coverage:{usableSamples:3},
    privatePickGroupsHidden:state.hidden,items:[{cardId:'D',action:'ban',step:1},{cardId:'H',action:'pick',step:2}]}}),
  saved:()=>h(Saved,{catalog:cards,open:true,mode:'ranked'}),
  gm:()=>h(Gm,{game:state.game,refereeMode:state.referee}),
  archive:()=>h(Field,{cards,label:'卡牌',placeholder:'全部',allowArchiveId:true,modelValue:state.chosen,'onUpdate:modelValue':id=>state.chosen=id}),
}
createApp({render:()=>screens[state.page]()} ).mount('#app')`
const fixture = `
export const analyticsDateBoundary=v=>v, authState={verified:true}
export const platformState={token:'local',account:{id:'test'}}
export const adminApi={masterProjection:(_,q)=>{window.model.calls.push(q);return new Promise(()=>{})}}
export const l12State={rankedClock:{paused:false}}, gmAction=c=>window.model.commands.push(c),refereeGmAction=gmAction
export const platformRequest=()=>{throw Error('unexpected request')}
export const loadDeckCatalog=()=>{throw Error('unexpected catalogue')}
export const filterableCardCost=c=>c.cost, displayCardNumber=c=>c.number
export const deckCountSummary=()=>({}),validateDeck=()=>''
export async function loadPrivateDeckSummaryPage(q){
  window.model.calls.push(q)
  return {items:[],page:q.page,total:60,facets:{masters:[{masterId:'B',count:7},{masterId:'OLD',count:2}]}}
}
export default {render:()=>null}
`
const server = await createServer({ root, configLoader: 'runner', cacheDir, server: { host: '127.0.0.1', port: 0 }, plugins: [{
  name: 'single-card-local', enforce: 'pre',
  resolveId(id) {
    if (id === '/__picker__.js') return id
    if (/(?:^|\/)(?:net|platform|decks)(?:\.ts)?$|\/(?:CardImage|DeckCover)\.vue$/.test(id)) return '\0picker-fixture'
  },
  load(id) { if (id === '/__picker__.js') return entry; if (id === '\0picker-fixture') return fixture },
  configureServer(v) {
    v.middlewares.use((req, res, next) => {
      if (req.url !== '/__picker__') return next()
      res.setHeader('Content-Type','text/html; charset=utf-8')
      res.end('<meta name="viewport" content="width=device-width"><div id="app"></div><script type="module" src="/__picker__.js"></script>')
    })
  },
}] })
let context
try {
  await server.listen()
  context = await chromium.launchPersistentContext(profile, { channel: 'msedge', headless: true, hasTouch: true,
    viewport: { width: 1366, height: 860 }, args: ['--disable-background-networking','--no-first-run'] })
  const page = await context.newPage()
  page.setDefaultTimeout(6000)
  const errors = []
  page.on('pageerror', e => { errors.push(e.message); console.error(e.message) })
  page.on('console', m => { if (m.type() === 'error') console.error(m.text().slice(0,300)) })
  await page.route('**/*', r => new URL(r.request().url()).hostname === '127.0.0.1' ? r.continue() : r.abort())
  await page.goto('http://127.0.0.1:' + server.httpServer.address().port + '/__picker__')
  const button = name => page.getByRole('button', { name, exact: true })
  const show = screen => page.evaluate(s => { window.model.page=s }, screen)
  const dialog = page.locator('.single-card-picker')
  const cards = dialog.locator('.single-card-result-card')
  const ids = () => cards.evaluateAll(nodes => nodes.map(n => n.dataset.choiceId).sort())
  const pick = async id => {
    await dialog.locator('[data-choice-id="' + id + '"] .single-card-actions').getByText('选择',{exact:true}).click()
    await dialog.waitFor({state:'hidden'})
  }
  const open = async name => { await button(name).click(); await dialog.waitFor() }
  const escape = () => page.keyboard.press('Escape')
  const focus = target => target.evaluate(el => el === document.activeElement)
  await button('组合与节奏').click()
  await open('选择卡牌 A')
  await dialog.getByRole('searchbox').fill('甲')
  assert.deepEqual(await ids(), ['A'])
  await pick('A')
  assert.ok(await focus(button('选择卡牌 A')))
  await open('选择卡牌 B')
  assert.ok(!(await ids()).includes('A'))
  await pick('B')
  assert.equal(await page.evaluate(() => window.model.calls.length), 0)
  await button('比较携带组合').click()
  const pair=await page.evaluate(() => window.model.calls[0])
  assert.deepEqual([pair.focusCard,pair.companion],['A','B'])
  console.log('PASS distinct pair and explicit query')
  await show('disaster')
  await open('选择天灾')
  assert.deepEqual(await ids(),['D'])
  await escape()
  await page.evaluate(() => { window.model.hidden=false })
  await open('选择天灾')
  await pick('H')
  await open('选择天灾')
  await dialog.locator('[data-choice-id="H"] .single-card-image').click()
  await page.locator('.catalog-detail-dialog').waitFor()
  await page.evaluate(() => { window.model.hidden=true })
  await dialog.waitFor({state:'hidden'})
  await page.locator('.catalog-detail-dialog').waitFor({state:'hidden'})
  assert.ok(!(await page.locator('body').innerText()).includes('隐私哨兵'))
  await open('选择天灾')
  assert.deepEqual(await ids(),['D'])
  await escape()
  console.log('PASS disaster visibility and permission loss')
  await show('rules')
  await page.locator('.single-card-trigger').click()
  await pick('A')
  await button('指定主宰').click()
  const boxes = page.locator('.master-grid input')
  assert.equal(await boxes.count(), 2)
  await boxes.first().check()
  await page.getByLabel('筛选主宰').fill('乙')
  assert.equal(await boxes.count(), 1)
  await boxes.first().check()
  assert.equal(await page.evaluate(() => window.model.rules.length),0)
  await page.locator('.rule-fields select').selectOption('2')
  await button('添加 / 更新规则').click()
  assert.deepEqual(await page.evaluate(() => window.model.rules.map(r => r.masterId)), ['A','B'])
  assert.equal(await page.locator('[data-limit="2"] [data-rule-master]').count(), 2)
  await page.locator('.single-card-trigger').click()
  await pick('A')
  await button('例外主宰（0）选择').click()
  await page.setViewportSize({width:320,height:730})
  await boxes.first().check()
  await boxes.last().check()
  assert.ok(await page.locator('.rule-editor').evaluate(node => node.scrollWidth <= node.clientWidth + 1))
  await page.setViewportSize({width:1366,height:860})
  await boxes.last().uncheck()
  await page.locator('.rule-fields select').selectOption('0')
  await button('添加 / 更新规则').click()
  assert.deepEqual(await page.evaluate(() => window.model.rules.at(-1).excludedMasterIds), ['A'])
  assert.match(await page.locator('.exceptions').innerText(), /甲（按专属规则）/)
  const a = page.locator('[data-rule-master="A"]')
  await a.getByText('编辑', { exact: true }).click()
  await page.locator('.rule-fields select').selectOption('1')
  await button('更新此项规则').click()
  assert.deepEqual(await page.evaluate(() => window.model.rules.map(r => r.maxCopies)),[1,2,0])
  await a.getByText('删除此项规则').click()
  assert.deepEqual(await page.evaluate(() => window.model.rules.map(r => r.maxCopies)),[2,0])
  assert.doesNotMatch(await page.locator('.exceptions').innerText(), /按专属规则/)
  console.log('PASS multi-master rule grouping, exceptions, per-master edit and removal')
  await show('archive')
  await open('选择卡牌')
  await dialog.getByRole('searchbox').fill('OLD-9')
  await button('使用历史编号').click()
  assert.equal(await page.evaluate(() => window.model.chosen), 'OLD-9')
  await button('清除卡牌').click()
  assert.equal(await page.evaluate(() => window.model.chosen),'')
  console.log('PASS archive legacy ID and clear')
  await show('saved')
  await button('下一页').click()
  await open('选择主宰')
  assert.deepEqual(await ids(),['B','OLD'])
  assert.match(await dialog.innerText(),/7 个牌库/)
  await pick('B')
  const call=await page.evaluate(() => window.model.calls.at(-1))
  assert.deepEqual([call.page,call.masterId],[1,'B'])
  await open('选择主宰')
  await escape()
  assert.ok(await page.locator('.saved-deck-selector').isVisible())
  console.log('PASS saved directory facets, count and page reset')
  await show('gm')
  await open('选择场上目标')
  assert.deepEqual(await ids(),['u1','u2'])
  assert.match(await dialog.innerText(),/前排中格.*4000.*u2/)
  await pick('u2')
  await button('休整').click()
  assert.equal(await page.evaluate(() => window.model.commands[0].cardInstanceId),'u2')
  await open('选择进攻军团')
  await pick('u1')
  await open('选择进攻目标')
  assert.deepEqual(await ids(),['v1'])
  await pick('v1')
  await page.evaluate(() => { window.model.game.players[1].field[0][0]=null })
  const attack = button('发起规则内测试进攻')
  assert.ok(await attack.isDisabled())
  await button('对方主宰').click()
  await attack.click()
  const action = await page.evaluate(() => window.model.commands.at(-1))
  assert.deepEqual([action.type, action.cardInstanceId, action.targetInstanceId],['startAttack','u1',null])
  await page.locator('.target-tabs button').last().click()
  assert.ok(await attack.isDisabled())
  await page.evaluate(() => { window.model.referee=true })
  assert.ok(await button('选择进攻目标').isDisabled())
  console.log('PASS instance identity, hidden cards, expiry, master, side and referee')
  await page.setViewportSize({width:390,height:844})
  await show('sheet')
  await page.locator('.mobile-filter-trigger').tap()
  const trigger = button('选择主宰')
  await trigger.tap()
  await dialog.waitFor()
  await cards.first().locator('.single-card-image').tap()
  await page.locator('.catalog-detail-dialog').waitFor()
  await page.keyboard.press('Tab')
  assert.ok(await focus(button('关闭卡牌详情')))
  await escape()
  await page.locator('.catalog-detail-dialog').waitFor({state:'hidden'})
  assert.ok(await dialog.isVisible())
  await escape()
  assert.ok(await focus(trigger))
  assert.ok(await page.locator('.mobile-filter-sheet').isVisible())
  await trigger.tap()
  await pick('A')
  await button('清除主宰').tap()
  assert.equal(await page.evaluate(() => window.model.chosen),'all')
  await escape()
  await page.locator('.mobile-filter-sheet').waitFor({state:'hidden'})
  console.log('PASS touch, nested detail, picker and sheet Escape, focus and all sentinel')
  assert.deepEqual(errors,[])
} finally { await context?.close(); await server.close() }
