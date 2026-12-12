<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { AdminGlobalAnalyticsReport, AdminRetentionDay } from '../platform'

const props = defineProps<{ report: AdminGlobalAnalyticsReport }>()
const drawer = ref<HTMLDialogElement | null>(null)
const body = ref<HTMLElement | null>(null)
const mode = ref(0)
const periods = [1, 7] as const
const fmt = new Intl.NumberFormat('zh-CN')
const valid = computed(() => /^\d{4}-\d{2}-\d{2}$/.test(props.report.retentionThrough ?? '')
  && Array.isArray(props.report.registrationRetention) && Array.isArray(props.report.retention))

function cell(date: string, offset: 1 | 7, row?: AdminRetentionDay) {
  const target = new Date(Date.parse(date + 'T00:00:00Z') + offset * 86400000).toISOString().slice(0, 10)
  const cohort = row?.cohort ?? 0
  const n = offset === 1 ? row?.nextDayRetained : row?.day7Retained
  const percent = offset === 1 ? row?.nextDayRate : row?.day7Rate
  const pending = target > (props.report.retentionThrough ?? '')
  const known = !pending && cohort > 0 && typeof n === 'number' && Number.isInteger(n)
    && n >= 0 && n <= cohort && typeof percent === 'number' && Number.isFinite(percent)
    && Math.abs(percent - n * 100 / cohort) <= 0.050001
  return {
    date, target, known, cohort,
    value: known ? percent.toFixed(1) + '%' : cohort && pending ? '观察中' : '—',
    note: known ? fmt.format(n) + ' / ' + fmt.format(cohort)
      : !cohort ? '无基数' : pending ? '基数 ' + fmt.format(cohort) : '记录不足',
  }
}
const groups = computed(() => {
  const report = props.report
  return [
    { name: '注册留存', rows: report.registrationRetention },
    { name: '活跃回访', rows: report.retention },
  ].map(group => {
    const byDate = new Map(group.rows?.map(row => [row.date, row]))
    const rows = valid.value ? report.days.slice().reverse().map(({ date }) => ({
      date, cells: periods.map(period => cell(date, period, byDate.get(date))),
    })) : []
    const latest = periods.map((_, i) => {
      const values = rows.map(row => row.cells[i]!)
      return values.find(v => v.known) ?? values.find(v => v.cohort > 0)
    })
    return { name: group.name, rows, latest }
  })
})
const selected = computed(() => groups.value[mode.value]!)
function change(index: number) {
  mode.value = index
  body.value?.scrollTo(0, 0)
}
function open() {
  drawer.value?.showModal()
  change(0)
}
watch(() => props.report, () => drawer.value?.close())
</script>

