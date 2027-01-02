// Run via the governed build environment with L12_QA_OUT set.
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
import { createServer } from 'vite'

const root = fileURLToPath(new URL('../', import.meta.url))
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT ||
  'playwright')
const out = process.env.L12_QA_OUT
assert(out)
const fixture = `
import {createApp,h,shallowRef,nextTick} from 'vue'
import Detail from '/src/l12/CardDetailContent.vue'
import Archive from '/src/l12/CardArchive.vue'
import Settings from '/src/l12/site/L12SettingsModal.vue'
import {loadCardArchiveCatalog} from '/src/l12/decks.ts'
import '/src/style.css'
const archive=shallowRef(false), settings=shallowRef(false)
window.openSettings=value=>{settings.value=value}
window.catalog=async()=>{
  card.value=undefined
  archive.value=true
  document.querySelector('#app').className='catalog-test'
  return await loadCardArchiveCatalog()
}
const card=shallowRef()
window.show=async c=>{card.value=c;await nextTick()}
createApp({render:()=>[
  settings.value?h(Settings,{onClose:()=>settings.value=false}):null,
  archive.value?h(Archive):card.value?h(Detail,{card:card.value}):null
]}).mount('#app')
`
const server = await createServer({root, configLoader:'runner', server:{host:'127.0.0.1',port:0},
  plugins:[{name:'card-text-test',
    resolveId(id){if(id==='/__copy.js')return id},
    load(id){if(id==='/__copy.js')return fixture},
    configureServer(server){server.middlewares.use((req,res,next)=>{
      if(req.url!=='/__copy')return next()
      res.setHeader('Content-Type','text/html')
      res.end('<meta charset="utf-8"><style>body{color:white;background:#111e27}#app{display:block!important;width:min(100vw,340px);height:100dvh;overflow:auto;padding:14px;box-sizing:border-box}#app.catalog-test{width:100vw;padding:0}body{margin:0}</style><main id="app" class="archive-detail"></main><script type="module" src="/__copy.js"></script>')
    })}
  }]})
