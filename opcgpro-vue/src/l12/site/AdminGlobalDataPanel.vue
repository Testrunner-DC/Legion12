<script setup lang="ts">
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, ref } from 'vue'
import { type AdminGlobalAnalyticsReport } from '@/l12/platform'
import AdminGlobalAnalyticsSummary from './AdminGlobalAnalyticsSummary.vue'

const report = ref<AdminGlobalAnalyticsReport | null>(null)
function number(value?: number | null) {
  return value == null ? '—' : new Intl.NumberFormat('zh-CN', { maximumFractionDigits: 2 }).format(value)
}
function percent(value?: number | null) {
  return value == null || !Number.isFinite(value) ? '—' : `${value.toFixed(1)}%`
}
const latest = computed(() => {
  const days = report.value?.days ?? []
  for (let index = days.length - 1; index >= 0; index -= 1) if (days[index].dailyActiveUsers > 0) return days[index]
  return days.at(-1) ?? null
})
const insight = computed(() => {
  const day = latest.value
  if (!day) return null
  const participants = day.matchParticipants ?? 0
  const dau = day.dailyActiveUsers || 0
  return {
    matchesPerUser: dau > 0 ? day.dailyMatches / dau : null,
    bystanderRate: dau > 0 ? Math.max(0, dau - participants) * 100 / dau : null,
    participants,
    newRegistered: day.newRegisteredUsers ?? 0,
    returningShare: (day.newUsers + day.returningUsers) > 0
      ? day.returningUsers * 100 / (day.newUsers + day.returningUsers) : null,
  }
})
const retention = computed(() => {
  const rows = report.value?.retention ?? []
  for (let index = rows.length - 1; index >= 0; index -= 1) if (rows[index].cohort > 0) return rows[index]
  return rows.at(-1) ?? null
})
const topPages = computed(() => {
  const rows = report.value?.pageViews ?? []
  const total = rows.reduce((sum, row) => sum + row.views, 0)
  const top = rows.slice(0, 5).map(row => ({ ...row, share: total > 0 ? row.views * 100 / total : 0 }))
  const rest = rows.slice(5).reduce((sum, row) => sum + row.views, 0)
  return { rows: top, rest, restShare: total > 0 ? rest * 100 / total : 0, total }
})
</script>

<template>
  <section class="global-data">
    <header class="module-head"><div><small>GLOBAL ANALYTICS</small><h2>全局数据</h2><p>按自然日查看活跃、对局、在线与访问历史；当天数据会随新样本更新。</p></div></header>
    <AdminGlobalAnalyticsSummary heading="关键指标" @loaded="report = $event"/>
    <section v-if="insight && latest" class="panel insight"><header><h3>代表性指标</h3><span>以 {{ latest.date }} 为样本日；比例类指标比原始计数更能说明问题</span></header>
      <div class="cards">
        <article title="当日对局数 ÷ 当日活跃玩家，衡量参与深度"><small>人均对局</small><b>{{ number(insight.matchesPerUser) }}</b></article>
        <article title="当日活跃但没有完成任何对局的玩家占比，衡量只看不打的比例"><small>零对局占比</small><b>{{ percent(insight.bystanderRate) }}</b><em>{{ insight.participants }} 人打过</em></article>
        <article title="次日留存：当日活跃玩家中第二天仍活跃的比例"><small>次日留存</small><b>{{ percent(retention?.nextDayRate) }}</b><em>样本 {{ retention?.cohort ?? 0 }} 人</em></article>
        <article title="7 日留存：当日活跃玩家中第 7 天仍活跃的比例"><small>7 日留存</small><b>{{ percent(retention?.day7Rate) }}</b><em>回流 {{ retention?.day7Retained ?? 0 }} 人</em></article>
        <article title="当日活跃玩家中回访用户（非当日注册）的占比"><small>回访占比</small><b>{{ percent(insight.returningShare) }}</b></article>
        <article title="当日新注册账号数（含未活跃者）"><small>新注册</small><b>{{ number(insight.newRegistered) }}</b></article>
      </div>
    </section>
    <section v-if="report" class="history panel"><header><h3>逐日历史</h3><span>可按原始日记录追溯 · 表格可横向滚动</span></header><div v-horizontal-scroll-arrows="'逐日历史数据'" class="table" tabindex="0" aria-label="逐日历史表格，可横向滚动"><div class="row head"><b>日期</b><b>DAU / WAU / MAU</b><b>对局 日 / 周 / 月</b><b>平均 / 峰值在线</b><b>新增 / 回访</b><b>PV</b></div><div v-for="day in [...report.days].reverse()" :key="day.date" class="row"><span>{{ day.date }}</span><span>{{ day.dailyActiveUsers }} / {{ day.weeklyActiveUsers }} / {{ day.monthlyActiveUsers }}</span><span>{{ day.dailyMatches }} / {{ day.weeklyMatches }} / {{ day.monthlyMatches }}</span><span>{{ number(day.averageOnline) }} / {{ day.peakOnline }}</span><span>{{ day.newUsers }} / {{ day.returningUsers }}</span><span>{{ day.pageViews }}</span></div></div></section>
    <section v-if="report" class="panel pages"><header><h3>页面访问量（前 5）</h3><span>{{ report.pageViewScopeNote || '页面访问量是页面切换次数，不代表人数；路径已移除查询参数。' }}</span></header><article v-for="item in topPages.rows" :key="item.path"><code>{{ item.path }}</code><span class="bar"><i :style="{ width: item.share + '%' }" /></span><b>{{ item.views }}</b><em>{{ percent(item.share) }}</em></article><article v-if="topPages.rest > 0" class="rest"><code>其他 {{ Math.max(0, (report.pageViews.length - 5)) }} 个路径</code><span class="bar"><i :style="{ width: topPages.restShare + '%' }" /></span><b>{{ topPages.rest }}</b><em>{{ percent(topPages.restShare) }}</em></article><p v-if="!report.pageViews.length" class="empty">所选日期暂无页面访问记录</p></section>
  </section>
</template>

<style scoped>
.global-data{--line:#33434d;--panel:#0e171f;display:grid;min-width:0;max-width:100%;gap:12px;color:#f2f3ef}.module-head,.panel{box-sizing:border-box;min-width:0;max-width:100%;border:1px solid var(--line);background:var(--panel)}.module-head{padding:20px}.module-head small{color:#dfc46e;font-weight:900;letter-spacing:.12em}.module-head h2{margin:5px 0;font-size:28px}.module-head p{margin:0;color:#8f9da2}.panel{padding:14px}.panel>header{display:flex;justify-content:space-between;gap:12px;padding-bottom:10px;border-bottom:1px solid #2e3d45}.panel h3{margin:0}.panel header span{display:block;margin-top:5px;color:#819097;font-size:12px}.table{max-width:100%;overflow-x:auto;overscroll-behavior-inline:contain;scrollbar-gutter:stable}.table:focus-visible{outline:2px solid #64c8ce;outline-offset:2px}.row{display:grid;min-width:780px;grid-template-columns:110px repeat(5,1fr);gap:8px;padding:10px;border-bottom:1px solid #293840;font-size:12px}.row.head{color:#d8c16f}.pages article{display:flex;justify-content:space-between;gap:12px;padding:9px;border-bottom:1px solid #293840}.pages code{min-width:0;color:#9cccd0;overflow-wrap:anywhere}.pages b{color:#dfc46e}.empty{margin:10px 0 0;padding:14px;border:1px dashed #40515b;color:#84949a}
</style>
