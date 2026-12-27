<script setup lang="ts">
import { computed, ref, watch, onBeforeUnmount } from 'vue'
import { readDeckHistory, readDeckVersion, type PrivateVersionSummary } from './decks'
import { platformState } from './platform'

export interface DeckSnapshot {
  name: string
  master: string
  main: Record<string, number>
  bench: Record<string, number>
  trials: string[]
  cover: string[]
  arts: Record<string, string>
  copies: Record<string, string[]>
}
const props = defineProps<{
  opened: string; saved: string; marked: string; current: string
  deckId?: string; revision?: number
  cards: ReadonlyMap<string, { nameZh: string }>
  arts: readonly { id: string; displayName: string }[]
}>()
const emit = defineEmits<{ close: []; mark: []; restore: [snapshot: string] }>()
const source = ref(props.marked ? 'marked' : props.saved ? 'saved' : 'opened')
const versions = ref<PrivateVersionSummary[]>([])
const loading = ref(false)
const more = ref(false)
const warning = ref('')
const archived = ref('')
let request = 0
watch(() => [props.deckId, props.revision, platformState.account?.id, platformState.token], () => {
  request++
  source.value = props.marked ? 'marked' : props.saved ? 'saved' : 'opened'
  versions.value = []
  archived.value = warning.value = ''
  more.value = loading.value = false
  if (props.deckId) void list()
}, { immediate:true, flush:'sync' })
onBeforeUnmount(() => request++)
async function list() {
  if (!props.deckId || loading.value) return
  const call = ++request
  loading.value = true
  warning.value = ''
  try {
    const rows = await readDeckHistory(props.deckId, versions.value.at(-1)?.revision ?? props.revision)
    if (call !== request) return
    versions.value.push(...rows)
    more.value = rows.length === 20
  } catch {
    if (call === request) {
      warning.value = '无法读取历史记录，当前编辑未变更。'
      more.value = true
    }
  } finally { if (call === request) loading.value = false }
}
function counts(ids: string[]) {
  const result: Record<string, number> = Object.create(null)
  for (const id of ids) result[id] = (result[id] ?? 0) + 1
  return result
}
async function compareVersion() {
  const revision = Number(source.value)
  if (!props.deckId || !Number.isSafeInteger(revision) || revision < 1) return
  const call = ++request
  loading.value = true
  warning.value = archived.value = ''
  try {
    const row = await readDeckVersion(props.deckId, revision)
    if (call !== request) return
    archived.value = JSON.stringify({
      name: row.name, master: row.masterId, main: counts(row.cardIds), bench: counts(row.benchIds ?? []),
      trials: row.specialIds, cover: row.representativeCardIds ?? [],
      arts: row.alternateArtSelections ?? {}, copies: row.alternateArtCopies ?? {},
    } satisfies DeckSnapshot)
  } catch {
    if (call === request) {
      source.value = 'opened'
      warning.value = '读取失败，已切回打开时的版本。'
    }
  } finally { if (call === request) loading.value = false }
}
const base = computed(() => Number(source.value) > 0 ? archived.value : source.value === 'marked' ? props.marked : source.value === 'saved' ? props.saved : props.opened)
function name(id: string) { return props.cards.get(id)?.nameZh || id }
function appearance(v: DeckSnapshot, id: string) {
  const copies = v.copies[id] ?? [v.arts[id] || '']
  if (!copies.some(Boolean)) return '原画'
  return copies.map(art => art ? props.arts.find(item => item.id === art)?.displayName || art : '原画').join('、')
}
const changes = computed(() => {
  if (!base.value) return []
  const a: DeckSnapshot = JSON.parse(base.value)
  const b: DeckSnapshot = JSON.parse(props.current)
  const rows: { title: string; before: string | number; after: string | number }[] = []
  function compare(title: string, before: string | number, after: string | number) {
    if (before !== after) rows.push({ title, before, after })
  }
  compare('牌库名称', a.name, b.name)
  compare('主宰', name(a.master), name(b.master))
  for (const zone of ['main', 'bench'] as const) {
    for (const id of new Set([...Object.keys(a[zone]), ...Object.keys(b[zone])])) {
      compare((zone === 'main' ? '主牌 · ' : '备选 · ') + name(id), a[zone][id] ?? 0, b[zone][id] ?? 0)
    }
  }
  compare('试炼', a.trials.map(name).join('、'), b.trials.map(name).join('、'))
  compare('代表卡', a.cover.map(name).join('、'), b.cover.map(name).join('、'))
  for (const id of new Set([...Object.keys(a.arts), ...Object.keys(a.copies), ...Object.keys(b.arts), ...Object.keys(b.copies)])) {
    compare('卡面 · ' + name(id), appearance(a, id), appearance(b, id))
  }
  return rows
})
function mark() {
  emit('mark')
  source.value = 'marked'
}
</script>

