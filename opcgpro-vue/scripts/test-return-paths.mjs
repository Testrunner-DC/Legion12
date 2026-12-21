import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import ts from 'typescript'
async function load(path){
  const code=readFileSync(new URL('../src/l12/'+path,import.meta.url),'utf8')
  const js=ts.transpileModule(code,{compilerOptions:{module:ts.ModuleKind.ESNext,target:ts.ScriptTarget.ES2022}}).outputText
  return import('data:text/javascript;base64,'+Buffer.from(js).toString('base64'))
}
const {battleFollowUp}=await load('site/battleResume.ts')
for(const verified of [true,false])for(const busy of [true,false])for(const pairing of [true,false])
  for(const done of [-1,0,1,6,7])assert.equal(battleFollowUp(verified,busy,pairing,done,6),
    !verified||busy?'':pairing?'pairings':done===1?'tutorial':'')
const {recentOwnActions,reviewLocation}=await load('game/resultReview.ts')
const event={playerIndex:0,type:'play',sequence:2,text:'private',cards:[{name:'hidden'}],playerLogDecisionLabel:'private'}
const rows=recentOwnActions([event,event,{...event,sequence:3,type:'attack'},{...event,sequence:4,playerIndex:1},
  {...event,sequence:7,type:'draw'},{...event,sequence:9,type:'constructor'}],0)
assert.deepEqual(rows,[{sequence:3,label:'发起进攻'},{sequence:2,label:'打出卡牌'}])
assert.deepEqual(recentOwnActions(undefined,0),[])
assert.deepEqual(recentOwnActions([event],-1),[])
assert.equal(reviewLocation(6,390,844),'对局结果 · 第 6 回合结束 · 视口 390 × 844')
console.log('PASS priority combinations 40, action order, hidden data exclusion, empty history, viewport-only location')
