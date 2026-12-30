// Run in the governed build environment with an anonymous public content batch.
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { createServer } from 'vite'
import { chromium } from 'playwright'

const root = fileURLToPath(new URL('../', import.meta.url))
const read = file => JSON.parse(fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, ''))
const out = process.env.L12_QA_OUT
assert(out && process.env.L12_RULE_SNAPSHOT, 'Use L12_QA_OUT and L12_RULE_SNAPSHOT')
const snap = read(process.env.L12_RULE_SNAPSHOT)
const rules = JSON.parse(snap.values['rules.rulings'])
const manual = JSON.parse(snap.values['rules.center'])
const refs = read(path.join(root, 'src/l12/data/ruleReferences.json'))
const text = read(path.join(root, 'src/l12/i18n/ruleEditions.json'))
const cards = read(path.join(root, 'src/l12/i18n/cards.json'))
const q = n => Object.keys(refs).find(id => refs[id].number === 'Q-' + String(n).padStart(3, '0'))
const list = rules.entries.filter(x => x.status === 'published')
const isCard = x => ['card','errata'].includes(x.scope)
const tabs = [
  ['faq&mode=card', list.filter(isCard)], ['faq',list.filter(x=>x.scope==='general')],
  ['construction', list.filter(x=>x.scope==='construction')], ['core',manual.coreBlocks],
  ['quick-start',manual.quickStart], ['terms',manual.terms],
]
const entries = tabs.flatMap(t=>t[1])
assert.equal(entries.length, Object.keys(text).length)
assert.equal(new Set(entries.map(t=>t.id)).size,entries.length)
assert.equal(new Set(Object.values(refs).map(r=>r.number)).size,list.length)
for (const item of entries) {
  for (const [field, translations] of Object.entries(text[item.id])) {
    if (field !== 'alt') assert.equal(item[field].replace(/\r\n/g,'\n'), translations[0], item.id+' '+field)
    assert.equal(translations.length,3)
    translations.forEach(t=>assert(t.trim() && !t.includes('{#'),item.id))
  }
}
rules.entries.push({...list[0],status:'pending',id:'never-published', question:'NOT A PUBLIC QUESTION'})
snap.values['rules.rulings'] = JSON.stringify(rules)
const server=await createServer({root,configLoader:'runner',server:{port:0,host:'127.0.0.1'}})
await server.listen()
const browser=await chromium.launch({headless:true,channel:'msedge'})
const base='http://127.0.0.1:'+server.httpServer.address().port
try {
 const p=await browser.newPage({viewport:{width:1366,height:880}})
 const errors=[]
 p.setDefaultTimeout(12000)
 p.on('pageerror',e=>errors.push(e.message))
 await p.addInitScript(data=>{
   const orig=window.fetch
   window.fetch=(input,init)=>String(input?.url||input).includes('/api/content?')?Promise.resolve(Response.json(data)):orig(input,init)
 },snap)
 await p.route('**/*',r=>{
   const u=new URL(r.request().url())
   if(u.pathname==='/api/content')return r.fulfill({json:snap})
   if(u.pathname.startsWith('/api/'))return r.fulfill({status:401,json:{}})
   if (u.origin!==base)return r.abort()
   return r.continue()
 })
 const go=async query=>{
   await p.goto(base+'/rules?'+query)
   await p.locator('.rules-page').waitFor()
   await p.waitForFunction(()=>document.querySelector('[id^="rule-entry-"]'))
 }
 const setLanguage = async lang=>{
   await p.evaluate(async l=>{await (await import('/src/l12/i18n/language.ts')).setLanguage(l)},lang)
   await p.waitForFunction(l=>document.documentElement.lang===l,lang==='zh'?'zh-CN':lang)
 }
 for(const [tab,items] of tabs) {
   await go('tab='+tab)
   const qa='question' in items[0]
   if(qa) {
     await p.locator('.faq-result-bar button').last().click()
     await p.waitForTimeout(320)
     assert.equal(await p.locator('.faq-answer').count(),items.length,tab+' expand all')
   }
   for(const [l,lang] of ['zh','en','ja'].entries()) {
     await setLanguage(lang)
     const issues=await p.evaluate(({items,l,qa,text})=>{
       const issues=[]
       for(const item of items) {
         const el=document.getElementById('rule-entry-'+item.id)
         const fields=qa?{'question':'.faq-title b','answer':'.faq-answer>div>p'}:'text' in item?{chapter:'header b',text:'p'}:{title:'h3',body:'p'}
         for(const [field,selector] of Object.entries(fields)) {
           const actual=el?.querySelector(selector)?.textContent || ''
           const expected=text[item.id][field][l]
           if(actual!==expected && !(l===0 && field==='text' && actual))issues.push([item.id,field,actual.slice(0,35),expected.slice(0,35)])
         }
         if(item.image && el?.querySelector('img')?.alt!==text[item.id].alt[l])issues.push([item.id,'alt'])
       }
       return issues
     },{items,l,qa,text})
     assert.deepEqual(issues.slice(0,4),[],tab+' '+lang+' '+issues.length+' different fields')
     if(lang==='en'){
       const leftovers=await p.locator('.rules-page').evaluate(e=>e.innerText.split('\n').filter(x=>/[\u4e00-\u9fff]/.test(x)))
       assert.deepEqual([...new Set(leftovers)].slice(0,5),[],tab+' leaked Chinese in English')
     }
     assert(!(await p.locator('.rules-page').innerText()).includes('NOT A PUBLIC QUESTION'))
   }
   console.log('PASS',tab,items.length,'x 3')
 }
 await go('tab=faq&mode=card')
 for (const lang of ['en','ja']) {
   await setLanguage(lang)
   const stale = await p.evaluate(async()=>{
     const { ruleText }=await import('/src/l12/i18n/language.ts')
     const { CARD_ERRATA }=await import('/src/l12/data/cardErrata.ts')
     return CARD_ERRATA.filter(entry=>ruleText(entry.previousEffect)===entry.previousEffect).map(entry=>entry.id)
   })
   assert.deepEqual(stale,[],lang+' historical card text')
 }
 await setLanguage('en')
 assert.equal(await p.evaluate(async id=>(await import('/src/l12/i18n/language.ts')).ruleField(id,'question','changed source'),q(1)),'changed source')
 await p.locator('.product-more').click()
 const products = await p.locator('.product-grid').innerText()
 assert(!/[\u4e00-\u9fff]/.test(products), products)
 await p.locator('.product-more').click()
 const input=p.locator('.faq-search-row input')
 await input.fill('FAQ 48')
 assert.equal(await p.locator('.faq-number').first().textContent(),'Q-150')
 await input.fill('FAQ 51')
 await p.waitForFunction(()=>document.querySelectorAll('.faq-question').length===4)
 await input.fill('Q-031')
 await p.locator('#rule-entry-'+q(31)+' .faq-question').click()
 await p.locator('.faq-answer .ruling-links').first().waitFor()
 await p.locator('.faq-answer .ruling-links button').first().click()
 await p.locator('#rule-entry-'+q(157)+'.open').waitFor()
 await go('entry=Q-001')
 await p.locator('#rule-entry-'+q(1)+'.open').waitFor()
 await input.fill(cards['S02-06S5'].en[0])
 await p.waitForFunction(id=>document.querySelector('.faq-list article')?.id==='rule-entry-'+id,q(1))
 await input.fill('Q-049')
 await p.locator('.ruling-links button').first().click()
 await p.locator('#rule-entry-'+q(49)+'.open').waitFor()
 await go('tab=faq&mode=card')
 await setLanguage('en')
 await p.locator('.faq-result-bar button').last().click()
 await p.waitForTimeout(350)
 for(const [width,height] of [[1366,880],[390,844],[844,390]]){
   await p.setViewportSize({width,height})
   await p.locator('.faq-result-bar').first().evaluate(e=>e.scrollIntoView({block:'center'}))
   await p.waitForTimeout(300)
   await p.screenshot({path:path.join(out,'after-'+width+'.png')})
   const overflow=await p.locator('.rules-page').evaluate(e=>e.scrollWidth-e.clientWidth)
   assert(overflow<=1,'page overflow '+width+' by '+overflow)
 }
 assert.deepEqual(errors,[])
 console.log('PASS current rule editions',entries.length,'with source guard, references, unpublished exclusion, search and navigation')
} finally { await browser.close();await server.close() }
