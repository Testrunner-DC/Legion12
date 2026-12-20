<script setup lang="ts">
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import { rankRows } from './analyticsOrder'
import { computed, ref } from 'vue'
import { percent, rate, type BalanceReport } from './balanceOverview'
const props=defineProps<{report:BalanceReport; name:(id:string)=>string}>()
defineEmits<{inspect:[id:string,opponent:string]}>()
type Pair = BalanceReport['matchups'][number]
const order = ref('')
const names = computed(()=>{
  const masters = props.report.masters.slice().sort((a,b)=>b.samples-a.samples || a.masterId.localeCompare(b.masterId))
  const totals = new Map<string,{wins:number;n:number}>()
  for(const p of props.report.matchups){
    if(p.masterId===p.opponentMasterId) continue
    const t = totals.get(p.masterId) ?? {wins:0,n:0}
    totals.set(p.masterId,{wins:t.wins+p.wins,n:t.n+p.samples})
  }
  return rankRows(masters,order.value,{
    samples:m=>m.samples,
    win:m=>{const t=totals.get(m.masterId); return t ? rate(t.wins,t.n,props.report.minimum) : null},
    count:m=>totals.get(m.masterId)?.n ?? 0
  }).map(x=>x.masterId)
})
const matrix = computed(()=>{
  const rows = new Map<string,Map<string,Pair>>()
  for(const pair of props.report.matchups){
    if (pair.masterId===pair.opponentMasterId) continue
    if (!rows.has(pair.masterId)) rows.set(pair.masterId,new Map())
    rows.get(pair.masterId)!.set(pair.opponentMasterId,pair)
  }
  return names.value.map(id=>({id,cells:names.value.map(other=>{
    const p=rows.get(id)?.get(other)
    const wr=p ? rate(p.wins,p.samples,props.report.minimum) : null
    const label=id===other?'镜像':!p?'无样本':wr==null?'样本不足':percent(wr)
    return {other,p,wr,label,tone:wr==null?'':wr>=.65?'high':wr<=.35?'low':wr>=.55?'adv':wr<=.45?'dis':''}
  })}))
})
const selected = ref<Pair>()
const extremes = computed(()=>props.report.matchups.filter(
  x=>x.masterId!==x.opponentMasterId && x.samples>=props.report.minimum && x.wins/x.samples>=.65))
const weighted = computed(()=>extremes.value.reduce((n,p)=>n+p.samples,0))
const split = (w?:number|null,n?:number|null)=>percent(rate(w??0,n??0,props.report.minimum))
</script>
<template>
  <section class="table-box">
    <h3>主宰对阵胜率</h3>
    <AnalyticsSort label="主宰矩阵双轴" v-model="order" :options="{samples:'使用量',win:'非镜像胜率',count:'非镜像样本数'}"/>
    <p>默认按使用量排列，两轴同步。横行对纵列，灰色为不足 {{ report.minimum }} 份，— 为无样本或镜像。<span class="green">青色 ≥ 55%</span> · <span class="red">红色 ≤ 45%</span>。</p>
    <p>胜率达到 65% 的 {{ extremes.length }} 组优势对阵，优势方样本合计 {{ weighted }} 份。未校正玩家重复出场。</p>
    <div tabindex="0" class="rail" role="region" aria-label="可滚动对阵矩阵">
      <table>
        <thead><tr><th scope="col">己方 / 对手</th><th scope="col" v-for="id in names" :key="id"><AnalyticsCard :id="id" :name="name(id)"/></th></tr></thead>
        <tbody><tr v-for="row in matrix" :key="row.id"><th scope="row"><AnalyticsCard :id="row.id" :name="name(row.id)"/></th>
          <td v-for="c in row.cells" :key="c.other" :class="c.tone">
            <button v-if="c.p" type="button" @click="selected=c.p" :aria-pressed="selected===c.p"
              :aria-label="name(row.id)+' 对 '+name(c.other)+' · '+c.label+' · '+c.p.samples+' 份'">
              {{ c.wr==null?'不足':percent(c.wr) }}<small>{{ c.p.samples }} 份</small>
            </button>
            <span v-else :aria-label="c.label">—</span>
          </td>
        </tr></tbody>
      </table>
    </div>
    <div v-if="selected" class="detail" aria-live="polite">
      <strong><AnalyticsCard :id="selected.masterId" :name="name(selected.masterId)"/> 对 <AnalyticsCard :id="selected.opponentMasterId" :name="name(selected.opponentMasterId)"/> · {{ selected.wins }} 胜 / {{ selected.samples }} 份</strong>
      <span>先手 {{ split(selected.firstWins,selected.firstSamples) }} · 后手 {{ split(selected.secondWins,selected.secondSamples) }}</span>
      <button @click="$emit('inspect',selected.masterId,selected.opponentMasterId)">复核此对阵 ↗</button>
    </div>
    <p v-else>选择格子查看样本与先后手。可横向滚动查看其余主宰。</p>
  </section>
</template>
<style scoped>
.table-box{border:1px solid #30444e;background:#0e1b24;border-radius:10px;padding:12px}
h3,p{margin:0 0 8px}h3{font-size:16px;color:#f1d399}p,small{color:#b5c6cd;font-size:13px}small{display:block;font-size:12px}
.green{color:#76e3ce}.red{color:#ffada1}
.rail{overflow:auto;max-height:min(64dvh,640px);overscroll-behavior:contain;isolation:isolate;margin-bottom:10px}
table{border-collapse:separate;border-spacing:2px;font-size:13px;line-height:1.4;font-variant-numeric:tabular-nums;min-width:100%;text-align:center}
th{position:sticky;background:#203342;z-index:1;padding:5px;min-width:70px;max-width:120px}
thead th{top:0}th:first-child{left:0}thead th:first-child{z-index:2}
td{background:#182833;padding:0;color:#9eb2bd}td[class=""]{background:#223644;color:#aebec7}
td.adv{background:#16433f;color:#a8f7df}td.high{background:#135c50;color:#d8fff0}
td.dis{background:#50323b;color:#ffd5cb}td.low{background:#773f40;color:#ffefe2}
td[class]:not([class=""]) small{color:inherit}
button{display:block;cursor:pointer;font:inherit;color:inherit;border:0;padding:6px;background:transparent;width:100%;min-width:68px}
.rail:focus-visible,button:focus-visible,button[aria-pressed=true],button:hover{outline:2px solid #f1d399;outline-offset:-2px}
.detail{display:flex;flex-wrap:wrap;align-items:center;gap:8px 16px}
.detail button{background:#15353b;color:#a3e3da;border:1px solid #4b9d9a;border-radius:6px;width:auto}
</style>
