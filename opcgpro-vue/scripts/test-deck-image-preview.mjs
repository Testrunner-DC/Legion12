import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { parse } from '@vue/compiler-sfc'
import ts from 'typescript'
import { createDeckImagePreview } from '../src/l12/site/deckImagePreview.ts'

const text = readFileSync(new URL('../src/l12/site/PublicDeckDetailPage.vue',import.meta.url),'utf8')
const tree = ts.createSourceFile('public.ts',parse(text).descriptor.scriptSetup.content,ts.ScriptTarget.Latest,true)
const handler = tree.statements.find(n=>ts.isFunctionDeclaration(n) && n.name.text==='previewImage')
const js = ts.transpileModule(handler.getText(tree),{compilerOptions:{target:ts.ScriptTarget.ES2022}}).outputText
const entry = {value: {id:'A',source:'public',deck:{name:'first'}}}, imagePreview = {value:null}
const pending = [], revoked = [], created = []
const urls = {createObjectURL(b){created.push(b);return 'blob:'+b},revokeObjectURL(v){revoked.push(v)}}
const notice = {value:''}
const imageSession = createDeckImagePreview(imagePreview,urls)
const env = {imageSession,entry,imagePreview,notice,catalog:{value:[]},URL:urls,
  publicDeckUrl:()=>'',createDeckImageBlob:()=>new Promise((resolve,reject)=>pending.push({resolve,reject})),
  capturePinnedReadContext(){ if(entry.value.source !== 'public') return null; const deck=entry.value.deck; return {current:()=>entry.value.deck===deck} },
  captureDeckAccountGuard:()=>()=>true,detailDisposed:false,detailMounted:true,detailLoadGeneration:1,
}
const run = Function(...Object.keys(env),js+';return previewImage')(...Object.values(env))
const old = run()
entry.value = {id:'B',source:'public',deck:{name:'second'}}
const recent = run()
pending[1].resolve('current')
await recent
pending[0].resolve('stale')
await old
assert.equal(imagePreview.value.blob,'current','a late result must not replace the newly opened deck')
assert.deepEqual(created,['current'])

const repeat = run()
const latest = run()
pending[3].resolve('newer')
await latest
pending[2].reject(new Error('stale error'))
await repeat
assert.equal(notice.value,'')
assert.equal(imagePreview.value.blob,'newer')
assert.deepEqual(revoked,['blob:current'])
imageSession.close()
imageSession.close()
assert.deepEqual(revoked,['blob:current','blob:newer'])
const closed = run()
imageSession.close()
pending[4].resolve('closed')
await closed
assert.equal(imagePreview.value,null)
const changed = run()
entry.value = {...entry.value,deck:{name:'changed'}}
pending[5].resolve('old-version')
await changed
assert.equal(imagePreview.value,null)
entry.value = {source:'official',deck:{name:'starter'}}
const official = run()
pending[6].resolve('official')
await official
assert.equal(imagePreview.value.deck,entry.value.deck)
assert.equal(imagePreview.value.blob,'official')
imageSession.close()
let account = 'original'
const task = imageSession.begin(()=>account==='original')
account='other'
task.publish({},'private')
assert.deepEqual(created,['current','newer','official'])
assert.deepEqual(revoked,created.map(b=>'blob:'+b))
const failure = run()
pending[7].reject(new Error('current error'))
await failure
assert.equal(notice.value,'current error')
console.log('Deck previews passed: reverse completion, replacement, close, identity change, official, errors and URL lifetime')

const editor = readFileSync(new URL('../src/l12/L12DeckEditor.vue',import.meta.url),'utf8')
const script = ts.createSourceFile('editor.ts',parse(editor).descriptor.scriptSetup.content,ts.ScriptTarget.Latest,true)
const watchers = script.statements.filter(node => ts.isExpressionStatement(node) && ts.isCallExpression(node.expression)
  && node.expression.expression.getText(script) === 'watch' && node.expression.arguments[1]?.getText(script) === 'closeDeckImage')
assert.equal(watchers.length,1,'one synchronous preview cleanup per editor change')
