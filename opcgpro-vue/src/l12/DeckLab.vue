<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import CardChoiceField from './CardChoiceField.vue'
import { effectiveDeckLimit, type DeckCard } from './decks'
import { openingProbabilities } from './deckStatistics'

const props = defineProps<{
  pool: DeckCard[]; copies: DeckCard[]; master: string; busy: boolean; signedIn: boolean; dirty: boolean
}>()
const emit = defineEmits<{ sandbox: [out: string, into: string, amount: number]; swap: [out: string, into: string, amount: number] }>()
const available = computed(() => [...new Map(props.copies.map(c => [c.id,c])).values()])
const a = ref('')
const b = ref('')
const delta = ref(0)
const redraw = ref(6)
const ceiling = ref(2)
const total = computed(() => props.copies.length)
const maxRedraw = computed(() => Math.min(6, Math.max(0, total.value - 6)))
const target = computed(() => available.value.find(card => card.id === a.value))
const other = computed(() => props.pool.find(card => card.id === b.value))
const countA = computed(() => props.copies.filter(c => c.id === a.value).length)
const countB = computed(() => props.copies.filter(c => c.id === b.value).length)
const inBand = (card?: DeckCard) => card?.cost != null && Number.isInteger(card.cost) && card.cost >= 0 && card.cost <= ceiling.value
const band = computed(() => props.copies.filter(inBand).length)
const min = computed(() => other.value ? Math.max(-countA.value, countB.value - effectiveDeckLimit(other.value, props.master)) : 0)
const max = computed(() => target.value ? Math.min(countB.value, effectiveDeckLimit(target.value, props.master) - countA.value) : 0)
watch(() => props.copies, () => {
  if (!target.value) a.value = available.value[0]?.id || ''
  if (!other.value || a.value === b.value) b.value = ''
  delta.value = 0
  redraw.value = Math.min(maxRedraw.value, redraw.value)
}, { immediate: true })
watch([a,b], () => { delta.value = 0 })
function estimate(change: number) {
  const adjustedBand = band.value + change * (Number(inBand(target.value)) - Number(inBand(other.value)))
  return openingProbabilities(total.value, countA.value + change, countB.value - change, adjustedBand, redraw.value)
}
const rows = computed(() => {
  const now = estimate(0), next = estimate(delta.value)
  if (!now || !next) return []
  return [
    { label: '起手有 A', now: now.a, next: next.a },
    ...(other.value ? [
      { label: '起手有 B', now: now.b, next: next.b },
      { label: '起手同时有 A 和 B', now: now.both, next: next.both },
    ] : []),
    { label: '调度后有 A', now: now.redraw, next: next.redraw },
    { label: '起手有 ≤ ' + ceiling.value + ' 费牌', now: now.band, next: next.band },
  ]
})
function trySandbox() {
  const change = other.value ? delta.value : 0
  emit('sandbox', change > 0 ? b.value : a.value, change > 0 ? a.value : b.value, Math.abs(change))
}
function apply() {
  if (!other.value || !target.value || !delta.value || delta.value < min.value || delta.value > max.value) return
  emit('swap', delta.value > 0 ? b.value : a.value, delta.value > 0 ? a.value : b.value, Math.abs(delta.value))
}
const percent = (n: number) => (n * 100).toFixed(2) + '%'
</script>

<template>
  <section class="deck-lab" data-l12-tool aria-label="构筑概率实验室">
    <h3>构筑概率实验室</h3>
    <p v-if="total < 6">当前有 {{ total }} 张可抽主牌，满 6 张即可计算起手概率。</p>
    <template v-else>
      <p>从 {{ total }} 张可抽主牌中不放回抽 6 张。起手没有 A 时才调度，换下的牌在补抽后洗回。费用只统计印刷数值。</p>
      <div class="choices">
        <CardChoiceField v-model="a" label="目标 A" placeholder="选择主牌" :cards="available" :exclude-id="b" required/>
        <CardChoiceField v-model="b" label="对比 B" placeholder="选一张替换牌" :cards="pool" :exclude-id="a"/>
      </div>
      <div class="settings">
        <label>调度 <select v-model.number="redraw"><option v-for="n in maxRedraw + 1" :key="n" :value="n-1">{{ n-1 }} 张</option></select></label>
        <label>费用上限 <select v-model.number="ceiling"><option v-for="n in 9" :key="n" :value="n-1">{{ n-1 }} 费</option></select></label>
      </div>
      <div v-if="other" class="settings">
        <button :disabled="delta <= min" @click="delta--">A 换 B</button>
        <strong>A × {{ countA + delta }}　B × {{ countB - delta }}</strong>
        <button :disabled="delta >= max" @click="delta++">B 换 A</button>
      </div>
      <table aria-live="polite">
        <thead><tr><th>至少 1 张</th><th>当前</th><th v-if="other">试配</th></tr></thead>
        <tbody><tr v-for="row in rows" :key="row.label">
          <td>{{ row.label }}</td><td>{{ percent(row.now) }}</td>
          <td v-if="other" :class="{ up: row.next > row.now, down: row.next < row.now }">{{ percent(row.next) }}</td>
        </tr></tbody>
      </table>
      <div v-if="other" class="settings apply">
        <small>试配不改牌表，应用后可撤销。</small>
        <button :disabled="!delta" @click="delta = 0">重置</button>
        <button :disabled="!delta || busy || !rows.length" @click="apply">应用配比</button>
      </div>
      <div class="settings apply">
        <small>{{ signedIn ? (dirty ? '将先暂存原构筑，再用试配副本练习。' : '带入原画副本，不修改保存的牌库。') : '登录后可用试配副本练习。' }}</small>
        <button :disabled="!signedIn || busy || !rows.length" @click="trySandbox">带入测试沙盒</button>
      </div>
    </template>
  </section>
</template>

<style scoped>
.deck-lab{margin-top:16px;padding:14px;background:#0c1519;border:1px solid #34484e;color:#e3eaeb;min-width:0}
h3{margin:0;font-size:18px}p,small{color:#abbdbe;font-size:13px;line-height:1.6}
.choices{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(210px,100%),1fr));gap:10px}
.settings{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:8px;margin-top:12px;font-size:14px}
.apply{justify-content:flex-end}.apply small{flex:1;min-width:110px}
button,select{padding:5px 9px;min-height:36px;border:1px solid #436067;background:#173035;color:#def4f3;color-scheme:dark}
button:disabled{opacity:.45}button:hover:not(:disabled){border-color:#82d9d7}
table{width:100%;margin-top:12px;border-collapse:collapse;font-size:14px;font-variant-numeric:tabular-nums}
td,th{text-align:right;padding:8px 2px;border-bottom:1px solid #2d4045}
td:first-child,th:first-child{text-align:left}th{color:#b1c6c9}.up{color:#72dcc4}.down{color:#ffac99}
</style>
