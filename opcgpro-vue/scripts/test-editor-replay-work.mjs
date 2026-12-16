import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { runInNewContext } from 'node:vm'
import { computed, effectScope, ref, shallowRef, watch } from 'vue'

// Exercise the production watchers and filters with synthetic data. Check work
// counts and immediate state, independent of the host's clock speed.
function setup(file, from, until) {
  const text = readFileSync(new URL('../src/l12/' + file, import.meta.url), 'utf8')
  const start = text.indexOf(from)
  const end = text.indexOf(until, start)
  assert.ok(start >= 0 && end > start, from)
  return text.slice(start, end)
}

const scope = effectScope()
scope.run(() => {
  const deck = (a, b) => setup('L12DeckEditor.vue', a, b)
  let reads = 0
  const copies = ['image']
  const fields = {
    deckName: ref('first'), masterId: ref('M1'), counts: ref({ C1: 2 }),
    benchCounts: ref({}), specialIds: ref([]), alternateArtSelections: ref({}),
    alternateArtCopies: ref({ get C1() { reads++; return copies } }),
    representativeCardIds: ref(['c1']), editorContentRevision: ref(0),
  }
  runInNewContext(deck('for (const field of [deckName', 'watch(collapsedSections')
    + deck('watch(counts,', 'function toggleRepresentative'), { ...fields, watch })
  assert.ok(reads > 0)
  reads = 0
  fields.deckName.value = 'second'
  assert.equal(fields.editorContentRevision.value, 1)
  assert.equal(reads, 0, 'renaming must not traverse art copies')
  fields.alternateArtCopies.value.C1.push('second')
  assert.equal(fields.editorContentRevision.value, 2)
  fields.counts.value.C1 = 0
  assert.equal(fields.representativeCardIds.value.length, 0)
  assert.equal(fields.editorContentRevision.value, 4)
  fields.counts.value = { C2: 1 }
  fields.masterId.value = 'M2'
  fields.benchCounts.value.C3 = 1
  fields.specialIds.value.push('S')
  fields.alternateArtSelections.value.C2 = 'updated'
  assert.equal(fields.editorContentRevision.value, 9)
})

scope.run(() => {
  const events = Array.from({ length: 122 }, (_, step) => ({
    step, category: step % 2 ? 'cost' : 'action', round: step % 3, label: '公开事件' + step,
  }))
  const replayIndex = shallowRef({ events })
  const indexPage = ref(0), indexCategory = ref(''), indexRound = ref(''), term = ref('')
  let reads = 0
  const indexSearch = { get value() { reads++; return term.value } }
  const { all, page } = runInNewContext(setup('ReplayPage.vue', 'const filteredIndexEvents', 'const visibleRoundStarts')
    + '\n;({ all: filteredIndexEvents, page: visibleIndexEvents })',
  { computed, replayIndex, indexPage, indexPageSize: 40, indexCategory, indexRound, indexSearch })
  assert.equal(all.value, events)
  assert.equal(reads, 1)
  indexCategory.value = 'cost'
  indexPage.value = 1
  assert.equal(page.value.length, 21)
  assert.equal(page.value[0].step, 81)
  assert.equal(reads, 2)
  indexPage.value = 0
  indexRound.value = 0
  term.value = ' 公开事件1 '
  assert.deepEqual(Array.from(page.value, event => event.step), [15, 105, 111, 117])
  assert.equal(reads, 3)
  replayIndex.value = { events: [] }
  assert.equal(all.value.length, 0)
})
scope.stop()
console.log('PASS synchronous deck edits and replay filtering with one query read per evaluation')
