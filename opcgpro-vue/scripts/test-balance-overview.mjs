import './test-balance-lab.mjs'
import assert from 'node:assert/strict'
import { appliedBalance, balanceDates, emptyReason, summarize, verifyBalance, publishedWindow } from '../src/l12/site/balanceOverview.ts'
const scope={minimumSample:10,effectVersion:'current',excludeOutcomes:''}
const card={cardId:'focus',sampleSize:70,wins:44,gihSamples:35,gnsSamples:35,unknownHandSamples:0,notStartedSamples:0,
  inHandWinRateDelta:12/35,interval:{low:.023,high:.595},players:40,known:70,peak:3,compared:0,carried:0}
const data={environment:{matches:120,samples:240,firstWins:82,firstSamples:120,identifiedMasters:240},
  versionScope:{appliedEffectVersion:'v',environment:{matches:120,samples:240}},outcomes:{selected:120,excluded:''},
  minimum:30,masters:[{masterId:'A',samples:70,wins:44,players:40,known:70,peak:3},{masterId:'B',samples:50,wins:16},
    {masterId:'C',samples:2,wins:2},{masterId:'D',samples:118,wins:58}],
  matchups:[['A','A',20,10],['A','B',50,34],['B','A',50,16],['C','D',2,2],['D','C',2,0]].map(
    ([masterId,opponentMasterId,samples,wins])=>({masterId,opponentMasterId,samples,wins})),
  total:21,cards:[...Array.from({length:20},(_,i)=>({...card,cardId:String(i),inHandWinRateDelta:0})),card]}
const summary={...data,alertCount:1,handCount:21,carriedCount:0,cards:[card],snapshot:'example',generated:new Date().toISOString()}
verifyBalance(summary,scope)
const all = {...scope,effectVersion:'all'}
const union = {...summary,scheduled:false,versionScope:{...summary.versionScope,appliedEffectVersion:null}}
verifyBalance(union,all)
verifyBalance({...union,versionScope:{environment:union.versionScope.environment}},all)
assert.throws(()=>verifyBalance(union,scope))
assert.throws(()=>verifyBalance(summary,all))
assert.throws(()=>verifyBalance({...summary,versionScope:{...summary.versionScope,appliedEffectVersion:'all'}},all))
assert.throws(()=>verifyBalance(summary,{...scope,effectVersion:'other'}))
const latest={...scope,latest:true,from:'2026-11-13',to:'2026-12-12'}
const published={...summary,scheduled:true,through:'2026-12-10'}
assert.deepEqual(publishedWindow(published,latest),{...latest,from:'2026-11-11',to:'2026-12-10'})
assert.equal(publishedWindow(published,scope),scope)
assert.equal(appliedBalance(union,all).effectVersion,'all')
const automatic = {...latest, effectVersion:'environment', beijing:true}
const fallback = {...published,fallbackFrom:'v-new',versionScope:{...summary.versionScope,appliedEffectVersion:'env:dec'}}
assert.deepEqual(appliedBalance(fallback,automatic),{...scope,from:'2026-11-11',to:'2026-12-10',beijing:true,effectVersion:'env:dec',frozen:true})
assert.throws(()=>appliedBalance(fallback,latest))
assert.throws(()=>appliedBalance({...fallback,fallbackFrom:'env:dec'},automatic))
assert.throws(()=>appliedBalance({...fallback,scheduled:false},automatic))
assert.throws(()=>appliedBalance({...fallback,fallbackFrom:null},scope))
assert.equal(appliedBalance({...fallback,fallbackFrom:null},{...scope,effectVersion:'env:dec'}).effectVersion,'env:dec')
assert.deepEqual(balanceDates(new Date('2026-12-17T16:00:00Z'),7,true),{from:'2026-12-11',to:'2026-12-17'})
assert.deepEqual(balanceDates(new Date('2026-12-17T16:00:00Z'),1,true),{from:'2026-12-18',to:'2026-12-18'})
assert.equal(balanceDates(new Date('2026-12-17T15:59:59Z'),1,true).to,'2026-12-17')
assert.equal(balanceDates(new Date('2026-12-17T16:00:00Z'),7,false).to,'2026-12-17')
assert.match(emptyReason({outcomes:{eligible:4,selected:0}}),/筛选/)
assert.match(emptyReason({outcomes:{visible:3}}),/已有对局/)
assert.throws(()=>publishedWindow(summary,latest))
for (const edit of [{total:0},{minimum:31},{versionScope:null},{outcomes:{excluded:'surrender',selected:120}}])
  assert.throws(()=>verifyBalance({...summary,...edit},scope))
const run=(extra={})=>summarize({...data,...extra},id=>id)
const result=run()
assert.equal(result.first,82/120)
assert.equal(result.masters.find(m=>m.id==='A').wr,34/50)
assert.equal(result.masters.find(m=>m.id==='C').wr,null)
assert.equal(result.duels.length,1)
assert.equal(result.duels[0].priority,1)
assert.equal(result.alerts.filter(x=>x.kind==='单卡').length,1)
assert.equal(result.alerts.find(x=>x.kind==='单卡').id,'focus')
assert.equal(result.cards.at(-1).priority,1)
assert.equal(result.cards.at(-1).delta,null)
assert.equal(run({minimum:36}).cards.at(-1).hand,null)
const both={...card,delta:.08,compared:90,carried:70}
assert.equal(run({cards:[both]}).cards[0].priority,2)
assert.equal(run({cards:[both]}).cards[0].evidence,'多指标同向异常')
assert.equal(run({cards:[{...both,peak:28}]}).cards[0].evidence,'玩家来源受限')
for (const change of [{peak:28},{known:14},{interval:{low:-.1,high:.5}},{delta:-.09},{compared:29},{gnsSamples:34}])
  assert.ok(run({cards:[{...both,...change}]}).cards[0].priority<2)
assert.equal(run({masters:[],matchups:[],cards:[],environment:{samples:0}}).alerts.length,0)
console.log('BAL-1216 scope, coverage, priority, mirror and late-row checks passed')

// A valid zero belongs ahead of unknowns in either direction. Ties must
// preserve the incoming order and the cached source array must stay unchanged.
const {rankRows,sortParams}=await import('../src/l12/site/analyticsOrder.ts')
const pool=Object.freeze([null,0,4,4,-1,undefined,NaN].map((n,i)=>({n,i})))
const ids=order=>rankRows(pool,order,{n:r=>r.n}).map(r=>r.i)
assert.deepEqual(ids('n:asc'),[4,1,2,3,0,5,6])
assert.deepEqual(ids('n:desc'),[2,3,1,4,0,5,6])
assert.deepEqual(ids(''),[0,1,2,3,4,5,6])
assert.deepEqual(sortParams(''),{})
assert.deepEqual(sortParams('win-rate:desc'),{sort:'win-rate',direction:'desc'})
