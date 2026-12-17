<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { persistentLocalStorage } from './browserStorage'
import { deploymentBasePath } from './deploymentBase'

const props = defineProps<{
  account?: string; match: string; source: string; step: number; total: number; disabled: boolean
}>()
defineEmits<{ seek: [step: number] }>()
interface Bookmark { step: number; note: string }
const key = computed(() => 'l12:replay-marks:v1:' + JSON.stringify([
  deploymentBasePath, props.account || null, props.source, props.match, props.total,
]))
const open = ref(false)
const marks = ref<Bookmark[]>([])
const current = computed(() => marks.value.find(m => m.step === props.step))
const text = ref('')
const error = ref('')
const failed = ref(false)
let previous: string | null = null
function read() {
  marks.value = []
  text.value = error.value = ''
  failed.value = false
  try {
    previous = persistentLocalStorage.getItem(key.value)
    if (previous == null) return
    const items: Bookmark[] = JSON.parse(previous)
    if (!Array.isArray(items) || items.some(m => !m || !Number.isSafeInteger(m.step) || m.step < 0
      || m.step >= props.total || typeof m.note !== 'string' || m.note.length > 200)
      || new Set(items.map(m => m.step)).size !== items.length) throw Error()
    marks.value = items
    text.value = current.value?.note ?? ''
  } catch {
    failed.value = true
    error.value = '本机书签读取失败，已保留原记录。'
  }
}
watch(key, read, { immediate:true, flush:'sync' })
watch(() => props.step, () => { text.value = current.value?.note ?? '' })
function changed() {
  failed.value = true
  error.value = '其他页面已修改书签。请重新读取后再编辑。'
}
function sync(event: StorageEvent) { if (event.key === key.value || event.key === null) changed() }
onMounted(() => window.addEventListener('storage', sync))
onBeforeUnmount(() => window.removeEventListener('storage', sync))
function write(remove = false) {
  if (props.disabled || failed.value) return
  const next = marks.value.filter(m => m.step !== props.step)
  if (!remove) next.push({step: props.step, note: text.value.trim()})
  next.sort((a,b) => a.step - b.step)
  try {
    if (persistentLocalStorage.getItem(key.value) !== previous) return changed()
    const raw = next.length ? JSON.stringify(next) : null
    if (raw) persistentLocalStorage.setItem(key.value, raw)
    else persistentLocalStorage.removeItem(key.value)
    previous = raw
    marks.value = next
    text.value = current.value?.note ?? ''
    error.value = ''
  } catch {
    error.value = '本机保存失败，请检查浏览器空间与存储权限。'
  }
}
</script>
<template>
  <details class="bookmarks" @toggle="open = ($event.target as HTMLDetailsElement).open">
    <summary>我的书签 · {{ marks.length }}</summary>
    <template v-if="open">
    <small>仅存在本机，链接和回放文件不含笔记。</small>
    <form @submit.prevent="write()">
      <input v-model="text" aria-label="步骤笔记" maxlength="200" :placeholder="'第 ' + (step+1) + ' 步 · 可选笔记'" />
      <button type="submit" :disabled="disabled || failed">{{ current ? '更新书签' : '添加书签' }}</button>
      <button v-if="current" type="button" :disabled="disabled || failed" @click="write(true)">删除</button>
    </form>
    <p v-if="error" role="alert">{{ error }} <button v-if="failed" @click="read">重新读取</button></p>
    <div class="marks">
      <button v-for="item in marks" :key="item.step" :disabled="disabled" :aria-pressed="item.step === step" @click="$emit('seek',item.step)">
        第 {{ item.step+1 }} 步 · {{ item.note || '已标记' }}
      </button>
    </div>
    </template>
  </details>
</template>
<style scoped>
.bookmarks{flex:none;border-block:1px solid #465962;padding:6px 0;min-width:0}
summary{cursor:pointer;color:#90dfd9;font-weight:bold;line-height:26px}
small{color:#b0c4c8}
form{display:flex;gap:6px;margin:6px 0}
input{min-width:0;flex:1;background:#0c1c22;border:1px solid #567479;color:white;padding:6px}
button{background:#18333b;border:1px solid #42606c;min-height:35px;color:#e0f0f0}
button:hover,button[aria-pressed=true]{border-color:#82d9d3}
.marks{display:grid;gap:4px;max-height:104px;overflow:auto}
.marks button{text-align:left;overflow-wrap:anywhere}
p{color:#edbf95}
</style>
