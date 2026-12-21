import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import ts from 'typescript'
async function load(file) {
  const code = readFileSync(new URL('../src/l12/' + file, import.meta.url), 'utf8')
  const js = ts.transpileModule(code, {compilerOptions:{module:ts.ModuleKind.ESNext,target:ts.ScriptTarget.ES2022}}).outputText
  return import('data:text/javascript;base64,' + Buffer.from(js).toString('base64'))
}
const { deckCorrections, awardCopyTitle } = await load('site/deckChecklist.ts')
const { matchesCardLookup } = await load('cardLookup.ts')
const card = {nameZh:'测试',number:'S01-0001',product:'ST',products:['S02'],traits:['甲'],effect:'查找',rarity:'SR',profession:'斗士'}
for (const term of [' 测试 ', 's01-00','st','S02','甲','查找','sr','斗士']) assert(matchesCardLookup(card,term))
assert(matchesCardLookup(card,'alt','ALT-01'))
assert(!matchesCardLookup(card,'s01','ALT-01'))
const base = {name:'牌库',hasMaster:true,counted:40,trialCount:0,trialCapacity:0,validation:'',entryErrors:[]}
const fixes = state => deckCorrections({...base,validation:'其他校验错误',...state})
assert.deepEqual(deckCorrections(base),[])
assert.deepEqual(fixes({name:' ',hasMaster:false,counted:0}).map(i=>i.target),['name','master','main'])
for(const capacity of [0,1,2,3])for(const count of [0,39,40,50,51]){
  const state = {trialCapacity:capacity,trialCount:0,counted:count}
  const expected = [...(count < 40 ? ['main'] : count > 50 ? ['deck'] : []),...(capacity ? ['extra'] : [])]
  if(!expected.length)state.validation=''
  assert.deepEqual(fixes(state).map(i=>i.target),expected)
}
assert.equal(fixes({trialCount:1})[0].target,'deck')
assert.equal(fixes({entryErrors:['超过上限']})[0].text,'超过上限')
assert.equal(fixes({})[0].text,'其他校验错误')
assert.equal(awardCopyTitle('EX01'),'参赛牌库副本 · EX01')
for(const code of ['','a?b','a/b','123456789012345678901234'])assert.equal(awardCopyTitle(code),'参赛牌库副本')
console.log('PASS shared lookup, correction targets, 20 count/capacity cases, fallback and public source name')

// Run the actual restore handler with a stale selection and a different surviving slot.
const editor = readFileSync(new URL('../src/l12/L12DeckEditor.vue',import.meta.url),'utf8')
const restoreSource = editor.match(/async function restoreLocalDraft\(\) \{[\s\S]*?\n\}/)?.[0]
assert(restoreSource)
const ref = value => ({value})
const other = {slot:'other',draft:{deck:{name:'其他草稿',cardIds:[]}}}
const ctx = {
  draftBusy:ref(false),confirmDiscardChanges:()=>true,editorContext:()=>({}),editorContentRevision:ref(1),
  draftScope:()=>({}),isCurrentEditorContext:()=>true,localDraftEntry:ref({slot:'removed'}),
  draftEntries:ref([]),selectedDraftSlot:ref('removed'),localDraft:ref(null),notice:ref(''),
  readTransactionalDeckDrafts:async()=>[other],byId:ref(new Map()),loadDeck:()=>assert.fail('不得恢复其他草稿'),
}
const restore = new Function(...Object.keys(ctx),restoreSource+';return restoreLocalDraft')(...Object.values(ctx))
await restore()
assert.match(ctx.notice.value,/所选草稿已被删除/)
assert.equal(ctx.selectedDraftSlot.value,'')
assert.equal(ctx.editorContentRevision.value,1)
console.log('PASS missing selected draft does not silently restore a different slot')
