import {createServer} from 'vite'
import {parse} from 'vue/compiler-sfc'
import {createRequire} from 'node:module'
import {fileURLToPath} from 'node:url'
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
const {chromium}=createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT||'playwright')
const root=fileURLToPath(new URL('../',import.meta.url))
const out=process.env.L12_QA_OUT
assert(out)
const source=fs.readFileSync(path.join(root,'src/l12/data/officialRules.ts'),'utf8')
const coreBlocks=source.split('\n').filter(l=>l.trim().startsWith('{"page"')).map((line,i)=>({id:'core-rule-'+String(i+1).padStart(3,'0'),...JSON.parse(line.trim().replace(/,$/,''))}))
const dict=JSON.parse(fs.readFileSync(path.join(root,'src/l12/i18n/handbook.json'),'utf8'))
assert.equal(coreBlocks.length,123)
for(const block of coreBlocks)for(const key of ['topic','chapter','text'])if(block[key])assert.equal(dict[block[key]]?.length,2)
const entries=JSON.parse(fs.readFileSync(path.join(root,'../docs/l12/RULE-RULINGS-20261221.json'),'utf8')).entries.filter(r=>r.status==='published')
const faq=fs.readFileSync(path.join(root,'src/l12/data/officialFaq.ts'),'utf8').split('\n').filter(l=>l.trim().startsWith('{"id"')).map(l=>JSON.parse(l.trim().replace(/,$/,'')))
assert.equal(faq.length,56)
for(const name of ['rulings','interface','handbook']){
 const rows=JSON.parse(fs.readFileSync(path.join(root,'src/l12/i18n/'+name+'.json'),'utf8'))
 if(name==='rulings')for(const item of [...faq,...entries])for(const field of ['question','answer'])assert.equal(rows[item[field]]?.length,2)
 for(const [key,row] of Object.entries(rows)){
   assert.equal(row.length,2,key)
   assert(row.every(v=>v.trim()&&!/中立|\b(?:Neutral|Universal)\b/i.test(v)),key)
 }
}
const values={'rules.center':JSON.stringify({schemaVersion:2,coreBlocks,quickStart:[],tournament:[],versions:[],terms:[]}),
  'rules.rulings':JSON.stringify({entries}),'rules.notice':'好友'}
