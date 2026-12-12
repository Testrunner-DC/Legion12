<script setup lang="ts">
import { computed, ref } from 'vue'
import type { AdminGlobalAnalyticsReport } from '../platform'

const props = defineProps<{ report: AdminGlobalAnalyticsReport }>()
const drawer = ref<HTMLDialogElement | null>(null)
const body = ref<HTMLElement | null>(null)
const fmt = new Intl.NumberFormat('zh-CN')
const number = (n?: number | null) => n == null ? '—' : fmt.format(n)
const pages = computed(() => {
  const report = props.report
  if (report.pageVisitMethod !== 'primary-account-v1') return null
  const total = report.days.reduce((sum, day) => sum + day.pageViews, 0)
  const rows = report.pageViews
  if (!Number.isSafeInteger(total) || total < 0 || !Array.isArray(rows)
    || rows.some(row => !row.key || !row.name || !Number.isSafeInteger(row.views) || row.views < 0)
    || new Set(rows.map(row => row.key)).size !== rows.length
    || rows.reduce((sum, row) => sum + row.views, 0) !== total) return null
  const ranked = rows.map(row => ({
    key: row.key, name: row.name, views: row.views,
    visitors: row.uniqueVisitors != null && Number.isSafeInteger(row.uniqueVisitors)
      && row.uniqueVisitors > 0 && row.uniqueVisitors <= row.views ? row.uniqueVisitors : null,
  })).sort((a, b) => b.views - a.views)
  const top = ranked.slice(0, 5)
  const rest = ranked.slice(5).reduce((sum, row) => sum + row.views, 0)
  return { ranked, top, rest, total }
})
function share(n: number) {
  return pages.value?.total ? (n * 100 / pages.value.total).toFixed(1) + '%' : '—'
}
function show() {
  drawer.value?.showModal()
  body.value?.scrollTo(0, 0)
}
</script>

<template>
  <section class="visits" aria-label="主要页面访问量">
    <header>
      <div><h3>主要页面访问量</h3><span>{{ report.fromDate }} 至 {{ report.toDate }} · UTC</span></div>
      <div v-if="pages" class="tools"><b>共 {{ number(pages.total) }} 次浏览</b>
        <button type="button" aria-haspopup="dialog" @click="show">全部页面与口径</button></div>
    </header>
    <p v-if="!pages" role="status">页面分组口径缺失或与逐日合计不一致，暂不展示排名。</p>
    <p v-else-if="!pages.total">所选日期暂无页面访问记录</p>
    <template v-else>
      <table aria-label="页面浏览量前五名">
        <thead><tr><th>页面</th><th>浏览次数</th><th>去重账号</th><th>浏览占比</th></tr></thead>
        <tbody>
          <tr v-for="item in pages.top" :key="item.key">
            <th scope="row">{{ item.name }}</th><td>{{ number(item.views) }}</td>
            <td>{{ number(item.visitors) }}</td>
            <td><div class="share"><span class="bar"><i :style="{ width: share(item.views) }" /></span>{{ share(item.views) }}</div></td>
          </tr>
          <tr v-if="pages.rest" class="rest"><th scope="row">其余页面</th><td>{{ number(pages.rest) }}</td><td>—</td><td>{{ share(pages.rest) }}</td></tr>
        </tbody>
      </table>
      <p>账号只计已记录的登录访问，缺少记录显示“—”。</p>
    </template>
    <dialog v-if="pages" ref="drawer" aria-label="全部页面与访问口径" @click.self="drawer?.close()">
      <div class="sheet">
        <header><h3>全部页面与访问口径</h3><button type="button" autofocus @click="drawer?.close()">关闭</button></header>
        <div ref="body" class="body">
          <p>{{ report.fromDate }} 至 {{ report.toDate }} · UTC</p>
          <b>{{ pages.ranked.length }} 个主页面 · 共 {{ number(pages.total) }} 次浏览</b>
          <table v-if="pages.ranked.length" aria-label="全部主页面">
            <thead><tr><th>页面</th><th>浏览次数</th><th>去重账号</th><th>浏览占比</th></tr></thead>
            <tbody>
              <tr v-for="item in pages.ranked" :key="item.key">
                <th scope="row">{{ item.name }}</th><td>{{ number(item.views) }}</td>
                <td>{{ number(item.visitors) }}</td><td>{{ share(item.views) }}</td>
              </tr>
            </tbody>
          </table>
          <h4>浏览次数与占比</h4>
          <p>页面切换记为一次浏览，含匿名访问。子路径先归入所属主页面，占比的分母是所选时段全部浏览次数。</p>
          <h4>去重账号</h4>
          <p>同一账号跨天、跨子路径访问同一主页面只计一次。访问不同主页面时分别计数，各行不能相加作为全站访客数。</p>
          <h4>记录覆盖</h4>
          <p>历史账号记录的完整覆盖起点未确认。仅列已记录账号数。“—”可能表示只有匿名访问或缺少记录，不能推断为零人。其余页面的账号数不合计。</p>
        </div>
      </div>
    </dialog>
  </section>
</template>

<style scoped>
.visits{container-type:inline-size;min-width:0;max-width:100%;padding:16px;border:1px solid #33434d;background:#0e171f;color:#dfebef;font-size:14px;line-height:1.55;font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
header,.tools,.share{display:flex;flex-wrap:wrap;align-items:center;gap:8px 14px}
header{justify-content:space-between}
header span,p{color:#a9bdc7;font-size:13px}
h3,h4{margin:0;font-size:16px}
b,h4{color:#f1d08a}
h4{margin-top:18px}
button{min-height:42px;padding:8px 12px;background:#192d38;color:#e2edf0;font:inherit;font-weight:700;border:1px solid #506a75;cursor:pointer}
button:focus-visible{outline:2px solid #65d3d7;outline-offset:2px}
p{margin:8px 0 0;line-height:1.7}
table{border-collapse:collapse;width:100%;table-layout:fixed;margin:10px 0}
th,td{text-align:right;border-bottom:1px solid #2b404c;padding:10px 6px}
th:first-child{text-align:left;padding-left:0}
th:last-child,td:last-child{padding-right:0}
thead th{color:#a9bfca;font-weight:600}
tbody td:first-of-type{font-weight:700}
.share{justify-content:flex-end;flex-wrap:nowrap;gap:10px}
.bar{flex:1;min-width:0;background:#233642;height:6px}
.bar i{display:block;background:#68c7cc;height:100%}
.rest,.rest th{color:#a9bfca;font-weight:400}
dialog{box-sizing:border-box;position:fixed;inset:0 0 0 auto;margin:0;padding:0;width:min(100%,520px);max-width:100%;height:100dvh;max-height:100dvh;border:none;border-left:1px solid #425665;background:#0e1a22;color:#e2edf0;overflow:hidden}
dialog::backdrop{background:#0009}
.sheet{height:100%;display:grid;grid-template-rows:auto minmax(0,1fr)}
.sheet header{background:#162631;padding:12px 16px;padding-top:max(12px,env(safe-area-inset-top))}
.body{container-type:inline-size;overflow:auto;overscroll-behavior:contain;min-width:0;padding:14px 16px max(18px,env(safe-area-inset-bottom))}
.body p:first-child{margin:0 0 8px}
@container (max-width:540px){.bar{display:none}table{font-size:13px}th,td{padding:10px 1px}.tools{justify-content:space-between;width:100%}}
@container (max-width:280px){thead th{font-size:12px}}
</style>
