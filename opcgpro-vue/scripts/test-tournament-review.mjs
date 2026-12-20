import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
const code = readFileSync(new URL('../src/l12/site/tournamentReview.ts',import.meta.url),'utf8')
const js = ts.transpileModule(code,{compilerOptions:{module:ts.ModuleKind.ESNext,target:ts.ScriptTarget.ES2022}}).outputText
const { coverage, rankText, share, summary, awardFor, draw, exchange, standardOpening } =
  await import('data:text/javascript;base64,'+Buffer.from(js).toString('base64'))

const players = Array.from({length:64},(_,i)=>({ advanced:i<8, cards: i===7 || i>=54 ? undefined : i<5 || (i>=8 && i<17) ? ['X','X'] : [] }))
const sample = coverage(64,8,players,'X')
assert.deepEqual(sample, {overall:'53/64 · 82.8%', cut:'7/8 · 87.5%', other:'9/46 · 19.6%',
  conversion:'5/14 · 35.7%',presence:'5/7 · 71.4%',range:[5,6,8]})
const rounds = [{matches:Array.from({length:157},(_,i)=>({status:'completed',result:['draw','player-a','player-b'][i%3]}))}]
rounds[0].matches.push({status:'completed',result:'bye'},{status:'waiting',result:'player-a'})
assert.deepEqual(summary({participants:players,rounds}),{players:64,played:157,published:0,cut:0})
assert.equal(share(0,0),'无数据')
assert.equal(coverage(0,0,[],'X').range,null)
players[0].cards = undefined
assert.deepEqual(coverage(64,8,players,'X').range,[4,6,8])
console.log('PASS V12 64 participants, 157 settled matches',JSON.stringify(sample))
const list = {masterId:'S02-03M1',cardIds:['S02-0305','S02-0301', ...Array.from({length:38},(_,i)=>'card-'+(i%12))],moraleIds:['M'],specialIds:['S']}
const p = {name:'P',finish:{stage:'final',finalRank:1},awardList:list}
const data = {status:'completed',registrationVisibility:'public',rules:{deckVisibility:'after'},participants:[p,{name:'Q'},{status:'waitlisted'}],
  rounds:[{matches:['bye','player-a','player-b','draw','double-no-show','no-show-b'].map(result=>({status:'completed',result}))}]}
assert.equal(rankText({stage:'pending',finalRank:1}),'名次未定')
assert.equal(rankText({stage:'eliminated',round:2}),'第 2 轮止步')
assert.equal(awardFor(data,p),list)
assert.deepEqual(summary(data),{players:2,played:3,published:1,cut:0})
for (const change of [{registrationVisibility:'staff'},{status:'running'},{rules:{deckVisibility:'private'}},{participants:[]}]){
  assert.equal(awardFor({...data,...change},p),undefined)
}
for (const change of [{finish:{stage:'pending'}},{finish:{stage:'final',finalRank:4}},{finish:{stage:'final',finalRank:1,exit:'removed'}},{awardList:undefined}]) {
  const person = {...p,...change}
  assert.equal(awardFor({...data,participants:[person]},person),undefined)
}
assert.equal(awardFor(data,{...p,deck:list}),undefined)
const withdrawn={...data,participants:[{...p,awardList:undefined},{name:'Q'}]}
assert.deepEqual(summary(withdrawn),{players:2,played:3,published:0,cut:0})
console.log('PASS E04-E07 pending, private, unconfirmed, revoked, excluded, byes and denominator')
const original = JSON.stringify(list)
assert.equal(standardOpening('现行规则'),true)
assert.equal(standardOpening('未知模式'),false)
assert.throws(()=>draw({...list,cardIds:[]},false,false))
let cases = 0
for (const ring of [false,true]) for(const hammer of [false,true]) {
  const deal = draw(list,ring,hammer,()=>0.375)
  assert.equal(deal.hand.length,ring?4:6)
  if(hammer) assert.equal(deal.hand[0],'S02-0301')
  if(ring) assert.equal(deal.relic,'S02-0305')
  assert.throws(()=>exchange(deal,[0,0]))
  assert.throws(()=>exchange(deal,[deal.hand.length]))
  for(let mask=0;mask<2**deal.hand.length;mask++) {
    const choices=deal.hand.flatMap((_,i)=>mask & 1<<i ? [i] : [])
    const result=exchange(deal,choices)
    assert.equal(result.hand.length,deal.hand.length)
    assert.deepEqual(result.hand,[...deal.hand.filter((_,i)=>!choices.includes(i)),...deal.library.slice(0,choices.length)])
    assert.deepEqual([...result.hand,...result.library,...(result.relic?[result.relic]:[])].sort(),[...list.cardIds].sort())
    assert.throws(()=>exchange(result,[]))
    cases++
  }
}
assert.equal(JSON.stringify(list),original)
console.log('PASS E08',cases,'selection sets, optional ring/hammer, original list unchanged')
