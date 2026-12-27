// Run against scripts/preview-l12-battle-layout.mjs with local card assets.
// Real pointer events and recipient projections only. No external requests.
import assert from 'node:assert/strict'
import { existsSync } from 'node:fs'
import path from 'node:path'
import { chromium } from 'playwright'

const base = new URL(process.argv[2] || 'http://127.0.0.1:5174/__l12_battle_preview__')
assert.equal(base.hostname, '127.0.0.1')
const root = process.env.L12_CARD_ASSET_ROOT
assert(root && existsSync(path.join(root,'card-assets.manifest.json')))
const out = process.env.L12_DETAIL_OUT
const browser = await chromium.launch({channel:'msedge', headless:true})
const sizes=[[1160,720],[1199,674],[1280,400],[1280,720],[1366,768],[1440,900],[1600,900],[1920,1080],[2560,1080],[3840,2160]]
// Four legal ladder displays (none, tier, highest with rank, placement
// with rank) × optional master title for each player, plus six visual cases.
const examples=['sample','seven','tier','solo','none','offline']
const shapes=Array.from({length:64},(_,i)=>[Math.floor(i/8),i%8])
const contexts=[[1280,720,'gm'],[1280,720,'doubleDragon'],[1280,720,'deity'],[1600,900,'referee'],...sizes.map(([w,h])=>[w,h,'table'])]
const errors=[]
let passed=0
try {
for(const [width,height,mode] of contexts) {
  const page=await browser.newPage({viewport:{width,height}})
  page.setDefaultTimeout(7000)
  page.on('pageerror',e=>errors.push([width,'runtime',e.message]))
  await page.route('**/*', r=>{
    const u = new URL(r.request().url())
    if (/^\/card-assets\/(card-assets\.manifest\.json|cards\/[\w./-]+)$/.test(u.pathname)) {
      const file = path.join(root,u.pathname.slice(13))
      if (existsSync(file)) return r.fulfill({path:file})
    }
    return u.origin===base.origin && !u.pathname.startsWith('/api/') ? r.continue() : r.abort()
  })
  await page.goto(base+'?canvas=1&field=full&rankedClock=1&active=5&morale=8&'+mode+'=1',{waitUntil:'domcontentloaded'})
  const panel=page.locator('.right-rail .player-panel')
  await panel.waitFor()
  if(['doubleDragon','deity'].includes(mode))await page.evaluate(kind=>{
    const g=window.__l12State.game
    const seats=kind==='doubleDragon'?[0,1,0,1]:[0,1,1]
    for(let i=2;i<seats.length;i++){
      const pl=JSON.parse(JSON.stringify(g.players[seats[i]]))
      pl.playerIndex=i
      pl.hand=[]
      g.players.push(pl)
    }
    if(kind==='doubleDragon')for(const pl of g.players)pl.field.forEach(row=>row.push(null))
    g.variant={variantId:kind,seats,cities:seats.map(()=>null),armor:[[],[]],sharedAvailable:true}
    g.revision++
  },mode)
  for(const scenario of [...examples,...shapes,'sync']){
    const id=[width,height,...(mode==='table'?[]:[mode]),scenario].join('-')
    const expected=await page.evaluate(k=>{
      const s=window.__l12State,g=s.game
      g.players[1].name='最速吕布哥'
      g.players[0].name=k==='seven'?'测试超长昵称末尾第十二个字':'Ginger'
      const badges=g.players.map((p,i)=>({
        playerIndex:p.playerIndex,rank:i?1:13,highestTier:true,tier:'守望天王',
        placementTitle:i?'始乱者':'守望天王',masterTitle:i?'最强嫦娥':''
      }))
      if(k==='seven'||k==='offline')for(const b of badges) {
        b.masterTitle='最强银臂努阿达'
        b.placementTitle='七字阵营荣耀者'
        b.rank=12345
      }
      if(k==='tier')for(const b of badges){b.highestTier=false;b.placementTitle='';b.masterTitle=''}
      if(k==='solo')badges.splice(0,1)
      if(Array.isArray(k)) {
        for(const [i,b] of badges.entries()){
          const type=k[i]%4
          b.tier=type===0?'':type===1?'定级 1/5':'秩序天冠'
          b.highestTier=type>=2
          if(type<2)b.rank=null
          b.placementTitle=type===3?'七字阵营荣耀者':''
          b.masterTitle=k[i]>=4?'最强银臂努阿达':''
        }
      }
      g.players.slice(0,2).forEach((p,i)=>{
        p.handCount=Array.isArray(k)?[0,10,16][k[i]%3]:6
      })
      g.playerBadges=k==='none'?[]:badges
      for(const p of s.rankedClock?.players||[])p.connected=k!=='offline'
      const status=k==='sync'?(s.spectating?'记录快照':'状态同步中'):k==='offline'?'已断开':'在线'
      if(k==='sync'){
        for(const p of s.rankedClock?.players||[])delete p.connected
        for(const p of s.room?.players||[])delete p.connected
      }
      g.revision++
      return g.players.slice(0,2).reverse().map(p=>{
        const b=g.playerBadges.find(x=>x.playerIndex===p.playerIndex)
        return {name:p.name,hand:String(p.handCount),rank:b?.highestTier?b.rank+'名':'',
          tier:b?.placementTitle||b?.tier||'',master:b?.masterTitle||'',status}
      })
    },scenario)
    if(typeof scenario==='string')await page.waitForTimeout(160)
    const rows=await panel.evaluate((root,expected)=>{
      const rect=e=>{const {left,top,right,bottom,width,height}=e.getBoundingClientRect();return {left,top,right,bottom,width,height}}
      const bounds=rect(root)
      return [...root.querySelectorAll('.battle-player-identity')].map((e,index)=>{
        const box=rect(e),name=rect(e.querySelector('strong')),hand=rect(e.querySelector('.identity-hand'))
        const fields=[...e.querySelectorAll('header b,header strong,.identity-hand,.identity-rank-row,.identity-connection-row dd,.ranked-identity-badge')]
        const issues=[]
        const text=s=>e.querySelector(s)?.textContent.trim()||''
        const actual={name:e.querySelector('strong')?.title,hand:text('.identity-hand'),rank:text('.identity-rank-row dd'),
          tier:text('.identity-tier-row dd .ranked-identity-badge>span'),master:text('.identity-master-title-row dd .ranked-identity-badge>span'),
          status:text('.connection-state')}
        if(JSON.stringify(actual)!==JSON.stringify(expected[index]))issues.push(['facts',actual,expected[index]])
        if(!e.querySelector('.identity-hand svg')?.getBoundingClientRect().width)issues.push('missing hand icon')
        if(box.left<bounds.left-1||box.right>bounds.right+1)issues.push('horizontal overflow')
        for(const [i,el] of fields.entries()){
          const r=rect(el)
          if(r.left<box.left-1||r.right>box.right+1||r.top<box.top-1||r.bottom>box.bottom+1||r.height<1||r.width<1)
            issues.push(['outside',el.textContent])
          if(el.matches('.ranked-identity-badge,.identity-rank-row,.identity-hand,.identity-connection-row dd')){
            const label=el.querySelector('span,dd')||el
            const range=document.createRange()
            range.selectNodeContents(label)
            if(label.scrollWidth>label.clientWidth+1||el.scrollWidth>el.clientWidth+1||
               (!el.matches('.identity-hand,.connection-state')&&range.getClientRects().length!==1))
              issues.push(['title wrapped',el.textContent])
          }
          for(const other of fields.slice(0,i)){
            const x=rect(other)
            if(x.left<r.right-1&&x.right>r.left+1&&x.top<r.bottom-1&&x.bottom>r.top+1)issues.push(['overlap',el.textContent,other.textContent])
          }
        }
        if(box.bottom>bounds.bottom+1||box.top<bounds.top-1||e.scrollWidth>e.clientWidth+1)issues.push('panel overflow')
        return {issues,box,name,hand,titles:[...e.querySelectorAll('.ranked-identity-badge>span')].map(el=>el.textContent)}
      })
    },expected)
    if(out&&typeof scenario==='string'){
      await panel.screenshot({path:path.join(out,id+'.png')})
      if(width===1600||scenario==='seven'&&height===400)await page.screenshot({path:path.join(out,id+'-full.jpg'),quality:90})
    }
    const [a,b]=rows
    if(rows.length!==2||rows.some(r=>r.issues.length)||Math.abs(a.name.left-b.name.left)>1||
       Math.abs(a.hand.right-b.hand.right)>1||Math.abs(a.box.height-b.box.height)>1||
       Math.abs(a.name.top-a.box.top-b.name.top+b.box.top)>1||
       scenario==='seven'&&!rows.every(r=>r.titles.length===2&&r.titles.every(t=>t.length===7))) {
      errors.push(id);console.error('FAIL',id,JSON.stringify(rows))
    } else {passed++;console.log('PASS',id)}
  }
  await page.close()
}
console.log('Player identities passed',passed,'failed',errors.length)
assert.equal(passed,contexts.length*(examples.length+shapes.length+1))
assert.deepEqual(errors,[])
} finally {await browser.close()}
