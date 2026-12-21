import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
const code = readFileSync(new URL('../src/l12/site/publicDeckHands.ts',import.meta.url),'utf8')
const js = ts.transpileModule(code,{compilerOptions:{module:ts.ModuleKind.ESNext,target:ts.ScriptTarget.ES2022}}).outputText
const { dealOpeningHand, exchangeOpeningHand, draw, exchange, standardOpening } =
  await import('data:text/javascript;base64,'+Buffer.from(js).toString('base64'))

const copies = ['S02-0305','S02-0301','S02-0301',...Array.from({length:37},(_,i)=>'card-'+(i%12))]
  .map((id,i)=>({ key:id+':'+i+':'+(i%2?'alt':'original'), card:{id} }))
const keys = copies.map(c=>c.key).sort()
const original = JSON.stringify(copies)
const start = (ring,hammer,master='S02-03M1',pool=copies) =>
  dealOpeningHand(pool,master,ring,hammer,()=>0.375)
assert.equal(start(false,true,'ST01-M1').fixed,undefined)
assert.equal(start(true,true,'S02-03M1',copies.slice(4)).relic,undefined)
assert.equal(start(false,false,'ST01-M1',copies.slice(0,5)).hand.length,0)
const six = start(false,false,'ST01-M1',copies.slice(0,6))
assert.throws(()=>exchangeOpeningHand(six,[0]))
assert.equal(exchangeOpeningHand(six,[]).exchanged,true)
let cases=0
for (const ring of [false,true]) for(const hammer of [false,true]) {
  const deal=start(ring,hammer)
  assert.equal(deal.hand.length,ring?4:6)
  if(hammer) assert.equal(deal.hand[0],copies[1].key)
  if(ring) assert.equal(deal.relic,copies[0].key)
  assert.throws(()=>exchangeOpeningHand(deal,[0,0]))
  assert.throws(()=>exchangeOpeningHand(deal,[deal.hand.length]))
  assert.throws(()=>exchangeOpeningHand(deal,[-1]))
  const before = JSON.stringify(deal)
  for(let mask=0;mask<2**deal.hand.length;mask++){
    const choices=deal.hand.flatMap((_,i)=>mask & 1<<i ? [i] : [])
    const result=exchangeOpeningHand(deal,choices,()=>0.125)
    assert.equal(result.hand.length,deal.hand.length)
    assert.deepEqual(result.hand,[...deal.hand.filter((_,i)=>!choices.includes(i)),...deal.library.slice(0,choices.length)])
    assert.deepEqual([...result.hand,...result.library,...(result.relic?[result.relic]:[])].sort(),keys)
    assert.throws(()=>exchangeOpeningHand(result,[]))
    assert.equal(before,JSON.stringify(deal))
    cases++
  }
}
assert.equal(JSON.stringify(copies),original)
assert.equal(cases,160)
console.log('PASS D03',cases,'choices, optional relic and hammer, duplicate identity, short pool, no mutation')
