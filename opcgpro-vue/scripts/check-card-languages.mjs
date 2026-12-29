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
import '/src/style.css'
const card=shallowRef()
window.show=async c=>{card.value=c;await nextTick()}
createApp({render:()=>card.value?h(Detail,{card:card.value}):null}).mount('#app')
`
const server = await createServer({root, configLoader:'runner', server:{host:'127.0.0.1',port:0},
  plugins:[{name:'card-text-test',
    resolveId(id){if(id==='/__copy.js')return id},
    load(id){if(id==='/__copy.js')return fixture},
    configureServer(server){server.middlewares.use((req,res,next)=>{
      if(req.url!=='/__copy')return next()
      res.setHeader('Content-Type','text/html')
      res.end('<meta charset="utf-8"><style>body{color:white;background:#111e27}#app{display:block!important;width:min(100vw,340px);height:100dvh;overflow:auto;padding:14px;box-sizing:border-box}</style><main id="app" class="archive-detail"></main><script type="module" src="/__copy.js"></script>')
    })}
  }]})
const data = path.resolve(root,'../服务端WebSocket/TwelveLegions/Data')
const cards = fs.readdirSync(data).filter(f=>/^cards\..+\.json$/.test(f)).flatMap(f=>JSON.parse(fs.readFileSync(path.join(data,f),'utf8').replace(/^\uFEFF/,'')))
const db = JSON.parse(fs.readFileSync(path.resolve(root,'src/l12/i18n/cards.json'),'utf8'))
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
    if(u.pathname.endsWith('/i18n/cards.json'))loads++
    if(u.hostname!=='127.0.0.1'||route.request().resourceType()==='image')return route.abort()
    return route.continue()
  })
  await page.goto('http://127.0.0.1:'+server.httpServer.address().port+'/__copy')
  await page.waitForFunction(()=>window.show)
  const sample=cards.find(c=>c.id==='S01-0001')
  const display=c=>page.evaluate(c=>window.show(c),c)
  await display(sample)
  const select=page.locator('select.card-text-language')
  await select.waitFor({ timeout: 6000 })
  assert.equal(loads,0)
  for(const lang of ['zh','en','ja']){
    await select.selectOption(lang)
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
        if(copy.scrollWidth>copy.clientWidth+2)errors.push(c.id+' overflow')
      }
      return errors
    },{cards,lang,db})
    assert.deepEqual(issues,[])
    await display(cards.find(c=>c.id==='S02-0008'))
    await page.locator('h2').scrollIntoViewIfNeeded()
    await page.screenshot({path:path.join(out,'detail-'+lang+'.png')})
    await display(sample)
  }
  assert.equal(loads,1)
  for(const delta of [{effect:'新勘误'},{nameZh:'新名称'},{hidden:true},{galleryStandalone:true},{id:'TEST-00'}]){
    const c={...sample,...delta}
    await display(c)
    assert.equal(await page.locator('h2').textContent(),c.nameZh)
    assert.equal(await page.locator('.l12-effect-body').textContent(),c.effect)
  }
  await display(sample)
  await select.selectOption('zh')
  assert.equal(await page.locator('h2').textContent(),sample.nameZh)
  assert.deepEqual(errors,[])
  console.log('PASS',cards.length,'x 3 languages, lazy load, source fallback, hidden and standalone guards')
} finally {
  await browser?.close()
  await server.close()
}
