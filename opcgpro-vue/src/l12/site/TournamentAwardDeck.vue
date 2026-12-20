<script setup lang="ts">
import { computed, onMounted, ref, shallowRef } from 'vue'
import CardImage from '../CardImage.vue'
import { getEffectiveOperationsPolicy, type AwardList } from '../platform'
import { loadDeckCatalog, validateDeck, type DeckCard } from '../decks'
import { encodeDeckCode } from '../deckCodeCodec'
import { draw, exchange, standardOpening, type Deal } from './tournamentReview'

const props = defineProps<{ list: AwardList; player: string; rules: string; verify: () => Promise<boolean> }>()
defineEmits<{ close: [] }>()
const catalog = shallowRef<DeckCard[]>([])
const current = ref('正在核对现行限制…')
const lookup = computed(() => new Map(catalog.value.map(card => [card.id, card.nameZh])))
const name = (id:string) => lookup.value.get(id) || id
const sections = computed(() => [
  { title:'牌库', ids:props.list.cardIds }, { title:'士气牌库', ids:props.list.moraleIds },
  { title:'专属区', ids:props.list.specialIds },
])
const deck = () => ({...props.list, name:'参赛牌库副本', updatedAt:new Date().toISOString()})
const canDraw = computed(() => standardOpening(props.rules) && props.list.cardIds.length >= 6)
const ring = ref(false), hammer = ref(false), busy = ref(false)
const hand = ref<Deal>()
const chosen = ref<number[]>([])
const note = ref('')
onMounted(async () => {
  try {
    catalog.value = await loadDeckCatalog()
    const policy = await getEffectiveOperationsPolicy()
    current.value = validateDeck(deck(),catalog.value,policy.cardRestrictions) || '符合当前构筑限制'
  } catch { current.value = '暂时无法核对现行限制' }
})
async function act(mode:'draw'|'swap'|'copy') {
  if (busy.value || (mode !== 'copy' && !canDraw.value)) return
  busy.value = true
  note.value = ''
  try {
    if (!await props.verify()) return
    if (mode === 'copy') {
      await navigator.clipboard.writeText(encodeDeckCode(deck()))
      note.value = '已复制牌库码。导入后请另存为私人副本。'
      return
    }
    hand.value = mode === 'draw' ? draw(props.list,ring.value,hammer.value) : exchange(hand.value!,chosen.value)
    chosen.value = []
  } catch { note.value = mode === 'copy' ? '复制失败，请检查剪贴板权限。' : '无法完成试抽，请重新打开牌表。' }
  finally { busy.value = false }
}
function toggle(i:number) {
  chosen.value = chosen.value.includes(i) ? chosen.value.filter(n => n !== i) : [...chosen.value, i]
}
</script>
<template>
  <section class="award" aria-label="参赛牌表">
    <header><strong>{{ player }} · 参赛时锁定的牌表</strong><button @click="$emit('close')">返回赛果</button></header>
    <p>主宰　{{ name(list.masterId) }}　·　参赛规则　{{ rules }}</p>
    <p>现行规则核对　{{ current }}</p>
    <div class="tools"><button :disabled="busy" @click="act('copy')">复制牌库码</button><span>原版只读，修改请导入副本。</span></div>
    <div class="deal">
      <b>起手试抽</b>
      <template v-if="canDraw">
        <p>标准模式从牌库抽 6 张，允许调度一次。士气和专属区不参与抽取。</p>
        <label v-if="list.cardIds.includes('S02-0305')"><input v-model="ring" type="checkbox" :disabled="busy" />下次试抽将安德华拉诺特置入圣物区，起手改为 4 张</label>
        <label v-if="list.masterId === 'S02-03M1' && list.cardIds.includes('S02-0301')"><input v-model="hammer" type="checkbox" :disabled="busy" />下次试抽将 1 张雷神之锤计入起始手牌</label>
        <div class="tools">
          <button class="gold" :disabled="busy" @click="act('draw')">{{ hand ? '重新试抽' : '试抽起手' }}</button>
          <button v-if="hand && !hand.exchanged" :disabled="busy" @click="act('swap')">{{ chosen.length ? '调度 ' + chosen.length + ' 张' : '保留起手' }}</button>
        </div>
        <template v-if="hand">
          <p aria-live="polite">手牌 {{ hand.hand.length }} 张 · 牌库剩余 {{ hand.library.length }} 张 {{ hand.relic ? '· 圣物区 1 张' : '' }} · {{ hand.exchanged ? '调度已结束' : '点选要放回牌库底部的牌' }}</p>
          <div class="cards"><button v-for="(id,i) in hand.hand" :key="i+'-'+id" :aria-pressed="chosen.includes(i)" :disabled="busy || hand.exchanged" @click="toggle(i)">
            <CardImage :card-id="id" :alt="name(id)" intent="board" eager />
            <span>{{ chosen.includes(i) ? '已选 · ' : '' }}{{ name(id) }}</span>
          </button></div>
        </template>
      </template>
      <p v-else>无法确认本场起手规则或可抽数量不足，仅展示参赛牌表。</p>
      <p role="status">{{ note }}</p>
    </div>
    <details v-for="part in sections" :key="part.title">
      <summary>{{ part.title }} · {{ part.ids.length }} 张</summary>
      <ul><li v-for="id in new Set(part.ids)" :key="id">{{ name(id) }} × {{ part.ids.filter(x => x === id).length }}</li></ul>
    </details>
  </section>
</template>
<style scoped>
.award{padding:clamp(10px,2vw,20px);background:#0b171e;border-left:3px solid #d8ba77;overflow-wrap:anywhere;color:#e6eef2}
header,.tools{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap}
strong,b,summary{color:#eed394}summary,label{display:block;cursor:pointer;padding:10px 0}
p,.tools{margin:8px 0;color:#bfced6;font-size:14px;line-height:1.5}p:empty{display:none}
.deal,details{border-top:1px solid #364d58;padding-top:8px;margin-top:8px}
button{font:inherit;font-weight:700;min-height:44px;padding:7px 12px;border:1px solid #57747b;border-radius:0;background:#152931;color:#dcecf0;cursor:pointer}
button:focus-visible{outline:2px solid #78d8d3}.gold{background:#eaca82;color:#12212a}button[aria-pressed=true]{border-color:#f0ce7a;box-shadow:inset 0 0 0 2px #f0ce7a;color:#ffd581}
.cards{display:grid;grid-template-columns:repeat(6,minmax(0,1fr));gap:6px;max-width:820px}
.cards button{display:grid;align-content:start;gap:4px;min-width:0;padding:5px;font-size:13px;overflow-wrap:anywhere}
.cards :deep(img),.cards :deep(picture){display:block;width:100%;height:auto;aspect-ratio:5/7;object-fit:contain}
ul{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(172px,100%),1fr));list-style:none;gap:7px;padding:0}
@media(max-width:660px){.cards{grid-template-columns:repeat(3,minmax(0,1fr))}.tools{justify-content:flex-start}}
</style>
