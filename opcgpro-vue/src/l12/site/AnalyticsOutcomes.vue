<script lang="ts">
const labels: Record<string, string> = {
  normal: '正常结束', surrender: '认输', 'operation-timeout': '操作超时',
  'total-timeout': '总时限超时', 'disconnect-timeout': '断线超时',
  other: '其他原因', unknown: '原因未知', interrupted: '准备中断',
}
export function outcomeLabel(excluded: string) {
  return excluded ? '排除' + excluded.split(',').map(k => labels[k] || '未识别条件').join('、') : '全部可分析胜负'
}
</script>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { AdminAnalyticsOutcomes } from '../platform'

const props = defineProps<{
  data?: AdminAnalyticsOutcomes | null
  excluded: string
  comparison: string
  population?: string
  minimum?: number
}>()
const emit = defineEmits<{ apply: [value: string] }>()
const drawer = ref<HTMLDialogElement | null>(null)
const body = ref<HTMLElement | null>(null)
const draft = ref<string[]>([])
const keys = Object.keys(labels).filter(k => k !== 'interrupted')
const normalized = computed(() => [...draft.value].sort().join(','))
const scope = computed(() => {
  const r = props.data
  if (!r || r.excluded !== props.excluded || !r.reasons) return null
  const numbers = [r.visible, r.eligible, r.draws, r.invalid, r.unfinished, r.insufficient,
    r.selected, r.interrupted, r.selectedInterrupted, r.beforeSamples, r.beforeWins, r.afterSamples,
    r.afterWins, ...keys.map(k => r.reasons[k])]
  if (!numbers.every(n => Number.isSafeInteger(n) && n >= 0)
    || r.visible !== r.eligible + r.draws + r.invalid + r.unfinished + r.insufficient
    || keys.reduce((sum, k) => sum + r.reasons[k]!, 0) !== r.eligible || r.selected > r.eligible
    || r.interrupted > r.eligible || r.selectedInterrupted > Math.min(r.interrupted, r.selected)
    || r.beforeWins > r.beforeSamples || r.afterWins > r.afterSamples || r.afterSamples > r.beforeSamples) return null
  return r
})
const groups = computed(() => {
  const r = scope.value
  return r ? [
    { name: '可分析胜负', count: r.eligible }, { name: '协议和局', count: r.draws },
    { name: '异常或无效', count: r.invalid }, { name: '未结束', count: r.unfinished },
    { name: '资料不足', count: r.insufficient },
  ] : []
})
const share = (n: number, total: number) => total ? (n * 100 / total).toFixed(1) + '%' : '—'
const minimum = computed(() => Math.max(30, props.minimum || 1))
function rate(wins: number, n: number) {
  return !n ? '—' : n < minimum.value ? '样本不足' : share(wins, n)
}
function open() {
  draft.value = props.excluded ? props.excluded.split(',') : []
  drawer.value?.showModal()
  body.value?.scrollTo(0, 0)
}
function apply() {
  drawer.value?.close()
  emit('apply', normalized.value)
}
watch(() => props.data, () => drawer.value?.close())
</script>

