<script setup lang="ts">
import { computed, onMounted, onBeforeUnmount, ref } from 'vue'
import AnalyticsCard from './AnalyticsCard.vue'
import { percent, points, rate, type BalanceCardRow } from './balanceOverview'

const props = defineProps<{
  card: BalanceCardRow; name: string; url?: string; master: string
  samples: number; minimum: number; period: string; version: string
}>()
const emit = defineEmits<{ close: []; detail: [id: string] }>()
const drawer = ref<HTMLDialogElement>()
const comparable = computed(() => {
  const c = props.card
  return c.delta == null || c.comparisonWinRate == null ? null : c.comparisonWinRate + c.delta
})
function detail() {
  drawer.value?.close()
  emit('detail', props.card.id)
}
onMounted(() => drawer.value?.showModal())
onBeforeUnmount(() => drawer.value?.close())
</script>

<template>
  <dialog ref="drawer" aria-label="单卡对照依据" @click.self="drawer?.close()" @close="emit('close')">
    <article>
      <header>
        <AnalyticsCard :id="card.id" :name="name" :url="url"/>
        <button autofocus @click="drawer?.close()">关闭</button>
      </header>
      <main>
        <p>{{ master }} · 有效排位 {{ samples }} 份<br>{{ period }} · {{ version }}</p>
        <h3>{{ card.reason || card.evidence }}</h3>
        <p v-if="card.reason">{{ card.agrees ? '双项同向 · ' : '' }}{{ card.evidence }}。携带差绝对值达到 5 个百分点或上手差绝对值达到 8 个百分点时列入关注。</p>
        <p>收录 {{ card.n }} / {{ samples }} 份（{{ percent(card.n/samples) }}），携带胜率 {{ percent(rate(card.wins,card.n,minimum)) }}。</p>
        <h3>携带差　{{ points(card.delta) }}</h3>
        <dl>
          <dt>同条件携带</dt><dd>{{ card.carried ?? '—' }} 份 · {{ percent(comparable) }}</dd>
          <dt>未携带（加权）</dt><dd>{{ card.compared ?? '—' }} 份 · {{ percent(card.comparisonWinRate) }}</dd>
        </dl>
        <p>按双方主宰、先后手和卡效版本分组。未携带胜率按各组携带份数加权，排除 {{ card.excluded ?? '—' }} 份缺少对照的携带样本。差异仅表示关联。</p>
        <h3>上手差　{{ points(card.hand) }}</h3>
        <dl>
          <dt>上手</dt><dd>{{ card.gihSamples }} 份 · {{ percent(card.hand == null ? null : card.gihWinRate) }}</dd>
          <dt>确认未上手</dt><dd>{{ card.gnsSamples }} 份 · {{ percent(card.hand == null ? null : card.gnsWinRate) }}</dd>
          <dt>有效覆盖</dt><dd>{{ percent(card.coverage) }}</dd>
        </dl>
        <p v-if="card.hand != null && card.interval">上手差区间 {{ points(card.interval.low) }} 至 {{ points(card.interval.high) }}。</p>
        <p>上手情况未知 {{ card.unknownHandSamples }} 份，未开始 {{ card.notStartedSamples }} 份。两项对照均需每组至少 {{ minimum }} 份。</p>
        <h3>样本来源</h3>
        <p>{{ card.note }}</p>
      </main>
      <footer><button @click="detail">查看单卡详情 ↗</button></footer>
    </article>
  </dialog>
</template>

<style scoped>
dialog{position:fixed;inset:0 0 0 auto;width:min(460px,100%);max-width:100%;height:100dvh;max-height:100dvh;margin:0;padding:0;border:0;border-left:1px solid #405961;background:#0d1922;color:#e1edf1;overflow:hidden}
dialog::backdrop{background:#0009}
article{height:100%;display:grid;grid-template-rows:auto minmax(0,1fr) auto;font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
header,footer{display:flex;align-items:center;justify-content:space-between;gap:10px;padding:14px 18px;background:#152733}
main{padding:16px 18px;overflow:auto;overscroll-behavior:contain}
h3{color:#f1d399;font-size:15px;margin:18px 0 8px}
p{font-size:13px;color:#b8cdd6;margin:6px 0;line-height:1.65}
dl{display:grid;grid-template-columns:1fr auto;gap:7px;margin:10px 0;font-size:14px}
dd{margin:0;text-align:right}
button{flex:none;background:#10232b;color:#d2e2e7;border:1px solid #39616b;border-radius:6px;padding:8px 12px;cursor:pointer}
footer button{width:100%;color:#91dedb}
button:hover,button:focus-visible{border-color:#91dedb}
</style>
