import assert from 'node:assert/strict'
import {atPreviousCap,family,threshold,readPlans,compare,warnings,reviewText} from '../src/l12/site/balanceLab.ts'
const rules=[{master:'',card:'A',copies:1},{master:'M',card:'A',copies:3}]
const read=p=>readPlans(JSON.stringify({v:1,plans:[p,[],[]]}),[{id:'M'}],[{id:'A'}])[0]
assert.deepEqual(read(rules),rules)
for(const p of [[...rules,...rules],[{}],[{master:'',card:'A',copies:-1}],[{master:'X',card:'A',copies:0}]])assert.throws(()=>read(p))
assert.equal(threshold('M','A',rules),3)
assert.equal(threshold('N','A',rules),1)
assert.equal(threshold('N','B',rules),3)
const withExceptions = [{ ...rules[0], excludedMasterIds: ['M','N'] }, { ...rules[1], copies: 0 }]
assert.equal(threshold('M','A',withExceptions),0)
assert.equal(threshold('N','A',withExceptions),3)
assert.equal(threshold('X','A',withExceptions),1)
assert.deepEqual(family([{cards:{A:3,B:2}},{cards:{A:2,B:2,C:1}},{cards:{A:1}}],0,80).map(x=>x.overlap),[1,.8])
const a={n:20,wins:10},b={n:20,wins:12},none={n:0,wins:0}
const row={master:'M',id:'A',buckets:[a,none,a,b],withoutOne:[none,none,a,none]}
assert.equal(atPreviousCap({cards:[row]},rules[1],2),a)
assert.equal(atPreviousCap({cards:[row]},rules[0],2),undefined)
assert.equal(compare(row,'3').omit,null)
assert.equal(compare(row,'carry').a.n,40)
const m={master:'M',all:b,first:b,second:a,rest:a,known:20,peak:3}
assert.equal(warnings([m],20,40,60).length,1)
assert.equal(warnings([m],21,40,60).length,0)
const text=reviewText({hot:[],masters:[m],cards:[row],plans:[],selected:20,matches:20,missing:0,versions:1,generated:'test'}, {},'固定样本',x=>x,20,40,60)
assert.match(text,/3 张对 2 张/)
assert.match(text,/12\/20 · 60.0%/)
console.log('BAL14 coverage, rules, family, thresholds, report passed')
