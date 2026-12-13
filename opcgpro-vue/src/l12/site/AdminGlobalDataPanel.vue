<script setup lang="ts">
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { ref } from 'vue'
import AdminDrawer from './AdminDrawer.vue'
import GlobalPageVisits from './GlobalPageVisits.vue'
import { type AdminGlobalAnalyticsReport } from '@/l12/platform'
import AdminGlobalAnalyticsSummary from './AdminGlobalAnalyticsSummary.vue'

const historyOpen = ref(false)
const report = ref<AdminGlobalAnalyticsReport | null>(null)
function number(value?: number | null) {
  return value == null ? '—' : new Intl.NumberFormat('zh-CN', { maximumFractionDigits: 2 }).format(value)
}
</script>

<template>
  <section class="global-data">
    <header class="module-head"><div><small>GLOBAL ANALYTICS</small><h2>全局数据</h2><p>按自然日查看活跃、对局、在线与访问历史；当天数据会随新样本更新。</p></div></header>
    <AdminGlobalAnalyticsSummary heading="关键指标" @loading="report = null; historyOpen = false" @loaded="report = $event">
      <template #history><button type="button" v-if="report?.days.length" class="open-history" @click="historyOpen = true">逐日明细</button></template>
      <template #visits><GlobalPageVisits v-if="report" :report="report" /></template>
    </AdminGlobalAnalyticsSummary>
    <AdminDrawer v-if="historyOpen && report" class="history-drawer" title="逐日历史" @close="historyOpen = false">
    <section v-if="report" class="history panel"><header><h3>{{ report.fromDate }} 至 {{ report.toDate }}</h3><span>仅排位与赛事 · UTC 结束日 · 可横向滚动</span></header><div v-horizontal-scroll-arrows="'逐日历史数据'" class="table" tabindex="0" aria-label="逐日历史表格，可横向滚动"><div class="row head"><b>日期</b><b>DAU / WAU / MAU</b><b>对局 日 / 周 / 月</b><b>分钟峰值均值 / 最高在线</b><b>新增活跃 / 其余活跃</b><b>PV</b></div><div v-for="day in [...report.days].reverse()" :key="day.date" class="row"><span>{{ day.date }}</span><span>{{ day.dailyActiveUsers }} / {{ day.weeklyActiveUsers }} / {{ day.monthlyActiveUsers }}</span><span v-if="day.participation">{{ day.dailyMatches }} / {{ day.weeklyMatches }} / {{ day.monthlyMatches }}</span><span v-else>—</span><span v-if="day.sampleMinutes === 0">无样本</span><span v-else>{{ number(day.averageOnline) }} / {{ day.peakOnline }}</span><span>{{ day.newUsers }} / {{ day.returningUsers }}</span><span>{{ day.pageViews }}</span></div></div></section>
    </AdminDrawer>
  </section>
</template>

<style scoped>
.global-data{--line:#33434d;--panel:#0e171f;display:grid;min-width:0;max-width:100%;gap:12px;color:#f2f3ef}.module-head,.panel{box-sizing:border-box;min-width:0;max-width:100%;border:1px solid var(--line);background:var(--panel)}.module-head{padding:20px}.module-head small{color:#dfc46e;font-weight:900;letter-spacing:.12em}.module-head h2{margin:5px 0;font-size:28px}.module-head p{margin:0;color:#8f9da2}.panel{padding:14px}.panel>header{display:flex;justify-content:space-between;gap:12px;padding-bottom:10px;border-bottom:1px solid #2e3d45}.panel h3{margin:0}.panel header span{display:block;margin-top:5px;color:#819097;font-size:12px}.table{max-width:100%;overflow-x:auto;overscroll-behavior-inline:contain;scrollbar-gutter:stable}.table:focus-visible{outline:2px solid #64c8ce;outline-offset:2px}.row{display:grid;min-width:780px;grid-template-columns:110px repeat(5,1fr);gap:8px;padding:10px;border-bottom:1px solid #293840;font-size:12px}.row.head{color:#d8c16f}
.open-history{margin-left:auto;background:#102635;border:1px solid #4f6974;color:#d8eafa;padding:8px 14px;cursor:pointer;font:inherit}.history-drawer{width:min(1060px,100%)}.history .row{font-size:14px;min-width:900px;font-variant-numeric:tabular-nums}.history header{flex-wrap:wrap}
</style>