<template>
  <section class="versions" data-l12-tool role="dialog" aria-modal="true" aria-label="版本对比" @keydown.esc.stop="emit('close')">
    <header><h2>版本对比</h2><button data-initial-focus @click="emit('close')">关闭</button></header>
    <p>标记仅保留在本次编辑中。切换牌库或离开页面后清除。</p>
    <div class="actions">
      <select v-model="source" aria-label="对比基准" :disabled="loading" @change="compareVersion">
        <option value="opened">打开时</option>
        <option v-if="saved" value="saved">最近保存</option>
        <option v-if="marked" value="marked">手动标记</option>
        <option v-for="item in versions" :key="item.revision" :value="String(item.revision)">V{{ item.revision }} · {{ item.name }} · {{ new Date(item.updatedAt).toLocaleString('zh-CN') }}</option>
      </select>
      <button v-if="more" :disabled="loading" @click="list">{{ warning ? '重试' : '更早版本' }}</button>
      <button :disabled="loading" @click="mark">{{ marked ? '更新标记' : '标记当前版本' }}</button>
    </div>
    <p v-if="loading" role="status">正在读取历史版本…</p>
    <p v-else-if="warning" role="alert">{{ warning }}</p>
    <p v-else-if="deckId">账号牌库{{ versions.length ? '可从上方选择历史版本' : '暂无旧版' }}，删除牌库会一并删除历史。</p>
    <p v-else>登录并保存到账号牌库后，可跨设备查看历史版本。</p>
    <table>
      <thead><tr><th>变更项</th><th>基准</th><th>当前</th></tr></thead>
      <tbody><tr v-for="(row,i) in changes" :key="i"><td>{{ row.title }}</td><td>{{ row.before === '' ? '—' : row.before }}</td><td>{{ row.after === '' ? '—' : row.after }}</td></tr></tbody>
    </table>
    <p v-if="!loading && !changes.length">与基准一致</p>
    <footer><small>恢复后可撤销，保存前不会覆盖牌库。</small><button :disabled="loading || !changes.length" @click="emit('restore',base)">恢复到基准</button></footer>
  </section>
</template>

<style scoped>
.versions{width:min(94%,580px);max-height:85%;overflow:auto;background:#0d171b;color:#e7eeef;border:1px solid #546869;padding:18px;box-sizing:border-box}
header,footer,.actions{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}
h2{font-size:20px;margin:0}p,small{font-size:13px;color:#b5c3c4}
select{max-width:100%;min-width:0}
button,select{padding:6px 12px;min-height:38px;background:#183139;border:1px solid #456468;color:#d5edeb;color-scheme:dark}
button:disabled{opacity:.5}button:not(:disabled):hover{border-color:#80d4ce}
table{width:100%;table-layout:fixed;border-collapse:collapse;margin:14px 0;font-size:14px}
td,th{text-align:left;padding:9px 4px;border-bottom:1px solid #304044;overflow-wrap:anywhere}
td:last-child{color:#87ddd3}th:first-child{width:42%}
</style>
