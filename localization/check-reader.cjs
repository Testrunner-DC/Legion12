const {chromium}=require(process.env.L12_PLAYWRIGHT||require.resolve('playwright', { paths: [require('node:path').resolve(__dirname, '../opcgpro-vue')] }))
const assert=require('node:assert/strict')
const {pathToFileURL}=require('node:url')
const out=process.argv[2]
;(async()=>{
 const b=await chromium.launch({headless:true,channel:'msedge'})
 try{
 const p=await b.newPage({viewport:{width:1440,height:920}}),errors=[]
 p.on('pageerror',e=>errors.push(e.message))
 await p.goto(pathToFileURL(out+'/edition/L12.html').href)
 p.setDefaultTimeout(3000)
 assert.deepEqual(errors,[])
 const n=async k=>assert.equal(await p.locator('#top b').innerText(),String(k))
 await n(329)
 await p.screenshot({path:out+'/reader.png'})
 const q=s=>p.fill('#search',s)
 await p.selectOption('#faction','通用');await n(60)
 await q('中立');await n(0);await q('Neutral');await n(0)
 await q('S01-00C1');await n(1)
 assert.ok((await p.innerText('#list')).includes('Cost Card: General'))
 await p.click('#reset');await p.selectOption('#origin','版本差异');await n(28)
 await p.selectOption('#origin','专家改译');await n(5)
 await p.click('#reset');await q('S01-0105');await n(1)
 await p.locator('article .jump').first().click()
 assert.equal(await p.innerText('.id'),'S01-0106')
 await p.click('#top button');await n(1)
 assert.equal(await p.innerText('.id'),'S01-0105')
 await q('S01-DS03');assert.ok((await p.innerText('section[lang=zh]')).includes('位移'))
 await q('Lyu Bu');await n(1)
 await p.click('#reset');await p.click('#views button:last-child');await n(261)
 await q('重置');assert.ok(Number(await p.innerText('#top b'))>=2)
 await p.click('#views button:first-child')
 for(const width of [1440,912,844,390,320]){
   await p.setViewportSize({width,height:850})
   const result=await p.evaluate(()=>{
     const bad=[]
     for(const k of ['all','zh','en','ja']){
       lang=k
       for(const r of rows.concat(terms)){
         const a=draw(r);$('list').append(a)
         if(a.scrollWidth>a.clientWidth+1||[...a.querySelectorAll('section,.meta')].some(v=>v.scrollWidth>v.clientWidth+1)||a.innerText.includes('{#')||/中立|Neutral|Universal/i.test(a.innerText)) bad.push([k,r.id||r.zh])
         a.remove()
       }
     }
     lang='all';render()
     if(document.documentElement.scrollWidth>innerWidth)bad.push('body')
     return bad
   })
   assert.deepEqual(result.slice(0,9),[])
   if(width===390)await p.screenshot({path:out+'/mobile.png'})
   console.log(width,'pass')
 }
 assert.deepEqual(errors,[])
 } finally {await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
