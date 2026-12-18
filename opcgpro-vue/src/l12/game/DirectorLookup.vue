<script setup lang="ts">
import { computed, nextTick, ref, shallowRef, watch } from 'vue'
import { loadCardArchiveCatalog, loadDeckCatalog, type DeckCard } from '../decks'
import type { DirectorDetail } from './useDirectorStudio'
import CardImage from '../CardImage.vue'

const emit=defineEmits<{select:[card:DirectorDetail]}>()
const dialog=ref<HTMLDialogElement>()
const input=ref<HTMLInputElement>()
const cards=shallowRef<DeckCard[]>([])
const query=ref('')
const page=ref(0)
const loading=ref(false)
const error=ref(false)
const size=12
function norm(str:string){return str.normalize('NFKC').toLowerCase().replace(/[\s-]/g,'')}
const results=computed(()=>{
  const q=norm(query.value)
  if(!q) return cards.value
  return cards.value.filter(c=>[c.nameZh,c.id,c.number].some(x=>x && norm(x).includes(q)))
})
const shown=computed(()=>results.value.slice(page.value*size,(page.value+1)*size))
watch(query,()=>{page.value=0})
async function open(){
  dialog.value?.showModal()
  await nextTick()
  input.value?.select()
  if(cards.value.length || loading.value) return
  loading.value=true
  error.value=false
  try {
    const catalog=await loadDeckCatalog()
    // Include playable cards and approved alternate printings, never session hands.
    const archive=await loadCardArchiveCatalog().catch(()=>[])
    cards.value=[...new Map([...catalog,...archive].map(c=>[c.id,c])).values()]
    error.value=!cards.value.length
  } catch {error.value=true}
  finally {loading.value=false}
}
function select(c:DeckCard) {
  emit('select',{cardId:c.id,name:c.nameZh,imageUrl:c.imageUrl,effectText:c.effect})
  dialog.value?.close()
}
</script>
<template>
  <button class="lookup-open" @click="open">查单卡</button>
  <dialog ref="dialog" class="card-lookup" aria-label="查询单卡" @keydown.stop>
    <div><h2>查询单卡</h2>
      <input ref="input" v-model="query" type="search" placeholder="卡名或编号" aria-label="卡名或编号"
        @keydown.enter.prevent="!$event.isComposing && shown.length===1 && select(shown[0])">
      <button @click="dialog?.close()">返回</button>
    </div>
    <section v-if="shown.length">
      <button v-for="c in shown" :key="c.id" @click="select(c)">
        <CardImage :card-id="c.id" :legacy-url="c.imageUrl" :alt="c.nameZh" intent="board" eager />
        <b>{{ c.nameZh }}</b><small>{{ c.id }}</small>
      </button>
    </section>
    <p v-else>{{ loading?'正在加载卡库':error?'卡库加载失败，请重新打开':'未找到匹配的卡牌' }}</p>
    <div><span>选择卡牌后仅预览，点击「播出特写」上屏</span>
      <button :disabled="!page" @click="page--">上一页</button>
      {{ page+1 }} / {{ Math.max(1,Math.ceil(results.length/size)) }}
      <button :disabled="(page+1)*size>=results.length" @click="page++">下一页</button>
    </div>
  </dialog>
</template>
