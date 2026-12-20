// Standalone local fixture. Use L12GeneratedStorage.ps1 and Assert-L12GeneratedPath
// for L12_QA_OUT, L12_VITE_CACHE_DIR and TEMP before enabling the guard.
import assert from 'node:assert/strict'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'

const { L12_QA_OUT:out, L12_VITE_CACHE_DIR:cache } = process.env
assert.ok(process.env.L12_DIRECTOR_GUARDED === '1' && [out,cache].every(p=>p && path.isAbsolute(p)))
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const root = path.resolve(import.meta.dirname,'..')
const entry = `
import { createApp,h,reactive } from 'vue'
import { directorClips } from '/src/l12/game/directorMedia.ts'
import DirectorIntermission from '/src/l12/game/DirectorIntermission.vue'
const state = window.fixture = reactive({ index:0, muted:false, clean:false, health:null })
const app = createApp({ render:()=>h(DirectorIntermission,{
  context:'十二军团邀请赛 · 第 3 轮',clean:state.clean,clip:directorClips[state.index],next:directorClips[1-state.index],muted:state.muted,
  onAdvance:()=>state.index=1-state.index,'onUpdate:muted':v=>state.muted=v,onHealth:v=>state.health=v,
}) })
window.closeFixture=()=>app.unmount()
app.mount('#app')
`
process.env.VITE_DIRECTOR_PROMO_URL = '/sample.webm'
process.env.VITE_DIRECTOR_TUTORIAL_URL = ''
const server=await createServer({
  root,configLoader:'runner',cacheDir:cache,server:{host:'127.0.0.1',port:0,hmr:false},
  optimizeDeps:{noDiscovery:true,include:['vue']},
  plugins:[{ name:'director-media-check',
    resolveId(id){ if(id==='/fixture.js') return id },
    load(id){ if(id==='/fixture.js') return entry },
    configureServer(s){ s.middlewares.use((req,res,next)=>{
      if(req.url!=='/media-test') return next()
      res.setHeader('Content-Type','text/html;charset=utf-8')
      res.end('<style>body{margin:0}#app{height:100vh}</style><div id="app"></div><script type="module" src="/fixture.js"></script>')
    }) },
  }],
})
let browser
try {
  await server.listen()
  const origin='http://127.0.0.1:'+server.httpServer.address().port
  browser=await chromium.launch({channel:process.env.L12_BROWSER_CHANNEL||'chrome',headless:true})
  const page=await browser.newPage({viewport:{width:1280,height:720},serviceWorkers:'block'})
  page.setDefaultTimeout(8500)
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  // Generate a short synthetic clip in memory. Never fetch a production media file.
  const sample=Buffer.from(await page.evaluate(async()=>{
    const canvas=document.createElement('canvas')
    canvas.width=640
    canvas.height=360
    const ctx=canvas.getContext('2d')
    const stream=canvas.captureStream(24)
    const recorder=new MediaRecorder(stream,{mimeType:'video/webm'})
    const data=new Promise(resolve=>recorder.ondataavailable=event=>resolve(event.data))
    recorder.start()
    for(let i=0;i<50;i++){
      ctx.fillStyle='#15262e'
      ctx.fillRect(0,0,640,360)
      ctx.fillStyle='#e4c38f'
      ctx.fillRect(80,220,480*i/50,3)
      ctx.font='24px sans-serif'
      ctx.fillText('十二军团  /  本地播放测试',80,180)
      await new Promise(resolve=>setTimeout(resolve,40))
    }
    recorder.stop()
    stream.getTracks().forEach(t=>t.stop())
    return Array.from(new Uint8Array(await (await data).arrayBuffer()))
  }))
  let failure=false
  await page.route('**/*', r=>{
    const url=new URL(r.request().url())
    if (url.origin==='https://player.bilibili.com') return r.fulfill({contentType:'text/html',body:'<body>Mock player</body>'})
    if (url.origin!==origin) return r.abort()
    if (url.pathname==='/sample.webm') return failure?r.abort():r.fulfill({contentType:'video/webm',body:sample})
    return r.continue()
  })
  const state=name=>page.waitForSelector('.intermission[data-status="'+name+'"]')
  const button=name=>page.getByRole('button',{name,exact:true}).click()
  const health=()=>page.evaluate(()=>window.fixture.health)
  await page.goto(origin+'/media-test')
  await state('playing')
  assert.equal((await health()).source,'direct')
  assert.equal(await page.locator('video').evaluate(v=>v.muted),false)
  await page.waitForFunction(()=>document.querySelector('video').volume>.8)
  await page.screenshot({path:path.join(out,'direct.jpg')})
  await button('静音')
  assert.equal(await page.locator('video').evaluate(v=>v.muted && v.currentTime>0),true)
  await button('开启声音')
  await page.getByRole('slider').fill('0.4')
  await page.waitForFunction(()=>document.querySelector('video').volume<=.4)
  await state('embedded') // Real native ended event. No fake timer or manual skip.
  assert.equal((await health()).source,'bilibili')
  assert.match((await health()).label,/音画待核.*按片长切换.*4:3[12]/)
  await page.evaluate(()=>window.dispatchEvent(new Event('offline')))
  await state('unavailable')
  assert.equal(await page.locator('iframe').count(),0)
  await button('重载本片')
  await state('embedded')
  await page.evaluate(async()=>{(await import('/src/l12/game/directorMix.ts')).directorMix.master=0})
  await page.waitForSelector('iframe[src*="muted=1"]')
  await state('embedded')
  assert.match((await health()).label,/混音台静音/)
  await page.evaluate(async()=>{(await import('/src/l12/game/directorMix.ts')).directorMix.master=100})
  await page.waitForSelector('iframe[src*="muted=0"]')
  await state('embedded')
  assert.match(await page.locator('iframe').getAttribute('src'),/BV1g8kpzgEY3.*muted=0/)
  await button('静音重播')
  await state('embedded')
  assert.match(await page.locator('iframe').getAttribute('src'),/muted=1/)
  await button('有声重播')
  await state('embedded')
  await page.evaluate(()=>{
    const play=HTMLMediaElement.prototype.play
    window.deny='sound'
    HTMLMediaElement.prototype.play=function(){
      if(window.deny==='all'||(window.deny==='sound'&&!this.muted))
        return Promise.reject(new DOMException('gesture','NotAllowedError'))
      return play.call(this)
    }
  })
  await button('切换至宣传片')
  await state('playing')
  assert.equal(await page.evaluate(()=>window.fixture.muted),true)
  await page.evaluate(()=>{ window.deny='all' })
  await button('重载本片')
  await state('blocked')
  await page.evaluate(()=>{window.fixture.clean=true})
  await page.waitForSelector('.break-controls',{state:'detached'})
  assert.equal(await page.locator('.intermission button').count(),0)
  assert.equal(await page.locator('.break-standby span').innerText(),'场间休息')
  assert.match((await health()).label,/自动播放受限/)
  await page.screenshot({path:path.join(out,'blocked.jpg')})
  await page.evaluate(()=>{window.fixture.clean=false})
  await page.evaluate(()=>{ window.deny='' })
  await button('恢复播放')
  await state('playing')
  await page.locator('video').evaluate(v=>v.pause())
  await state('buffering')
  await button('恢复播放')
  await state('playing')
  await page.clock.install()
  await page.locator('video').evaluate(v=>v.pause())
  await state('buffering')
  await page.clock.fastForward(16000)
  await state('unavailable')
  await page.clock.fastForward(8100)
  await state('embedded')
  failure=true
  await page.clock.fastForward(273000)
  await state('unavailable')
  failure=false
  await button('重载本片')
  await state('playing')
  await page.evaluate(()=>{window.fixture.clean=true})
  assert.equal(await page.locator('.break-controls').count(),0)
  await page.evaluate(()=>{window.oldPlayer=document.querySelector('video'); window.closeFixture()})
  assert.equal(await page.evaluate(()=>window.oldPlayer.paused&&!window.oldPlayer.hasAttribute('src')),true)
  await page.clock.fastForward(300000)
  assert.equal(await page.evaluate(()=>window.fixture.index),0)
  assert.deepEqual(errors,[])
  console.log('Director intermission browser checks passed')
} finally {
  await browser?.close()
  await server.close()
}
