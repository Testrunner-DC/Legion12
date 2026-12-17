<script setup lang="ts">
import { computed, ref } from 'vue'
import { percent, rate, type BalanceScope, type BalanceReport } from './balanceOverview'

const props=defineProps<{report:BalanceReport;scope:BalanceScope}>()
const selected=ref('')
const rows=computed(()=>{
  if(!props.report.daily?.length || !props.scope.from || !props.scope.to) return []
  const start=Date.parse(props.scope.from)
  const days=(Date.parse(props.scope.to)-start)/86400000+1
  if (!Number.isSafeInteger(days) || days<2 || days>31) return []
  const byDay=new Map(props.report.daily.map(x=>[x.day,x]))
  return Array.from({length:days},(_,i)=>{
    const day=new Date(start+i*86400000).toISOString().slice(0,10)
    const value=byDay.get(day)
    return {day,matches:value?.matches ?? 0,n:value?.firstSamples ?? 0,
      first:value?rate(value.firstWins,value.firstSamples,props.report.minimum):null}
  })
})
const peak=computed(()=>Math.max(1,...rows.value.map(x=>x.matches)))
const current=computed(()=>rows.value.find(x=>x.day===selected.value) ?? rows.value.at(-1))
</script>
<template>
  <section v-if="current" class="daily">
    <header>
      <h3>每日有效排位</h3>
      <span aria-live="polite">{{ current.day }}　{{ current.matches }} 场 · 先手 {{ percent(current.first) }}（{{ current.n }} 份）</span>
    </header>
    <div class="plot" aria-label="每日有效排位场数，选择日期查看先手胜率">
      <button v-for="d in rows" :key="d.day" :aria-pressed="current===d"
        :aria-label="d.day+' '+d.matches+' 场，先手 '+percent(d.first)" @focus="selected=d.day"
        @mouseenter="selected=d.day" @click="selected=d.day">
        <i :style="{height: d.matches ? Math.max(3,100*d.matches/peak)+'%':'0'}"></i>
      </button>
    </div>
    <footer><span>{{ scope.from.slice(5) }}</span><span>最高 {{ peak }} 场 · 先手少于 {{ report.minimum }} 份不显示胜率</span><span>{{ scope.to.slice(5) }}</span></footer>
  </section>
</template>
<style scoped>
.daily{border:1px solid #30444e;background:linear-gradient(125deg,#142732,#0b161f);border-radius:10px;padding:12px 15px}
header,footer{display:flex;gap:4px 10px;align-items:center;justify-content:space-between;flex-wrap:wrap}
h3{font-size:16px;color:#f1d399;margin:0}header span{color:#d2e2e7}footer{font-size:12px;color:#a9bbc4}
.plot{display:flex;height:80px;align-items:stretch;border-bottom:1px solid #385360;margin:10px 0 6px;background:repeating-linear-gradient(to bottom, #36556850 0 1px,transparent 1px 33.333%)}
button{padding:0;display:flex;align-items:end;justify-content:center;background:none;border:none;flex:1;cursor:pointer;min-width:0}
i{background:#347f80;display:block;width:75%;max-width:64px;border-radius:2px 2px 0 0}
button[aria-pressed=true] i{background:#8fe4d2}button[aria-pressed=true]{background:#79dbcc1a}
button:focus-visible{outline:2px solid #ffda8c;outline-offset:-1px}
@media(max-width:460px){.daily{padding:10px}header span{font-size:13px}footer span:nth-child(2){order:3;width:100%;text-align:center}}
</style>