const server=await createServer({root,configLoader:'runner',server:{host:'127.0.0.1',port:0}})
let browser
try{
 // Check all fixed Chinese phrases bound by the actual production plugin.
 const src=path.join(root,'src/l12')
 const read=name=>JSON.parse(fs.readFileSync(path.join(src,'i18n',name+'.json'),'utf8'))
 const keys=new Set([...Object.keys(read('labels')),...Object.keys(read('interface')),
  ...Object.values(read('cards')).map(card=>card.zh[0])])
 const compiler=server.config.plugins.find(p=>p.name==='l12-player-language')
 // Text-shaped prop names can carry functions. Check actual component boundaries
 // and a second, unrelated receiver so a card-specific exception cannot pass.
 const compile=(file,source=fs.readFileSync(path.join(src,file),'utf8'))=>{
   const code=compiler.transform(source,path.join(src,file))?.code??source
   return parse(code).descriptor.template.content
 }
 for(const file of ['ProfilePage','RankingsPage','TournamentPublicDetail','TournamentAccountDetail']){
   const html=compile('site/'+file+'.vue')
   const labels=html.match(/\bdata-label=/g)??[]
   assert.ok(labels.length)
   assert.equal((html.match(/:data-caption=/g)??[]).length,labels.length,file+' localized mobile captions')
 }
 assert.match(compile('site/FriendsPage.vue'),/l12UiText\(activity\(friend\)\)/)
 assert.match(compile('site/SiteShell.vue'),/l12UiText\(tournamentNoticeText\[currentTournamentNotice.kind\]\)/)
 assert.match(compile('site/ChatPanel.vue'),/{{ entry.text }}/)
 const overlay=compile('game/PromptOverlay.vue')
 assert.match(overlay,/<GraveyardSelectionPanel\b[^>]*:label="label"/)
 assert.match(compile('game/GraveyardSelectionPanel.vue'),/l12BattleText\(label\(id\)\)/)
 const sample=compile('game/GameBoard.vue','<script setup lang="ts">const label = (id:string)=>id</script><template><OtherPanel :label="label" :title="label" /><button :title="label(choice)">{{ label(choice) }}</button><CardImage :alt="card.nameZh" /></template>')
 assert.match(sample,/<OtherPanel :label="label" :title="label"/)
 assert.match(sample,/<button :title="l12BattleText\(label\(choice\)\)"/)
 assert.match(sample,/:alt="l12UiText\(card.nameZh\)"/)
 for(const [name,key] of [['SingleCardPicker','card.name'],['CardTile','card.name'],['DeckCover','resolvedMasterName'],
   ['game/GraveyardSelectionPanel','preview.card.name'],['site/DeckLibraryPage','seasonRequirement(entry).label']]){
   assert.ok(compile(name+'.vue').includes('l12UiText('+key+')'),name+' · '+key)
 }
 assert.ok(!compile('DeckCover.vue').includes('l12UiText(name)'),'preserve deck titles')
 assert.ok(!compile('site/OfficialHomePage.vue').includes('l12UiText(item.title)'),'preserve authored titles')
 let components=0,phrases=0,duplicates=0
 for(const name of fs.readdirSync(src,{recursive:true}).filter(file=>file.endsWith('.vue'))){
   const id=path.join(src,name)
   const result=compiler.transform(fs.readFileSync(id,'utf8'),id)
   if(!result)continue
   components++
   const template=parse(result.code).descriptor.template.content
   duplicates+=(template.match(/v-if="l12DistinctHeading\(/g)||[]).length
   // Also cover conditional labels such as submit/working and start/cancel.
   for(const match of template.matchAll(/l12UiText\([^{}\n]*?\?\s*'([^']*)'\s*:\s*'([^']*)'\)/g)){
     for(const value of match.slice(1))if(/[\u3400-\u9fff]/.test(value))assert(keys.has(value),name+' · '+value)
   }
   for(const match of template.matchAll(/l12UiText\(("(?:[^"\\]|\\.)*")\)/g)){
     const phrase=JSON.parse(match[1])
     assert(keys.has(phrase),name+' · '+phrase)
     phrases++
   }
 }
 assert(components>0&&phrases>0)
 assert.ok(duplicates>=19,'heading guards across player views')
 console.log('PASS',duplicates,'heading pairs checked by language')
 console.log('PASS',components,'components,',phrases,'fixed bindings')
 await server.listen()
 const base='http://127.0.0.1:'+server.httpServer.address().port
 browser=await chromium.launch({headless:true,channel:'msedge'})
 // Public category labels follow the interface, while publication text is untouched.
 const article={id:'qa',kind:'news',title:'测试刊名',category:'官方公告',categoryId:'a',body:'测试正文',
  summary:'测试摘要',publishedAt:'2026-12-01T12:00:00Z',updatedAt:'2026-12-01T12:00:00Z',coverUrl:'',link:''}
 const news=[article,{...article,id:'qa2',title:'另一篇测试稿'}]
 const mediaPage=await browser.newPage({viewport:{width:1366,height:840}})
 mediaPage.setDefaultTimeout(6500)
 const problems=[]
 mediaPage.on('pageerror',e=>problems.push(e.message))
 await mediaPage.route('**/*',route=>{
   const u=new URL(route.request().url())
   const responses={
     '/api/site/home-summary':{composition:'{}',legal:'{}',news,products:[],videos:[],media:[]},
     '/api/site/categories':[{id:'a',name:'官方公告',kind:'news'}],
     '/api/articles/summaries':news,'/api/articles/by-key/qa':article,
   }
   if(responses[u.pathname])return route.fulfill({json:responses[u.pathname]})
   if(u.origin!==base)return route.abort()
   if(u.pathname.startsWith('/api/'))return route.fulfill({status:401,json:{}})
   return route.continue()
 })
 try{
   for(const [lang,category] of [['en','Official Announcement'],['ja','公式告知'],['zh','官方公告']]){
     if(mediaPage.url()!=='about:blank')await mediaPage.evaluate(l=>localStorage.setItem('l12-language-v1',l),lang)
     await mediaPage.goto(base+'/')
     const home=mediaPage.locator('#news')
     await home.locator('.featured-editorial-main').waitFor()
     await mediaPage.evaluate(async lang=>(await import('/src/l12/i18n/language.ts')).setLanguage(lang),lang)
     assert.equal(await home.locator('header small').count(),lang==='en'?0:1)
     assert.equal((await home.textContent()).split(category).length-1,2)
     assert.ok((await home.textContent()).includes(article.title))
     await home.screenshot({path:path.join(out,'news-'+lang+'.png')})
     await mediaPage.goto(base+'/news')
     await mediaPage.locator('.entry-meta').first().waitFor()
     await mediaPage.waitForFunction(c=>document.querySelector('.entry-meta')?.textContent.includes(c),category)
     assert.equal(await mediaPage.locator('.news-page>header small').count(),lang==='en'?0:1)
     assert.ok((await mediaPage.locator('.category-tabs').textContent()).includes(category))
     await mediaPage.goto(base+'/news/qa')
     await mediaPage.waitForFunction(c=>document.querySelector('.article-meta')?.textContent.includes(c),category)
   }
   const ticker = await mediaPage.evaluate(async()=>{
     const modules=performance.getEntriesByType('resource').map(entry=>entry.name)
     const {createApp,nextTick}=await import(modules.find(url=>/\/vue\.js(?:\?|$)/.test(url)) || '/@id/vue')
     const {routeLocationKey}=await import(modules.find(url=>/\/vue-router\.js(?:\?|$)/.test(url)) || '/@id/vue-router')
     const {setLanguage}=await import('/src/l12/i18n/language.ts')
     const {rankedBroadcastPlayback:state}=await import('/src/l12/site/rankedBroadcastPlayback.ts')
     const {default:Ticker}=await import('/src/l12/site/RankedBroadcastTicker.vue')
     const host=document.body.appendChild(document.createElement('div'))
     const app=createApp(Ticker)
     app.provide(routeLocationKey,{path:'/lobby'})
     const message='【命运】好友 已取得 4 连胜'
     state.playbackStartedAt=Date.now()
     state.playbackDurationMs=60000
     state.claim={claimToken:'fixture',broadcast:{id:'same-claim',eventType:'win-streak',message}}
     app.mount(host)
     try {
       const span=host.querySelector('.ranked-ticker span')
       const rows=[]
       for(const lang of ['ja','en','zh']){
         await setLanguage(lang,false)
         await nextTick()
         rows.push([span===host.querySelector('.ranked-ticker span'),host.firstElementChild.getAttribute('aria-label'),span.textContent])
       }
       return [state.claim.broadcast.message,rows]
     }finally{app.unmount();host.remove();state.claim=null}
   })
   assert.deepEqual(ticker,['【命运】好友 已取得 4 连胜',[
     [true,'ランク戦速報','📣 【運命】好友が4連勝'],
     [true,'Ranked news','📣 [Fate] 好友 has won 4 in a row'],
     [true,'排位快讯','📣 【命运】好友 已取得 4 连胜'],
   ]])
   console.log('PASS live ranked ticker · same claim and animation element across three languages')
   assert.deepEqual(problems,[])
   console.log('PASS home headlines, official labels, list, category tab, article and source titles')
 }catch(e){
   console.log(problems,(await mediaPage.locator('body').innerText()).slice(0,400))
   throw e
 }finally{await mediaPage.close()}
 for(const width of [1366,390,844]){
  const page=await browser.newPage({viewport:{width,height:width===844?390:840}})
  const errors=[]
  page.on('pageerror',err=>errors.push(err.message))
  page.on('console',m=>{if(m.type()==='error'&&!m.text().includes('Failed to load resource'))console.log(m.text().slice(0,160))})
  page.setDefaultTimeout(9000)
  await page.addInitScript(values=>{const fetch0=window.fetch;window.fetch=(input,init)=>String(input?.url||input).includes('/api/content?')?Promise.resolve(new Response(JSON.stringify({values}),{headers:{'Content-Type':'application/json'}})):fetch0(input,init)},values)
  await page.route('**/*',route=>{
   const u=new URL(route.request().url())
   if(u.pathname.startsWith('/api/content'))return route.fulfill({json:{values}})
   if(u.pathname.startsWith('/api/'))return route.fulfill({status:401,json:{}})
   if(u.origin!==base)return route.abort()
   return route.continue()
  })
  try{
   await page.goto(base+'/rules',{waitUntil:'domcontentloaded'})
   await page.locator('.material-grid button').first().waitFor()
   async function open(){
    const menu=page.locator('.site-mobile-head button')
    if(await menu.isVisible())await menu.click()
    await page.locator('.site-utilities button').first().click()
    await page.locator('.language-row select').waitFor()
   }
   await open()
   for(const [lang,title,nav] of [['en','Settings','Home'],['ja','設定','ホーム'],['zh','设置','主页'],['en','Settings','Home']]){
    await page.locator('.language-row select').selectOption(lang)
    await page.waitForFunction(t=>document.querySelector('#l12-settings-title')?.textContent===t,title)
    assert.equal(await page.locator('.site-nav a span').first().textContent(),nav)
    const note=page.locator('.language-row + #translation-note')
    if(lang==='zh'){
     assert.equal(await note.count(),0)
     assert.equal(await page.locator('.language-row select').getAttribute('aria-describedby'),null)
    }else{
     assert.equal(await page.locator('.language-row select').getAttribute('aria-describedby'),'translation-note')
     assert.match(await note.innerText(),lang==='en'?/generated by AI.*Feedback/:/AIが生成.*不具合報告/)
     assert.equal(await note.locator('strong').innerText(),await page.locator('.feedback-setting b').innerText())
     assert.equal(await note.evaluate(n=>n.scrollWidth<=n.clientWidth+1&&n.getBoundingClientRect().top>=n.previousElementSibling.getBoundingClientRect().bottom-1&&n.getBoundingClientRect().bottom<=n.nextElementSibling.getBoundingClientRect().top+1),true)
    }
    const bad=await page.locator('.l12-settings-modal').evaluate(n=>[n,...n.querySelectorAll('.setting-row,select,button')].filter(e=>e.scrollWidth>e.clientWidth+3).map(e=>e.textContent.trim().slice(0,32)))
    assert.deepEqual(bad,[])
    await page.screenshot({path:path.join(out,(lang==='en'?'settings-':'settings-'+lang+'-')+width+'.png')})
   }
   await page.keyboard.press('Escape')
   await page.locator('.l12-settings-modal').waitFor({state:'hidden'})
   await page.reload({waitUntil:'domcontentloaded'})
   await page.waitForFunction(()=>document.documentElement.lang==='en' && document.querySelector('.material-grid button')?.textContent.includes('Core rules'))
   assert.equal(await page.locator('.site-nav a span').first().textContent(),'Home')
   assert.equal(await page.locator('.admin-rule-notice span').textContent(),'好友','published notice must not be translated')
   await page.waitForTimeout(450)
   const collisions=await page.locator('.material-grid button,.qa-entry-grid button').evaluateAll(list=>list.filter(b=>{
     const a=b.querySelector('b').getBoundingClientRect(),s=b.querySelector('span').getBoundingClientRect()
     return a.right>s.left+1&&s.right>a.left+1&&a.bottom>s.top+1&&s.bottom>a.top+1
   }).map(b=>b.textContent))
   assert.deepEqual(collisions,[])
   await page.screenshot({path:path.join(out,'rules-'+width+'.png')})
   await page.locator('.material-grid button').first().click()
   await page.locator('.rule-layout article').first().waitFor()
   assert.ok((await page.locator('.rule-layout').innerText()).includes('Handbook'))
   const search=page.locator('.rule-tools input').first()
   await search.fill('Legion')
   const count=await page.locator('.rule-layout article').count()
   assert(count>1 && count<123,'translated search '+count)
   await search.fill('')
   const results=await page.evaluate(async()=>{
    const {setLanguage,battleText,ui}=await import('/src/l12/i18n/language.ts')
    const en=[battleText('摸2张'),ui('通用'),ui('万物统御之戒')]
    await setLanguage('ja')
    return [en,[battleText('摸2张'),ui('通用'),ui('万物统御之戒')]]
   })
   assert.deepEqual(results,[['Draw 2','General','Ring of Dominion'],['2枚引く','共通','万物を統べる指輪']])
   assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),true)
   assert.deepEqual(errors,[])
   const session = await page.evaluate(async()=>{
     const lang=await import('/src/l12/i18n/language.ts')
     const original=Storage.prototype.setItem
     try{
       Storage.prototype.setItem=()=>{throw Error('storage blocked')}
       await lang.setLanguage('en')
       return [lang.preferred.value,lang.sessionOnly.value,document.documentElement.lang]
     }finally{Storage.prototype.setItem=original}
   })
   assert.deepEqual(session,['en',true,'en'])
   await page.evaluate(async()=>{
    const vue=performance.getEntriesByType('resource').map(e=>e.name).find(s=>/\/vue\.js(?:\?|$)/.test(s))
    const {createApp,h}=await import(vue || '/@id/vue')
    const Picker=(await import('/src/l12/SingleCardPicker.vue')).default
    const mount=document.body.appendChild(document.createElement('div'))
    const app=createApp({render:()=>h(Picker,{title:'选择对方主宰',items:[],onClose:()=>{app.unmount();mount.remove()}})})
    app.mount(mount)
   })
   const close=page.locator('.single-card-picker[data-picker-title="选择对方主宰"] button[data-picker-close]')
   await close.waitFor()
   assert.equal(await close.getAttribute('aria-label'),'Close')
   await close.focus()
   await page.keyboard.press('Enter')
   await close.waitFor({state:'detached'})
   await page.evaluate(()=>localStorage.setItem('l12-language-v1','en'))
   // Fail render, replace an equivalent snapshot, open real feedback, retry,
   // then change decisions. No player command or server connection is needed.
   await page.evaluate(async()=>{
     const vue=performance.getEntriesByType('resource').map(e=>e.name).find(s=>/\/vue\.js(?:\?|$)/.test(s))
     const {createApp,h,ref}=await import(vue || '/@id/vue')
     const Boundary=(await import('/src/l12/game/PromptBoundary.vue')).default
     const game=ref({matchId:'a',you:0,phase:'Main',prompts:[{promptId:'one'}]})
     const state=window.boundaryTest={attempts:0,fail:true,game}
     const Panel={render(){
       state.attempts++
       if(state.fail)throw Error('synthetic panel failure')
       return h('button',{id:'recovered'},'OK')
     }}
     const mount=document.body.appendChild(document.createElement('div'))
     createApp({render:()=>h(Boundary,{game:game.value},()=>h(Panel))}).mount(mount)
   })
   const recovery=page.locator('.prompt-recovery')
   await recovery.waitFor()
   const retry=recovery.getByRole('button',{name:'Retry'})
   assert.equal(await retry.evaluate(b=>document.activeElement===b),true)
   await page.evaluate(()=>{const s=window.boundaryTest;s.game.value=JSON.parse(JSON.stringify(s.game.value))})
   await recovery.getByRole('button',{name:'Feedback'}).click()
   await page.locator('.bug-feedback-dialog textarea').first().waitFor()
   await page.locator('.bug-feedback-dialog header button').click()
   assert.equal(await page.evaluate(()=>window.boundaryTest.attempts),1)
   await retry.click()
   await page.waitForFunction(()=>window.boundaryTest.attempts===2)
   await page.evaluate(()=>{const s=window.boundaryTest;s.fail=false;s.game.value.prompts[0].promptId='two'})
   await page.locator('#recovered').waitFor({state:'attached'})
   assert.equal(await recovery.count(),0)
   for(const url of ['/','/battle','/decks','/cards','/me','/news','/battle/tournaments','/battle/rankings','/tutorial/preview']){
     await page.goto(base+url,{waitUntil:'domcontentloaded'})
     await page.waitForFunction(()=>document.documentElement.lang==='en' && document.querySelector('.site-nav a span')?.textContent==='Home')
     await page.waitForTimeout(400)
     const s=await page.locator('body').innerText()
     assert.deepEqual(s.split('\n').filter(l=>/[一-龥]/.test(l)),[],url+' · '+s.slice(0,220))
     assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),true,url)
   }
   assert.deepEqual(errors,[])
   console.log('PASS',width,count,'rules matched · language retention, blocked storage, 10 routes')
  }catch(e){
   console.log(errors, (await page.locator('body').innerText()).slice(0,480))
   await page.screenshot({path:path.join(out,'site-failure.png')})
   throw e
  }finally{await page.close()}
 }
}finally{await browser?.close();await server.close()}
