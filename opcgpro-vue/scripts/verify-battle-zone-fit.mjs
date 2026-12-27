// Exercise the real public zones before Playwright can scroll a clipped button into view.
import assert from 'node:assert/strict'
import { createRequire } from 'node:module'
const { chromium } = createRequire(import.meta.url)(process.env.L12_PLAYWRIGHT || 'playwright')
const base = process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__'
const browser = await chromium.launch({ channel:'msedge', headless:true })
const cases = [
  [320,568],[360,640],[390,844],[400,701],[500,701],[600,800],[768,1024],[480,270],[512,288],[540,300],
  [541,301],[568,320],[844,390],[270,480,'landscape'],[844,390,'portrait'],
  [1280,720,'desktop'],[1600,900,'desktop'],[2560,1080,'desktop']
]
async function verify([width,height,mode='auto']) {
  const mobile = mode !== 'desktop'
  const page = await browser.newPage({viewport:{width,height},isMobile:mobile,hasTouch:mobile})
  page.setDefaultTimeout(8500)
  try {
    if(mobile) await page.addInitScript(value => localStorage.setItem('l12-battle-orientation-v1',value),mode)
    await page.goto(base+'?canvas=1&field=full&rankedClock=1&trials=2&myTrials=1&markers=5&hand=8&morale=8&active=5&action-fixture=1'+(mobile?'&mobile=1':''),{waitUntil:'domcontentloaded'})
    await page.locator('.my-half .relic-zone > .card-tile').waitFor()
    const check = async (selector,count,points=true) => {
      const nodes=page.locator(selector)
      assert.equal(await nodes.count(),count,selector)
      const failures=await nodes.evaluateAll((nodes,points)=>nodes.flatMap(el=>{
        const b=el.getBoundingClientRect()
        const hit=(x,y)=>el.contains(document.elementFromPoint(b.x+x*b.width,b.y+y*b.height))
        if(!b.width || !b.height || !hit(.5,.5))return ['center']
        if(el.matches('.relic-zone > .card-tile')){
          const w=el.offsetWidth,h=el.offsetHeight
          if(Math.abs(w*7/5-h)>1.25)return ['relic ratio']
          const rotated=el.classList.contains('tapped')
          // Logical dimensions remain independent of the outer viewport transform.
          const z=el.parentElement
          if((rotated?h:w)>z.clientWidth+1||(rotated?w:h)>z.clientHeight+1)return ['relic content box']
        }
        for(let parent=el.parentElement;parent;parent=parent.parentElement){
          const style=getComputedStyle(parent),r=parent.getBoundingClientRect()
          if((style.overflowX!=='visible'&&(b.left<r.left-1||b.right>r.right+1))||
             (style.overflowY!=='visible'&&(b.top<r.top-1||b.bottom>r.bottom+1)))return [parent.className]
        }
        if(points&&![.22,.78].every(x=>[.22,.78].every(y=>hit(x,y))))return ['edge']
        return []
      }),points)
      assert.deepEqual(failures,[],selector+' '+JSON.stringify(failures))
    }
    await page.waitForTimeout(360)
    await check('.relic-zone > .card-tile',2)
    await check('.mini-master',2,false)
    if(mobile&&height>width&&mode==='auto'){
      const gaps=await page.locator('.my-half').evaluate(half=>{
        const box=s=>half.querySelector(s).getBoundingClientRect()
        const gap=(a,b)=>box(b).top-box(a).bottom
        return [gap('.master-name','.relic-zone .card-tile'),gap('.pile','.graveyard'),
          gap('.formation-slot .card-tile','.formation-slot:nth-child(4) .card-tile')]
      })
      assert(gaps.every(n=>n>=0),'overlapping labels or rows '+gaps)
    }
    if(width===480)await check('.l12-actions button:visible',1)
    if(!mobile){
      await check('.opponent-half .trial-card',2)
      await check('.master-marker-track .canopic-orb',10)
      const [diameter,gap]=await page.locator('.my-half .canopic-orb .l12-round-card-image').evaluateAll(nodes=>{
        const [a,b]=nodes.map(el=>el.getBoundingClientRect())
        return [a.width,b.left-a.right]
      })
      assert(diameter>=28&&gap>=9,'marker spacing '+[diameter,gap])
      const trial=page.locator('.opponent-half .trial-card').nth(1)
      const title=await trial.getAttribute('title')
      const box=await trial.boundingBox()
      await page.mouse.click(box.x+box.width/2,box.y+box.height/2)
      await page.locator('.left-rail').getByText(title,{exact:true}).first().waitFor()
    }
    await page.evaluate(()=>{
      const g=window.__l12State.game
      for(const pl of g.players){
        pl.relic.tapped=true;pl.relic.cost=10;pl.relic.hasPrintedCost=true
        pl.extraRelics=[{...pl.relic,instanceId:'retained-'+pl.playerIndex,tapped:false}]
      }
      g.revision++
    })
    await page.locator('.my-half .relic-zone .card-tile.tapped').waitFor()
    await page.waitForTimeout(400)
    await check('.relic-zone > .card-tile.tapped',2)
    const costs=page.locator('.relic-zone > .card-tile .card-cost')
    assert.equal(await costs.count(),2)
    assert(await costs.evaluateAll(nodes=>nodes.every(el=>el.scrollWidth<=el.clientWidth+1&&el.scrollHeight<=el.clientHeight+1)),'relic cost overflows')
    const under=page.locator('.retained-relic')
    assert.equal(await under.count(),2)
    assert(await under.evaluateAll(nodes=>nodes.every(el=>{
      const b=el.getBoundingClientRect()
      for(let y=b.top+1;y<b.bottom;y+=2)for(let x=b.left+1;x<b.right;x+=2){
        if(el.contains(document.elementFromPoint(x,y)))return true
      }
      return false
    })),'retained relic has no exposed hit area')
    console.log('PASS',width,height,mode)
  }finally{await page.close()}
}
try {
  const failures=[]
  for(const sample of cases){
    try{await verify(sample)}
    catch(e){console.error(sample,e.message.slice(0,240));failures.push(sample)}
  }
  assert.deepEqual(failures,[])
}finally{await browser.close()}
