import assert from 'node:assert/strict'
import { createServer } from 'vite'
import vue from '@vitejs/plugin-vue'
import { chromium } from 'playwright'

const fixture = `
import {createApp, h, reactive, ref} from 'vue'
import Board from '/src/l12/game/GameBoard.vue'
import '/src/style.css'
import '/src/l12/motion.css'
import '/src/l12/site/uiSystem.css'
import '/src/l12/mobileViewport.css'
import {useLandscapeViewport} from '/src/l12/mobileViewport'
const legion = instanceId => ({instanceId, cardId:'S01-0101', name:'同名军团', cardType:'legion', faction:'tianting', cost:1, baseTroops:4000, troops:4000, tapped:false, traits:[], abilities:[]})
const players = [0,1].map(i=>({
  playerIndex:i,name:'玩家'+i,faction:'tianting',deckName:'测试',
  master:{masterId:'S03-01M1',masterName:'哪吒',hp:9,maxHp:9,abilities:[]},
  libraryCount:40,hand:[],handCount:0,morale:[],graveyard:[],mulliganDone:true,
  field:[i ? [legion('a'),legion('b'),null] : [null,null,null],[null,null,null]]
}))
const game = reactive({players,matchId:'distribution',roomCode:'test',revision:1,you:0,activePlayer:0,firstPlayer:0,
  initiativeRolls:[4,1],diceWinner:0,stateHash:'fixture',phase:'Main',round:2,turnSerial:3,disasterMode:'none',disasterValue:0,prompts:[],effectStack:[],recentEvents:[],legalAttackTargets:{}})
window.step = (kind, allocations) => {
  const data = {choiceMode:'board-target'}
  if (allocations != null) Object.assign(data, {damagePerPortion:'1000',portions:kind==='card'?'4':'6',allocations})
  game.prompts = kind ? [{promptId:'p'+(++game.revision),playerIndex:0,kind,validChoices:['a','b'],minChoose:1,maxChoose:1,
    text:'分配伤害',choiceLabels:{},data}] : []
}
window.step('card','a|a')
createApp({setup(){
  useLandscapeViewport(ref(true),ref(true))
  return ()=>h('div',{class:'game-page'},[h(Board,{game})])
}}).mount('#host')
`
const server = await createServer({
  configFile:false, cacheDir:process.env.L12_ORB_CACHE,
  resolve:{alias:{'@':process.cwd().replaceAll('\\','/')+'/src'}},
  plugins:[vue(),{name:'damage-preview-fixture',
    configureServer(s) {
      s.middlewares.use('/fixture',(_,res)=>{
        res.setHeader('Content-Type','text/html')
        res.end('<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><div id="app"><div id="host" class="l12-landscape-surface" data-l12-landscape-canvas></div><div id="l12-landscape-teleports"></div></div><script type="module" src="/battle.js"></script>')
      })
    },
    resolveId(id){if(id==='/battle.js')return id},
    load(id){if(id==='/battle.js')return fixture},
  }],server:{host:'127.0.0.1',port:0,hmr:false},
})
let browser
try {
  await server.listen()
  browser = await chromium.launch({headless:true, executablePath:process.env.L12_CHROMIUM_EXECUTABLE || undefined})
  const base=server.resolvedUrls.local[0]
  for(const [width,height] of [[1600,950],[1280,720],[568,320],[667,375],[844,390],[320,568],[390,844]]){
    const mobile=width<1000
    const page=await browser.newPage({viewport:{width,height},isMobile:mobile,hasTouch:mobile})
    page.setDefaultTimeout(7000)
    const errors=[]
    page.on('pageerror',e=>{if(!errors.length) console.error(e.stack?.slice(0,420));errors.push(e.message)})
    await page.route('**/*',r=>r.request().url().startsWith(base)?r.continue():r.abort())
    await page.goto(base+'fixture')
    const slot=i=>page.locator('.formation-slot[data-tutorial-player-index="1"][data-tutorial-row="0"][data-tutorial-slot="'+i+'"]')
    const choose=async i=>mobile?slot(i).tap():slot(i).click()
    const panel=page.locator('.damage-decision')
    const confirm=panel.getByRole('button',{name:'确认分配 1000'})
    const check=async(a,b,remaining,selected=-1)=>{
      await panel.waitFor()
      assert.equal(await panel.evaluate(el=>el.classList.contains('target-docked')),!mobile)
      assert.equal(await confirm.isEnabled(),selected>=0)
      const status=panel.locator('.distribution-summary')
      assert.ok((await status.innerText()).includes('剩余 '+remaining))
      assert.deepEqual(await status.locator('progress').evaluate(el=>[el.value,el.max]),[a+b,a+b+remaining])
      assert.ok(await status.evaluate(el=>el.scrollWidth<=el.clientWidth+1),'progress must fit')
      assert.equal(await page.locator('.damage-preview').count(),Number(!!a)+Number(!!b))
      for(const [i,amount] of [a,b].entries()){
        const badge=slot(i).locator('.damage-preview')
        if(amount){
          await badge.waitFor()
          const copy=i!==selected?'已分配'+amount:amount===1000?'本次1000':'本次+1000共'+amount
          assert.equal((await badge.textContent()).replace(/\s/g,''),copy)
          assert.equal(await slot(i).getAttribute('aria-pressed'),String(i===selected))
          assert.ok(await badge.evaluate(el=>{
            const power=el.closest('.formation-slot').querySelector('.card-power').getBoundingClientRect()
            const info=el.getBoundingClientRect()
            return info.bottom<=power.top+1 || info.right<=power.left+1 || info.left>=power.right-1 || info.top>=power.bottom-1
          }),'damage must leave printed battlefield strength visible')
          assert.ok(await badge.evaluate(el=>getComputedStyle(el).pointerEvents==='none' && el.scrollWidth<=el.clientWidth+1))
        }else assert.equal(await badge.count(),0)
      }
    }
    await check(2000,0,2000)
    await choose(0)
    await check(3000,0,1000,0)
    await choose(1)
    await check(2000,1000,1000,1)
    await panel.getByRole('button',{name:'最小化'}).click()
    assert.equal(await page.locator('.damage-preview').count(),0)
    await choose(0)
    await page.getByRole('button',{name:/恢复分配/}).click()
    await check(2000,1000,1000,1)
    if(process.env.L12_CAPTURE_ROOT) await page.screenshot({path:process.env.L12_CAPTURE_ROOT+'/preview-'+width+'.png'})
    await choose(1)
    await check(2000,0,2000)
    await choose(0)
    await page.evaluate(()=>window.step('card','a|a|a'))
    await check(3000,0,1000)
    await page.evaluate(()=>window.step('active-target','a|a|b|a|b'))
    await check(3000,2000,1000)
    await choose(1)
    await check(3000,3000,0,1)
    await page.evaluate(()=>window.step('active-target',null))
    assert.equal(await page.locator('.damage-preview').count(),0)
    await page.evaluate(()=>window.step(null))
    assert.equal(await page.locator('.damage-preview').count(),0)
    assert.deepEqual(errors,[])
    console.log('PASS',width,mobile?'mobile':'desktop','repeat, split, deselect, next prompt, ordinary targets, cleanup')
    await page.close()
  }
}finally{await browser?.close();await server.close()}
