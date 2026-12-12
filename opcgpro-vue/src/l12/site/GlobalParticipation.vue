<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { AdminGlobalAnalyticsDay, AdminParticipationCounts } from '../platform'

const props = defineProps<{ days: AdminGlobalAnalyticsDay[] }>()
const drawer = ref<HTMLDialogElement | null>(null)
const body = ref<HTMLElement | null>(null)
const modes = { total: '合计', ranked: '排位', tournament: '赛事' } as const
type Mode = keyof typeof modes
const mode = ref<Mode>('total')
const numbers = new Intl.NumberFormat('zh-CN')
const format = (n?: number | null) => n == null ? '—' : numbers.format(n)
function reading(day: AdminGlobalAnalyticsDay, group: Mode) {
  const counts: AdminParticipationCounts | undefined = day.participation?.[group]
  const dau = day.dailyActiveUsers
  const active = counts?.activeAccounts
  const games = counts?.activeEntries
  const known = active != null && active >= 0 && active <= dau && games != null && games >= active
  const activeShare = known && dau > 0 ? Math.round(active * 1000 / dau) : null
  const percent = (n: number) => (n / 10).toFixed(1) + '%'
  return {
    date: day.date, dau: format(dau), matches: format(counts?.matches),
    entries: format(counts?.entries), accounts: format(counts?.accounts),
    active: format(active), games: format(games),
    rate: activeShare == null ? '—' : percent(activeShare),
    zero: activeShare == null ? '—' : percent(1000 - activeShare),
    average: known && dau > 0 ? (games / dau).toFixed(2) : '—',
    reason: !counts ? '缺少模式记录' : !known ? '身份缺失' : !dau ? '无日活基数' : '',
  }
}
const latest = computed(() => props.days.length ? reading(props.days[props.days.length - 1]!, 'total') : null)
const rows = computed(() => props.days.slice().reverse().map(day => reading(day, mode.value)))
function select(key: Mode) {
  mode.value = key
  body.value?.scrollTo(0, 0)
}
function open() {
  drawer.value?.showModal()
  select('total')
}
watch(() => props.days, () => drawer.value?.close())
</script>

<template>
  <section v-if="latest" class="participation" aria-label="排位与赛事参与度">
    <header>
      <div><h4>排位与赛事</h4><p>{{ latest.date }} · UTC 结束日</p></div>
      <button type="button" aria-haspopup="dialog" @click="open">模式与逐日明细</button>
    </header>
    <dl>
      <div><dt>场次 / 参赛人次</dt><dd>{{ latest.matches }} / {{ latest.entries }}</dd></div>
      <div><dt>参赛账号</dt><dd>{{ latest.accounts }}</dd></div>
      <div><dt>日活参赛率</dt><dd>{{ latest.rate }}</dd><p v-if="!latest.reason">{{ latest.active }} / {{ latest.dau }} 人</p></div>
      <div><dt>日活零对局占比</dt><dd>{{ latest.zero }}</dd></div>
      <div><dt>日活人均对局</dt><dd>{{ latest.average }}</dd><p v-if="!latest.reason">{{ latest.games }} 人次 / {{ latest.dau }} 人</p></div>
    </dl>
    <p v-if="latest.reason" role="status">{{ latest.reason }}，相关指标暂不可用。</p>
    <dialog ref="drawer" aria-label="排位与赛事逐日明细" @click.self="drawer?.close()">
      <div class="sheet">
        <header><h4>排位与赛事逐日明细</h4><button autofocus type="button" @click="drawer?.close()">关闭</button></header>
        <nav aria-label="对局范围">
          <button v-for="(name, key) in modes" :key="key" type="button" :aria-pressed="key === mode" @click="select(key)">{{ name }}</button>
        </nav>
        <div ref="body" class="body">
          <details>
            <summary>统计口径与缺数说明</summary>
            <p>只计有结束时间且无错误记录的排位和赛事，按 UTC 结束日归类。场次按局计算。同一账号每局计一次人次，账号数在当天去重，合计跨两种模式去重。</p>
            <p>日活指全站当日有活动记录的账号。参赛率只计算日活中的参赛账号，零对局占比为其补集。人均对局用日活账号的参赛人次除以日活。</p>
            <p>缺少参赛身份会影响该模式及合计的人数和人次。无日活时不计算比例。对局量用于观察参与度，卡牌强度另按有效排位样本计算。</p>
          </details>
          <table :aria-label="modes[mode] + '逐日参与度'">
            <thead><tr><th>结束日<br>日活</th><th>场次 / 人次<br>参赛账号</th><th>参赛率<br>日活参赛</th><th>零对局<br>人均对局</th></tr></thead>
            <tbody>
              <tr v-for="row in rows" :key="row.date">
                <th scope="row">{{ row.date }}<span>{{ row.dau }} 人</span></th>
                <td>{{ row.matches }} / {{ row.entries }}<span>{{ row.accounts === '—' ? '—' : row.accounts + ' 人' }}</span></td>
                <td>{{ row.rate }}<span>{{ row.reason || (row.active + ' 人') }}</span><span v-if="!row.reason">{{ row.games }} 人次</span></td>
                <td>{{ row.zero }}<span>{{ row.average }}</span></td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>
    </dialog>
  </section>
</template>

<style scoped>
.participation{min-width:0;container-type:inline-size;padding:14px;border:1px solid #344950;background:#101f28;color:#e4ecf0;font-variant-numeric:tabular-nums;line-height:1.5;overflow-wrap:anywhere}
header,nav{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
h4,p,dl,dd{margin:0}
h4{font-size:16px}
p,dt,span{color:#b7cad2;font-size:13px}
dl{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:12px;margin-top:12px;border-top:1px solid #314751;padding-top:12px}
dd{font-size:19px;font-weight:700;color:#80dad8}
button,summary{cursor:pointer;font:inherit;font-weight:700}
button{min-height:42px;padding:7px 12px;border:1px solid #526974;background:#172e39;color:#eff7fa}
:focus-visible{outline:2px solid #7ce3e0;outline-offset:2px}
button[aria-pressed=true]{border-color:#63c8c8;background:#184048}
dialog{position:fixed;inset:0 0 0 auto;box-sizing:border-box;margin:0;border:0;padding:0;width:min(100%,590px);height:100dvh;max-height:100dvh;max-width:100%;background:#101f28;color:#eff7fa;overflow:hidden}
dialog::backdrop{background:#0009}
.sheet{height:100%;display:grid;grid-template-rows:auto auto minmax(0,1fr)}
.sheet header{padding:14px;background:#182f3b}
nav{padding:10px 14px}
nav button{flex:1}
.body{padding:0 14px 24px;overflow:auto;overscroll-behavior:contain}
details{margin-bottom:12px}
summary{padding:6px 0;color:#c6d8df;font-size:14px}
details p{margin-top:6px}
table{table-layout:fixed;width:100%;border-collapse:collapse;font-size:14px}
td,th{text-align:right;padding:10px 3px;border-bottom:1px solid #314751;vertical-align:top}
th:first-child{width:23%;text-align:left;padding-left:0}
th:last-child,td:last-child{padding-right:0}
thead th{position:sticky;top:0;background:#182f3b;color:#c9dbe2}
span{display:block;font-weight:400}
@container(max-width:720px){dl{grid-template-columns:1fr 1fr}dl div:last-child{grid-column:1/-1}dl div:last-child p,dl div:last-child dd{display:inline-block;margin-right:6px}}
@media(max-width:420px){.body{padding-inline:7px}table,span{font-size:12px}th:first-child{width:24%}td,th{padding-inline:1px}}
</style>