const data = path.resolve(root,'../服务端WebSocket/TwelveLegions/Data')
const cards = fs.readdirSync(data).filter(f=>/^cards\..+\.json$/.test(f)).flatMap(f=>JSON.parse(fs.readFileSync(path.join(data,f),'utf8').replace(/^\uFEFF/,'')))
const db = JSON.parse(fs.readFileSync(path.resolve(root,'src/l12/i18n/cards.json'),'utf8'))
const editions = JSON.parse(fs.readFileSync(path.join(data,'card-archive-assets.json'),'utf8')).cards
const faces = [...cards, ...editions.filter(c=>c.effect != null)]
for (const card of faces) {
  assert.equal(db[card.id].zh[1], (card.effect ?? '').replace(/\r\n/g, '\n'), card.id + ' translation must be keyed to printed text')
}
let browser
try {
  await server.listen()
  browser = await chromium.launch({headless:true,channel:'msedge'})
  const page = await browser.newPage({viewport:{width:360,height:760}})
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  let loads=0
  await page.route('**/*',route=>{
    const u=new URL(route.request().url())
    const assets=process.env.L12_QA_CARD_ASSETS
    if(assets && u.pathname.startsWith('/card-assets/')){
      const base=path.resolve(assets)
      const file=path.resolve(base,u.pathname.slice('/card-assets/'.length))
      if(file.startsWith(base+path.sep)&&fs.existsSync(file)&&fs.statSync(file).isFile())return route.fulfill({path:file})
    }
    if(u.pathname==='/api/alternate-arts')return route.fulfill({json:[]})
    if(u.pathname==='/api/gallery/presentation')return route.fulfill({json:{regularCards:[],filterProducts:[]}})
    if(u.pathname.endsWith('/i18n/cards.json'))loads++
    if(u.hostname!=='127.0.0.1'||route.request().resourceType()==='image')return route.abort()
    return route.continue()
  })
  await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__copy')
  await page.waitForFunction(()=>window.show)
  const sample=cards.find(c=>c.id==='S01-0001')
  const display=c=>page.evaluate(c=>window.show(c),c)
  await display(sample)
  async function language(lang){
    await page.evaluate(()=>window.openSettings(true))
    await page.locator('.language-row select').selectOption(lang)
    await page.waitForFunction(l=>document.documentElement.lang===(l==='zh'?'zh-CN':l),lang)
    await page.evaluate(()=>window.openSettings(false))
  }
  assert.equal(loads,0)
  for(const lang of ['zh','en','ja']){
    await language(lang)
    await page.waitForFunction(l=>document.querySelector('h2')?.textContent===l,db[sample.id][lang][0])
    const issues=await page.evaluate(async({cards,lang,db})=>{
      const errors=[]
      for(const c of cards){
        await window.show(c)
        const [title,raw]=db[c.id][lang]
        const effect=raw.replace(/{#([A-Z0-9-]+)}/g,(_,id)=>lang==='en'?'“'+db[id].en[0]+'”':'「'+db[id].ja[0]+'」')
        const copy=document.querySelector('.card-detail-copy')
        if(copy.querySelector('h2').textContent!==title||copy.querySelector('.l12-effect-body').textContent!==effect)errors.push(c.id+' mismatch')
        if(/中立|Neutral|Universal/i.test(copy.textContent))errors.push(c.id+' alias')
        if(c.faction==='universal'&&[...copy.querySelectorAll('.archive-tags span')].filter(n=>n.textContent===({zh:'通用',en:'General',ja:'共通'})[lang]).length!==1)errors.push(c.id+' category')
        if(copy.querySelector('select,[role="combobox"],[role="listbox"]'))errors.push(c.id+' local selector')
        if(copy.scrollWidth>copy.clientWidth+2)errors.push(c.id+' overflow')
      }
      return errors
    },{cards:faces,lang,db})
    assert.deepEqual(issues,[])
    await display(cards.find(c=>c.id==='S03-01S3'))
    await page.locator('.card-detail-copy').screenshot({path:path.join(out,'ring-'+lang+'.png')})
    const ring=cards.find(c=>c.id==='S02-0008')
    assert.ok(ring)
    await display(ring)
    assert.equal(await page.locator('.card-detail-copy h2').textContent(),db[ring.id][lang][0])
    assert.equal(await page.locator('.card-detail-copy select').count(),0)
    await page.locator('h2').scrollIntoViewIfNeeded()
    await page.screenshot({path:path.join(out,'detail-'+lang+'.png')})
    await display(sample)
  }
  assert.equal(loads,1)
  for(const delta of [{effect:'新勘误'},{nameZh:'新名称'},{hidden:true},{galleryStandalone:true},{id:'TEST-00'}]){
    const c={...sample,...delta}
    await display(c)
    assert.equal(await page.locator('h2').textContent(),delta.effect ? db[sample.id].ja[0] : c.nameZh)
    assert.equal(await page.locator('.l12-effect-body').textContent(),c.effect)
  }
  await display(sample)
  await language('zh')
  assert.equal(await page.locator('h2').textContent(),sample.nameZh)
  await page.setViewportSize({width:1604,height:1200})
  const catalog=await page.evaluate(()=>window.catalog())
  const tiles=page.locator('.archive-card > span')
  await tiles.first().waitFor()
  await language('ja')
  const byNumber=new Map(catalog.map(c=>[c.number,c]))
  const expected=(card,lang)=>(db[card.id]??db[card.archiveBaseCardId])[lang][0]
  for(const c of catalog)assert.equal(expected(c,'zh'),c.nameZh,c.id+' base name')
  async function waitForCard(selector){
    if(!process.env.L12_QA_CARD_ASSETS)return
    await page.waitForFunction(async selector=>{
      const img=document.querySelector(selector)
      if(!img?.complete || img.naturalWidth<300 || !img.currentSrc.includes('EX02-0001'))return false
      // The preview is replaced by a high-resolution image on the next frame.
      try{await img.decode()}catch{return false}
      return img.isConnected && img===document.querySelector(selector) && img.naturalWidth>=900
    },selector,{timeout:6000})
  }
  const search=page.locator('.archive-search input')
  for(const lang of ['ja','en','zh']){
    await language(lang)
    const name=db['EX02-0001'][lang][0]
    const first=page.locator('.archive-card').first()
    assert.equal(await tiles.first().textContent(),name)
    assert.equal(await tiles.first().getAttribute('title'),name)
    assert.ok((await first.getAttribute('aria-label')).startsWith(name))
    await first.press('Space')
    assert.equal(await page.locator('.archive-detail h2').textContent(),name)
    assert.equal(await page.locator('.card-detail-copy select').count(),0)
    assert.equal(await page.locator('.archive-detail .archive-decks b').textContent(),
      {zh:'收录产品',en:'Included in',ja:'収録商品'}[lang])
    const list=await page.locator('.archive-card').evaluateAll(nodes=>nodes.map(el=>[
      el.querySelector('small').textContent.split(' · ')[0],el.querySelector('span[title]').textContent]))
    let verified=0
    for(const [number,title] of list){
      const card=byNumber.get(number)
      assert.ok(card,'archive number '+number)
      assert.equal(title,expected(card,lang),number)
      verified++
    }
    assert.equal(verified,list.length)
    assert.ok(verified>=300)
    console.log(lang,verified,'catalog rows',name)
    await waitForCard('.archive-detail-image img')
    await page.screenshot({path:path.join(out,'archive-'+lang+'.png')})
    const sort=page.locator('.archive-filter-fields select').last()
    await sort.selectOption('name')
    const sorted=await tiles.allTextContents()
    // Use the browser's collation data; Node may bundle a different ICU version.
    const byTitle=await page.evaluate(({names,locale})=>names.sort(new Intl.Collator(locale).compare),
      {names:list.map(([,title])=>title),locale:lang==='zh'?'zh-CN':lang})
    assert.deepEqual(sorted,byTitle)
    await sort.selectOption('number')
    for(const term of [name,'宝藏猎人','EX02-0001']){
      await search.fill(term)
      assert.equal(await tiles.first().textContent(),name)
    }
    await search.fill(({ zh:'需返还此军团相应费用的士气', ja:'その軍団のコストと同じ枚数', en:'must return a number of Cost Cards equal to its cost' })[lang])
    assert.equal(await tiles.first().textContent(),db['S01-01D1'][lang][0],lang+' printed effect search')
    await search.fill(({ zh:'按击杀前的实际费用返还等量士气', ja:'撃破直前のコストと同じ枚数', en:'Only if you kill it' })[lang])
    assert.equal(await tiles.count(),0,lang+' ruling must not be indexed as printed text')
    await search.fill(({ zh:'对对方所有军团造成合计X', ja:'軍団すべてに合計Ｘ', en:'total of X Might damage' })[lang])
    assert.equal(await tiles.first().textContent(),db['S03-01S3'][lang][0],lang+' printed ring effect search')
    await search.fill('可重复选择同一军团')
    assert.equal(await tiles.count(),0,lang+' ring ruling is separate from the face')
    await search.fill('刘邦')
    assert.equal(await tiles.first().textContent(),db['ST01-06'][lang][0],lang+' history alias')
    await search.fill('')
    await page.locator('#archive-gallery-tab').click()
    await tiles.first().waitFor()
    await page.locator('.archive-gallery-card').first().press('Space')
    assert.equal(await tiles.first().textContent(),await page.locator('.archive-detail h2').textContent())
    await page.locator('#archive-catalog-tab').click()
  }
  await language('ja')
  await page.setViewportSize({width:390,height:844})
  await page.locator('.archive-card').first().click()
  await page.locator('.archive-modal h2').waitFor()
  assert.equal(await page.locator('.archive-modal h2').textContent(),db['EX02-0001'].ja[0])
  assert.equal(await page.locator('.archive-modal select').count(),0)
  await waitForCard('.archive-modal-image img')
  await page.screenshot({path:path.join(out,'archive-mobile-ja.png')})
  assert.deepEqual(errors,[])
  console.log('PASS',faces.length,'x 3 languages, lazy load, source fallback, hidden and standalone guards')
} finally {
  await browser?.close()
  await server.close()
}
