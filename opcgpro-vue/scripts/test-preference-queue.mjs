import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { reactive, watch, effectScope, nextTick } from 'vue'
import ts from 'typescript'
import * as vue from 'vue'

// Use the real language state, without relying on runtime module resolution.
const lang = {}
const storage = new Map([['l12-language-v1', 'en']])
const localeCode = ts.transpileModule(readFileSync(new URL('../src/l12/i18n/language.ts',import.meta.url),'utf8'),
  {compilerOptions:{module:ts.ModuleKind.CommonJS, target:ts.ScriptTarget.ES2022, esModuleInterop:false}}).outputText
let release
const bundle = new Promise(resolve => { release = resolve })
Function('exports','require','localStorage',localeCode)(lang, id => {
  if (id === 'vue') return vue
  assert.equal(id, './editionResources')
  return bundle
}, { getItem: k => storage.get(k), setItem: (k,v) => storage.set(k,v) })

// Execute App's real watchers with deterministic timers and controllable PUT replies.
const src = readFileSync(new URL('../src/App.vue', import.meta.url), 'utf8')
const section = (a, b) => {
  const from = src.indexOf(a), to = src.indexOf(b, from)
  assert.ok(from >= 0 && to > from)
  return src.slice(from, to)
}
const js = ts.transpileModule(section('let applyingAccountPreferences', 'const battleTracks')
  + section('function cancelAudioSave()', 'onMounted(() => {')
  + '\nreturn cancelAudioSave', { compilerOptions: { target: ts.ScriptTarget.ES2022 } }).outputText
const calls = [], timers = new Map()
const clock = {
  setTimeout(fn, delay) { assert.equal(delay, 500); timers.set(fn, fn); return fn },
  clearTimeout(id) { timers.delete(id) },
}
const drain = async () => { await nextTick(); await new Promise(resolve => setImmediate(resolve)) }
const fire = async () => {
  for (const handler of timers.values()) { timers.delete(handler); handler() }
  await drain()
}
const account = (id, musicVolume) => ({ id, audioPreferences: { musicVolume } })
const audio = reactive({ musicVolume: 0 })
const state = reactive({ account: account('a', .2), token: 'a1' })
const context = {
  platformState: state, watch, audioPreferences: audio, window: clock,
  accountLanguage: lang.accountLanguage, languageSync: lang.languageSync, applyPlayerLanguage: lang.applyPlayerLanguage,
  applyAudioPreferences(value) { audio.musicVolume = value.musicVolume },
  syncAudioStore() {}, refreshBackgroundMusic() {},
  updateAudioPreferences(value) {
    return new Promise((resolve, reject) => calls.push({ value, id: state.account.id, resolve, reject }))
  },
}
const scope = effectScope()
const dispose = scope.run(() => Function(...Object.keys(context), js)(...Object.values(context)))
assert.equal(audio.musicVolume, .2)
assert.equal(timers.size, 0)
for (let n = 1; n <= 70; n++) audio.musicVolume = n / 100
await fire()
assert.equal(calls.length, 1)
assert.equal(calls[0].value.musicVolume, .7)
audio.musicVolume = .8
await fire()
audio.musicVolume = .9
await fire()
state.account = account('a', .2) // late refresh while dirty
assert.equal(calls.length, 1)
assert.equal(audio.musicVolume, .9)
calls[0].resolve(calls[0].value)
await drain()
assert.equal(calls.length, 2)
assert.equal(calls[1].value.musicVolume, .9)
assert.equal(audio.musicVolume, .9)
calls[1].resolve(calls[1].value)
await drain()
assert.equal(state.account.audioPreferences.musicVolume, .9)
assert.equal(timers.size, 0)
audio.musicVolume = .5
state.account = account('b', .15)
state.token = 'b1'
await fire()
assert.equal(calls.length, 2)
assert.equal(audio.musicVolume, .15)
audio.musicVolume = .4
await fire()
state.account = account('a', .9)
state.token = 'a2'
audio.musicVolume = .6
await fire()
assert.deepEqual(calls.map(x => x.id), ['a', 'a', 'b', 'a'])
calls[2].resolve(calls[2].value)
await drain()
assert.equal(audio.musicVolume, .6)
state.account = null
state.token = ''
state.account = account('a', .9)
state.token = 'a3'
audio.musicVolume = .25
await fire()
assert.equal(calls.length, 4)
calls[3].resolve(calls[3].value)
await drain()
assert.equal(audio.musicVolume, .25)
assert.equal(calls.length, 5)
audio.musicVolume = .35
await fire()
calls[4].reject(new Error('offline'))
await drain()
assert.equal(calls.length, 6)
calls[5].resolve(calls[5].value)
await drain()
assert.equal(state.account.audioPreferences.musicVolume, .35)
assert.equal(lang.preferred.value, 'zh')
// An obsolete resource download cannot post into a later session.
const slow = lang.setLanguage('ja')
await drain()
state.account = account('b', .15)
state.token = 'b2'
release({cards:{},labels:{},ui:{},handbook:{},rulings:{},editions:{},ruleLabels:{}})
await slow
assert.equal(lang.preferred.value, 'zh')
await fire()
assert.equal(calls.length, 6)
await lang.setLanguage('en')
await lang.setLanguage('ja')
assert.equal(lang.failed.value,false)
assert.equal(lang.preferred.value,'ja')
await fire()
assert.deepEqual(calls[6].value,{language:'ja'})
assert.equal(calls[6].id,'b')
assert.equal(lang.languageSync.value,'saving')
audio.musicVolume = .67
await fire()
calls[6].resolve({musicVolume:.15,language:'ja'})
await drain()
assert.deepEqual(calls[7].value,{musicVolume:.67,language:'ja'})
calls[7].resolve(calls[7].value)
await drain()
assert.equal(lang.languageSync.value,'idle')
assert.equal(storage.get('l12-language-v1'),'en')
audio.musicVolume = .26
await fire()
assert.deepEqual(calls[8].value,{musicVolume:.26})
calls[8].resolve({musicVolume:.26,language:'zh'})
await drain()
assert.equal(lang.preferred.value,'zh')
await lang.setLanguage('ja')
await fire()
calls[9].reject(new Error('offline'))
await drain()
assert.equal(lang.languageSync.value,'failed')
assert.equal(lang.preferred.value,'ja')
audio.musicVolume = .37
await fire()
assert.deepEqual(calls[10].value,{musicVolume:.37,language:'ja'})
state.account = account('a',.35)
state.token = 'a4'
calls[10].resolve(calls[10].value)
await drain()
assert.equal(lang.preferred.value,'zh')
assert.equal(lang.languageSync.value,'idle')
state.account = null
state.token = ''
assert.equal(lang.preferred.value,'en')
await lang.setLanguage('zh')
assert.equal(storage.get('l12-language-v1'),'zh')
state.account = { id:'b',audioPreferences:{musicVolume:.67,language:'ja'} }
state.token = 'b3'
assert.equal(lang.preferred.value,'ja')
await fire()
assert.equal(calls.length,11)
audio.musicVolume = .1
dispose()
scope.stop()
await fire()
assert.equal(calls.length, 11)
console.log('PASS Vue preference watchers: debounce, serial final value, stale refresh, logout, A-B-A, rejection, disposal')
