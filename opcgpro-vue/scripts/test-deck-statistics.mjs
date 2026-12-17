import assert from 'node:assert/strict'
import fs from 'node:fs'
import vm from 'node:vm'
import ts from 'typescript'
const editor=fs.readFileSync(new URL('../src/l12/L12DeckEditor.vue',import.meta.url),'utf8')
assert(editor.includes('统计/代表'), 'workspace label must be 统计/代表')
assert(!editor.includes('Math.min(8, card.cost ?? 0)'), 'unknown cost must not become zero')
const source=fs.readFileSync(new URL('../src/l12/deckStatistics.ts',import.meta.url),'utf8')
const module={exports:{}}
vm.runInNewContext(ts.transpileModule(source,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText,{module,exports:module.exports,Number,Math,Array})
const build=module.exports.buildDeckCostStatistics
const entries=[{card:{cost:0},count:3},{card:{cost:3},count:2},{card:{cost:8},count:1},{card:{cost:14},count:2},{card:{cost:null},count:4},{card:{},count:1},{card:{cost:-1},count:2},{card:{cost:NaN},count:1}]
const actual=build(entries)
assert.deepEqual(Array.from(actual.curve),[3,0,0,2,0,0,0,0,3])
assert.equal(actual.unknown,8)
assert.equal(actual.curve.reduce((a,b)=>a+b,0)+actual.unknown,16)
assert.deepEqual(Array.from(build([]).curve),[0,0,0,0,0,0,0,0,0])
assert.equal(build([]).unknown,0)
const filters=editor.slice(editor.indexOf('function specificType'),editor.indexOf('function filterPool'))
const utility={}
vm.runInNewContext(ts.transpileModule(filters+'\nObject.assign(utility,{specificType,matchesCost})',{compilerOptions:{target:ts.ScriptTarget.ES2022}}).outputText,
 {utility,cardTypeFilterKey:key=>key,filterableCardCost:card=>card.cost??0})
assert.equal(utility.specificType({cardType:'tactic',isCounterTactic:true}),'counter-tactic')
assert.equal(utility.specificType({cardType:'tactic',isCounterTactic:false}),'active-tactic')
for(const [cost,key,expected] of [[0,'printed-zero',true],[null,'printed-zero',false],[null,'0',true],[null,'unknown',true],[7,'7',true],[8,'7',false],[7,'8+',false],[9,'8+',true],[8,'7+',true]])
 assert.equal(utility.matchesCost({cost},key),expected)
const chance=module.exports.openingProbabilities
assert.equal(chance(5,1,1,1,0),null)
assert.equal(chance(10,2,2,4,5),null)
assert.equal(chance(50,0,2,3,6).a,0)
assert.equal(chance(50,3,0,3,6).both,0)
assert.equal(chance(6,1,1,6,0).both,1)
const close=(a,b)=>assert(Math.abs(a-b)<1e-10,a+' vs '+b)
// Enumerate ordered eight-card decks. First two cards are A, third is B.
const wins={a:0,b:0,both:0,redraw:0,band:0}
let cases=0
function enumerate(deck,left){
 if(!left.length){
  cases++
  const first=deck.slice(0,6)
  const a=first.some(i=>i<2),b=first.includes(2)
  wins.a+=a;wins.b+=b;wins.both+=a&&b
  wins.redraw+=a||deck[6]<2;wins.band+=first.includes(4)
  return
 }
 for(const card of left)enumerate([...deck,card],left.filter(i=>i!==card))
}
enumerate([],Array.from({length:8},(_,i)=>i))
const prediction=chance(8,2,1,1,1)
for(const key in wins)close(prediction[key],wins[key]/cases)
close(chance(50,1,1,2,6).redraw,12/50)
console.log('Opening draw, pair, partial redraw and cost odds checked against '+cases+' orders')
const trialSource=fs.readFileSync(new URL('../src/l12/labTrial.ts',import.meta.url),'utf8')
const trial={}
let now=0,id=0
vm.runInNewContext(ts.transpileModule(trialSource,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText,
 {exports:trial,Date:class extends Date{static now(){return now}},crypto:{randomUUID:()=>String(++id)},setTimeout:()=>0})
const original={name:'private',id:'one',revision:2,masterId:'M',cardIds:['A','A','B'],specialIds:['T'],moraleIds:['S'],alternateArtCopies:{A:['art']}}
const alt=trial.makeLabTrial(original,'A','B',1)
assert.equal(alt.cardIds.join(),'A,B,B')
assert.equal(original.cardIds.join(),'A,A,B')
assert.equal(alt.id,undefined)
assert.equal(alt.alternateArtCopies,undefined)
assert.throws(()=>trial.makeLabTrial(original,'A','B',3))
const stage=()=>trial.stageLabTrial('one','session',alt)
const first=stage()
assert.equal(trial.takeLabTrial(first,'one','session'),alt)
assert.throws(()=>trial.takeLabTrial(first,'one','session'))
assert.throws(()=>trial.takeLabTrial(stage(),'two','session'))
assert.throws(()=>trial.takeLabTrial(stage(),'one','refreshed'))
const last=stage()
now=60001
assert.throws(()=>trial.takeLabTrial(last,'one','session'))
console.log('Trial transfer: no original edits, no identity or art transfer, owner, expiry and single use passed')
console.log('Deck cost statistics: zero, 8+, missing, invalid and empty cases passed')