<template>
  <section class="outcome-strip" aria-label="对局资格">
    <div aria-live="polite">
      <strong v-if="scope">{{ population || '排位环境' }} · 纳入 {{ scope.selected }} / {{ scope.eligible }} 局</strong>
      <span>{{ outcomeLabel(excluded) }}</span>
    </div>
    <button type="button" aria-haspopup="dialog" @click="open">结束原因与筛选</button>
    <dialog ref="drawer" aria-label="结束原因与对局资格" @click.self="drawer?.close()">
      <div class="sheet">
        <header><h3>结束原因与对局资格</h3><button type="button" autofocus @click="drawer?.close()">关闭</button></header>
        <div ref="body" class="body">
          <template v-if="scope">
            <h4>{{ population || '排位环境' }} · {{ scope.visible }} 局</h4>
            <p>已排除禁用、删除账号及作废、暂扣对局。按局去重。可分析胜负须有明确卡效版本、胜方和符合条件的构筑快照。</p>
            <div v-for="row in groups" :key="row.name" class="line">
              <span>{{ row.name }}</span><b>{{ row.count }}</b><span>{{ share(row.count, scope.visible) }}</span>
            </div>
            <h4>{{ comparison }} · 已应用筛选</h4>
            <div class="line muted"><span>范围</span><span>参赛方</span><span>胜率</span></div>
            <div class="line"><span>筛选前</span><b>{{ scope.beforeSamples }} 份</b><b>{{ rate(scope.beforeWins, scope.beforeSamples) }}</b></div>
            <div class="line"><span>筛选后</span><b>{{ scope.afterSamples }} 份</b><b>{{ rate(scope.afterWins, scope.afterSamples) }}</b></div>
            <p>同一局可计双方。少于 {{ minimum }} 份不显示对照胜率。样本构成变化会影响胜率，不能据此判定强度。</p>
          </template>
          <p v-else>暂无可核对的分组。可调整条件后重新查询。</p>
          <h4>勾选要排除的结束原因</h4>
          <p>占比以筛选前的可分析胜负为分母。结算证据缺失或冲突时归入未知。认输不按时长拆分。</p>
          <label v-for="key in keys" :key="key" class="line choice">
            <span><input v-model="draft" type="checkbox" :value="key" />{{ labels[key] }}</span>
            <b>{{ scope?.reasons[key] ?? '—' }}</b>
            <span>{{ scope ? share(scope.reasons[key]!, scope.eligible) : '—' }}</span>
          </label>
          <label class="line choice setup">
            <span><input v-model="draft" type="checkbox" value="interrupted" />准备中断</span>
            <b>{{ scope?.interrupted ?? '—' }}</b>
            <span>{{ scope ? share(scope.interrupted, scope.eligible) : '—' }}</span>
          </label>
          <p>准备中断可与上述原因重叠，按局只排除一次。仅统计有明确记录的中断。<template v-if="scope">当前纳入 {{ scope.selectedInterrupted }} 局。</template></p>
        </div>
        <footer><button type="button" @click="draft = []">清空勾选</button>
          <button type="button" class="apply" :disabled="normalized === excluded" @click="apply">应用筛选</button></footer>
      </div>
    </dialog>
  </section>
</template>

<style scoped>
.outcome-strip,.outcome-strip>div,header,footer{display:flex;align-items:center;gap:8px 14px;flex-wrap:wrap}
.outcome-strip{min-width:0;justify-content:space-between;padding:8px 12px;border:1px solid #34454f;background:#0d1921;color:#e4ecef;font-size:14px}
.outcome-strip>div{min-width:0;overflow-wrap:anywhere;color:#b0c4cc}
strong{color:#f2d17f;font-variant-numeric:tabular-nums}
.outcome-strip button{min-height:42px;padding:8px 14px;border:1px solid #4c6570;background:#172a34;color:#e5edf0;font:inherit;font-weight:700;cursor:pointer}
.outcome-strip button:focus-visible,.choice:focus-within{outline:2px solid #62d0d9;outline-offset:1px}
dialog{box-sizing:border-box;position:fixed;inset:0 0 0 auto;width:min(100%,460px);height:100dvh;max-width:100%;max-height:100dvh;margin:0;padding:0;border:0;border-left:1px solid #405863;background:#0e1a22;color:#e2ebef;overflow:hidden}
dialog::backdrop{background:#0009}
.sheet{height:100%;display:grid;grid-template-rows:auto minmax(0,1fr) auto;line-height:1.5}
header,footer{justify-content:space-between;padding:12px 16px;background:#162631}
header{padding-top:max(12px,env(safe-area-inset-top))}
footer{padding-bottom:max(12px,env(safe-area-inset-bottom))}
h3,h4{margin:0;font-size:16px}
h4{color:#efd28a;margin:18px 0 6px}
h4:first-child{margin-top:0}
.body{overflow:auto;overscroll-behavior:contain;padding:16px}
p,.muted{font-size:13px;line-height:1.65;color:#aabec8;margin:6px 0 10px}
.line{display:grid;grid-template-columns:minmax(0,1fr) minmax(56px,24%) minmax(64px,24%);gap:6px;align-items:center;min-height:32px;font-variant-numeric:tabular-nums;overflow-wrap:anywhere;border-bottom:1px solid #273943}
.line>:not(:first-child){text-align:right}
.choice{min-height:44px;cursor:pointer}
.choice>span:first-child{display:flex;gap:7px;align-items:center}
input[type=checkbox]{width:17px;height:17px;flex:none;margin:0;accent-color:#64c9ce}
.choice:has(input:checked){background:#3b2a1d;color:#ffda9d}
.setup{border-top:2px solid #63818e;margin-top:10px}
.outcome-strip .apply{background:#f0ce7b;color:#151a1d}
.outcome-strip button:disabled{opacity:.5;cursor:default}
@media(max-width:380px){.body,header,footer{padding-inline:12px}.line{font-size:13px}.outcome-strip>button{width:100%}}
</style>