<template>
  <section class="retention" aria-label="注册留存与活跃回访">
    <header>
      <div><h4>注册留存与活跃回访</h4><p>各项取最近可核对的 UTC 起算日</p></div>
      <button v-if="valid" type="button" aria-haspopup="dialog" @click="open">逐日明细与口径</button>
    </header>
    <p v-if="!valid" role="status">缺少观察截止日或分组依据，暂不展示留存率。</p>
    <template v-else>
      <table class="latest" aria-label="近期留存与回访">
        <thead><tr><th>指标</th><th>次日</th><th>第七日</th></tr></thead>
        <tbody>
          <tr v-for="group in groups" :key="group.name">
            <th scope="row">{{ group.name }}</th>
            <td v-for="(v, i) in group.latest" :key="i">
              <div class="reading"><b :class="{ muted: !v?.known }">{{ v?.value ?? '—' }}</b>
              <span>{{ v?.note ?? '无基数' }}</span>
              <span v-if="v">{{ v.date }}</span></div>
            </td>
          </tr>
        </tbody>
      </table>
      <p>回访人数 / 基数 · 日期为起算日</p>
    </template>
    <dialog ref="drawer" aria-label="逐日留存与回访" @click.self="drawer?.close()">
      <div class="sheet">
        <header><h4>逐日留存与回访</h4><button autofocus type="button" @click="drawer?.close()">关闭</button></header>
        <nav aria-label="选择分组">
          <button v-for="(group, index) in groups" :key="group.name" type="button"
            :aria-pressed="mode === index" @click="change(index)">{{ group.name }}</button>
        </nav>
        <div ref="body" class="body">
          <p>已结束的 UTC 日期截至 {{ report.retentionThrough }}。次日和第七日分别只看起算日后第 1 天、第 7 天的活跃记录。</p>
          <p v-if="mode === 0">基数为当前账号表中当日注册的账号，包含当日未活跃者。删除账号会影响历史结果。</p>
          <p v-else>基数为起算日有活动记录的去重账号。逐日历史的“其余活跃”只表示当日活跃中扣除新增活跃后的数量。</p>
          <p>每格列出回访人数 / 基数及观察日。观察日未结束显示“观察中”。没有基数或缺少观察日账号记录显示“—”。仅统计已记录的活动，无法证明历史采集完整。</p>
          <table :aria-label="selected.name + '逐日明细'">
            <thead><tr><th>起算日</th><th>次日</th><th>第七日</th></tr></thead>
            <tbody>
              <tr v-for="row in selected.rows" :key="row.date">
                <th scope="row">{{ row.date }}</th>
                <td v-for="v in row.cells" :key="v.target">
                  <b :class="{ muted: !v.known }">{{ v.value }}</b>
                  <span>{{ v.note }}</span><span>{{ v.target }}</span>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>
    </dialog>
  </section>
</template>

<style scoped>
.retention{min-width:0;container-type:inline-size;padding:14px;border:1px solid #344950;color:#e4ecf0;background:#101f28;line-height:1.5;font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
header,nav{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
h4,p{margin:0}
h4{font-size:16px}
p,span{font-size:13px;color:#afc2cc}
button{min-height:42px;padding:7px 12px;border:1px solid #526974;background:#172e39;color:#eff7fa;font:inherit;font-weight:700;cursor:pointer}
button:focus-visible{outline:2px solid #7ce3e0;outline-offset:2px}
button[aria-pressed=true]{border-color:#63c8c8;background:#184048}
table{table-layout:fixed;width:100%;border-collapse:collapse;margin:12px 0 6px;font-size:14px}
td,th{text-align:right;padding:9px 4px;border-bottom:1px solid #314751}
th:first-child{width:25%;padding-left:0;text-align:left}
td:last-child,th:last-child{padding-right:0}
td span{display:block}
thead th{color:#baccd6;background:#101f28}
td b{font-size:17px;color:#80dad8}
td b.muted{font-size:14px;color:#c9d4da}
dialog{position:fixed;inset:0 0 0 auto;box-sizing:border-box;margin:0;border:0;padding:0;width:min(100%,550px);height:100dvh;max-height:100dvh;max-width:100%;background:#101f28;color:#eff7fa;overflow:hidden}
dialog::backdrop{background:#0009}
.sheet{height:100%;display:grid;grid-template-rows:auto auto minmax(0,1fr)}
.sheet header{padding:14px;background:#182f3b}
nav{padding:10px 14px}
nav button{flex:1}
.body{padding:4px 14px 24px;overflow:auto;overscroll-behavior:contain;container-type:inline-size}
.body p+p{margin-top:8px}
.body thead th{position:sticky;top:-4px}
.body th:first-child{width:30%}
@container(min-width:720px){
  .latest th:first-child{width:18%}
  .latest th:not(:first-child),.latest td{padding-left:4%;text-align:left;border-left:1px solid #314751}
  .reading{display:grid;grid-template-columns:1fr 1.25fr 1.25fr;align-items:baseline;gap:6px}
  .reading span:last-child{text-align:right;padding-right:8%}
}
@container(max-width:360px){td span,.body th{font-size:12px}td,th{padding-inline:2px}td b{font-size:15px}.latest th:first-child{width:28%;font-size:13px}}
</style>
