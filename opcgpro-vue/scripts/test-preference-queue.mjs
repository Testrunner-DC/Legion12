import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { reactive, watch, effectScope, nextTick } from 'vue'
import ts from 'typescript'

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
  applyAudioPreferences(value) { Object.assign(audio, value) },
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
audio.musicVolume = .1
dispose()
scope.stop()
await fire()
assert.equal(calls.length, 6)
console.log('PASS Vue preference watchers: debounce, serial final value, stale refresh, logout, A-B-A, rejection, disposal')
