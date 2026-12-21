// Run from scripts/verify-l12-director.ps1 after its D-drive storage checks.
import assert from 'node:assert/strict'
import path from 'node:path'
import { createRequire } from 'node:module'
import { createServer } from 'vite'

const { L12_QA_OUT:out, L12_VITE_CACHE_DIR:cache } = process.env
assert.ok(process.env.L12_DIRECTOR_GUARDED === '1' && [out,cache].every(p=>p && path.isAbsolute(p)))
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const root = path.resolve(import.meta.dirname,'..')
const entry = `
import { createApp, h, ref, watch, inject } from 'vue'
import { commentary } from '/src/l12/game/directorVoice.ts'
import { rankingVoice } from '/src/l12/game/useDirectorAudio.ts'
import { useDirectorAudio, useDirectorSequence } from '/src/l12/game/useDirectorAudio.ts'
import { directorMix, directorVideoVolume } from '/src/l12/game/directorMix.ts'
import Mixer from '/src/l12/game/DirectorMixer.vue'
import '/src/l12/game/DirectorConsole.css'
const logs = window.notes = [], tracks = window.tracks = []
window.Audio = class extends Audio { constructor(url) { super(url); tracks.push(this) } }
window.AudioContext = class extends AudioContext {
  constructor(){ super(); window.ctx=this }
  createOscillator(){ logs.push(performance.now()); return super.createOscillator() }
}
const frame = ref({matchId:'A', revision:1, players:[], recentEvents:[{sequence:1,type:'draw'}]})
const scene = ref('play')
const Field = {setup(){
  window.describeRanking=inject(rankingVoice)
  const queue = useDirectorSequence(()=>{})
  watch(()=>frame.value.revision, async ()=>{
    const event = frame.value.recentEvents.at(-1)
    if (event.type!=='combat') return
    const first = queue.reserve(event.sequence-1, 30)
    const hit = queue.reserve(event.sequence, 40)
    window.release = await first.waitUntilGranted()
    const finish = await hit.waitUntilGranted()
    finish()
  })
  return ()=>null
}}
const app = createApp({setup(){
  useDirectorAudio(()=>scene.value, ()=>frame.value, ()=>scene.value==='replay')
  return ()=>[h(Field), h(Mixer)]
}})
window.test = {commentary, scene, frame, directorMix, directorVideoVolume, close:()=>app.unmount(),
  emit(sequence,type,playerCombat) { frame.value={...frame.value, revision:sequence, recentEvents:[{ sequence, type, playerCombat }] } }}
app.mount('#app')
`
const server = await createServer({
  root,configLoader:'runner',cacheDir:cache,server:{host:'127.0.0.1',port:0,hmr:false},
  optimizeDeps:{noDiscovery:true,include:['vue']},
  plugins:[{name:'director-audio-check',
    resolveId(id){ if(id==='/fixture.js') return id },
    load(id){ if(id==='/fixture.js') return entry },
    configureServer(s){ s.middlewares.use((req,res,next)=>{
      if(req.url!=='/audio-test') return next()
      res.setHeader('Content-Type','text/html;charset=utf-8')
      res.end('<div id="app"></div><script type="module" src="/fixture.js"></script>')
    }) },
  }],
})
let browser
try {
  await server.listen()
  const origin='http://127.0.0.1:'+server.httpServer.address().port
  browser=await chromium.launch({channel:process.env.L12_BROWSER_CHANNEL||'chrome',headless:true})
  const page=await browser.newPage({viewport:{width:1200,height:780},serviceWorkers:'block'})
  page.setDefaultTimeout(8000)
  const errors=[]
  page.on('pageerror',e=>errors.push(e.message))
  await page.route('**/*', r=>new URL(r.request().url()).origin===origin ? r.continue() : r.abort())
  await page.goto(origin+'/audio-test')
  await page.locator('.mixer-open').click()
  await page.waitForFunction(()=>ctx.state==='running' && tracks[0].currentTime>0 && tracks[0].volume===.25)
  const count=()=>page.evaluate(()=>notes.length)
  const send=(seq,type)=>page.evaluate(([n,t])=>test.emit(n,t),[seq,type])
  const scene=key=>page.evaluate(k=>test.scene.value=k,key)
  assert.equal(await count(),0)
  await page.getByRole('slider',{name:'总音量'}).fill('50')
  assert.equal(await page.evaluate(()=>test.directorVideoVolume.value),.4)
  assert.equal(await page.evaluate(()=>tracks[0].volume),.125)
  await page.getByRole('button',{name:'完成'}).click()
  await send(2,'draw')
  assert.equal(await count(),1)
  await send(3,'combat')
  await page.waitForFunction(()=>!!window.release)
  assert.equal(await count(),1,'hit must wait for the preceding presentation')
  await page.evaluate(()=>window.release())
  await page.waitForFunction(()=>notes.length===3)
  assert.ok(await page.evaluate(()=>tracks[0].volume<.125),'heavy hit ducks music')
  await page.evaluate(()=>{window.release=null})
  await send(4,'combat')
  await page.waitForFunction(()=>!!window.release)
  await scene('video')
  await page.evaluate(()=>window.release())
  await send(5,'play')
  assert.equal(await count(),3,'no deferred hit or live event during video')
  assert.ok(await page.evaluate(()=>tracks.every(t=>t.paused)))
  await scene('intro')
  const intro=await count()
  await send(6,'combat')
  assert.equal(await count(),intro)
  await scene('replay')
  const replay=await count()
  await send(1,'draw')
  assert.equal(await count(),replay,'rewind seeds a baseline')
  await send(2,'draw')
  assert.equal(await count(),replay+1)
  await page.evaluate(()=>test.emit(3,'effect-result',{outcomeCode:'resolved'}))
  assert.equal(await count(),replay+1,'response alone is not a block')
  await page.evaluate(()=>test.emit(4,'defense',{outcomeCode:'blocked'}))
  assert.equal(await count(),replay+4,'one three-note shield sound')
  await page.evaluate(()=>test.emit(5,'attack-ended',{outcomeCode:'blocked'}))
  assert.equal(await count(),replay+4,'no duplicate shield sound')
  await page.evaluate(()=>{test.directorMix.battleEnabled=false})
  await send(6,'play')
  assert.equal(await count(),replay+4)
  await scene('play')
  await page.evaluate(()=>{tracks[0].currentTime=tracks[0].duration-.5})
  await page.waitForFunction(()=>tracks[1]?.currentTime>0 && tracks[0].paused)
  await scene('rankings')
  await page.waitForFunction(()=>tracks[2]?.currentTime>0 && tracks[1].paused)
  assert.ok(await page.evaluate(()=>tracks[2].src.endsWith('legion12-site.mp3')))
  await page.evaluate(()=>{test.commentary.mode='preview'})
  await scene('standby')
  await page.waitForFunction(()=>test.commentary.last.includes('十二军团'))
  await scene('rankings')
  await page.evaluate(()=>describeRanking({kind:'wins',title:'主宰胜率榜',rows:[{masterName:'杨戬'}]}))
  assert.match(await page.evaluate(()=>test.commentary.last),/杨戬/)
  for(const key of ['video','replay','off']){
    await scene(key)
    assert.equal(await page.evaluate(()=>test.commentary.last),'')
  }
  await page.evaluate(()=>test.close())
  await page.waitForFunction(()=>ctx.state==='closed' && tracks.every(t=>t.paused && !t.hasAttribute('src')))
  await page.reload()
  await page.waitForFunction(()=>window.test)
  assert.equal(await page.evaluate(()=>test.directorMix.master),50)
  assert.deepEqual(errors,[])
  console.log('Director audio browser checks passed')
} finally {
  await browser?.close()
  await server.close()
}
