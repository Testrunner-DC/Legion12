<script setup lang="ts">
import { awardCopyTitle } from './deckChecklist'
import { computed, onBeforeUnmount, onMounted, ref, shallowRef } from 'vue'
import { useRouter } from 'vue-router'
import { deckEditorQuery } from './deckEditorNavigation'
import { getEffectiveOperationsPolicy, platformState, type AwardList } from '../platform'
import { captureDeckAccountGuard, loadDeckCatalog, saveDeck, uniqueDeckCopyName, validateDeck, type DeckCard } from '../decks'
import { encodeDeckCode } from '../deckCodeCodec'

const props = defineProps<{ list: AwardList; code: string; player: string; rules: string; verify: () => Promise<boolean> }>()
defineEmits<{ close: [] }>()
const catalog = shallowRef<DeckCard[]>([])
const current = ref('正在核对现行限制…')
const lookup = computed(() => new Map(catalog.value.map(card => [card.id, card.nameZh])))
const name = (id:string) => lookup.value.get(id) || id
const sections = computed(() => [
  { title:'牌库', ids:props.list.cardIds }, { title:'士气牌库', ids:props.list.moraleIds },
  { title:'专属区', ids:props.list.specialIds },
])
const router = useRouter()
const busy = ref(false)
const note = ref('')
let closed = false
onBeforeUnmount(() => { closed = true })

function privateCopy(title = '参赛牌库副本') {
  const { masterId, cardIds, moraleIds, specialIds } = props.list
  return {
    name: title, masterId, cardIds: [...cardIds], moraleIds: [...moraleIds], specialIds: [...specialIds],
    updatedAt: new Date().toISOString(),
  }
}
onMounted(async () => {
  try {
    catalog.value = await loadDeckCatalog()
    const policy = await getEffectiveOperationsPolicy()
    current.value = validateDeck(privateCopy(), catalog.value, policy.cardRestrictions) || '符合当前构筑限制'
  } catch { current.value = '暂时无法核对现行限制' }
})
async function act(mode: 'import' | 'copy') {
  if (busy.value) return
  const accountCurrent = captureDeckAccountGuard()
  const valid = () => !closed && accountCurrent()
  busy.value = true
  note.value = ''
  try {
    if (!await props.verify() || !valid()) return
    if (mode === 'copy') {
      await navigator.clipboard.writeText(encodeDeckCode(privateCopy()))
      if (valid()) note.value = '已复制牌库码。'
      return
    }
    const error = validateDeck(privateCopy(), catalog.value)
    if (error) { note.value = '无法直接导入。' + error; return }
    const title = await uniqueDeckCopyName(awardCopyTitle(props.code), valid)
    if (!valid() || !await props.verify() || !valid()) return
    const saved = await saveDeck(privateCopy(title))
    if (!valid()) return
    note.value = '已导入《' + saved.name + '》，可在我的牌库中打开。'
    await router.push({ path: '/deck-editor', query: deckEditorQuery(undefined, saved.name, undefined, saved.id) })
  } catch {
    if (valid() && !note.value) note.value = mode === 'copy' ? '复制失败，请检查剪贴板权限。' : '导入失败，请检查我的牌库后重试。'
  } finally { busy.value = false }
}
</script>
<template>
  <section class="award" aria-label="参赛牌表">
    <header><strong>{{ player }} · 参赛时锁定的牌表</strong><button @click="$emit('close')">返回赛果</button></header>
    <p>主宰　{{ name(list.masterId) }}　·　参赛规则　{{ rules }}</p>
    <p>现行规则核对　{{ current }}</p>
    <div class="tools">
      <button class="gold" :disabled="busy || !catalog.length" @click="act('import')">导入我的牌库并打开构筑</button>
      <button :disabled="busy" @click="act('copy')">复制牌库码</button>
    </div>
    <p>{{ platformState.account ? '导入会新建私人副本，参赛牌表保持不变。' : '访客副本仅保存在此浏览器，参赛牌表保持不变。' }}</p>
    <p role="status">{{ note }}</p>
    <details v-for="(part,index) in sections" :key="part.title" :open="index === 0">
      <summary>{{ part.title }} · {{ part.ids.length }} 张</summary>
      <ul><li v-for="id in new Set(part.ids)" :key="id">{{ name(id) }} × {{ part.ids.filter(x => x === id).length }}</li></ul>
    </details>
  </section>
</template>
<style scoped>
.award{padding:clamp(10px,2vw,20px);background:#0b171e;border-left:3px solid #d8ba77;overflow-wrap:anywhere;color:#e6eef2}
header,.tools{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap}
strong,summary{color:#eed394}summary{display:block;cursor:pointer;padding:10px 0}
p,.tools{margin:8px 0;color:#bfced6;font-size:14px;line-height:1.5}p:empty{display:none}
details{border-top:1px solid #364d58;padding-top:8px;margin-top:8px}
button{font:inherit;font-weight:700;min-height:44px;padding:7px 12px;border:1px solid #57747b;border-radius:0;background:#152931;color:#dcecf0;cursor:pointer}
button:focus-visible{outline:2px solid #78d8d3}.gold{background:#eaca82;color:#12212a}
ul{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(172px,100%),1fr));list-style:none;gap:7px;padding:0}
@media(max-width:660px){.tools{justify-content:flex-start}}
</style>
