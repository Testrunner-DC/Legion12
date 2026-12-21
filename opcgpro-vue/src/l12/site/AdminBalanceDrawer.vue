<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import { adminApi, hasPermission } from '../platform'
import { percent, versionName, type BalanceReport, type BalanceScope } from './balanceOverview'
import AnalyticsOutcomes from './AnalyticsOutcomes.vue'
import { queryMinimum } from './cardHandMetrics'

const props = defineProps<{ scope:BalanceScope; report?:BalanceReport; active?:BalanceScope }>()
const emit = defineEmits<{ version:[id:string]; outcomes:[value:string]; minimum:[value:number] }>()
const drawer = ref<HTMLDialogElement>()
const content = ref<HTMLDivElement>()
const mode = ref<'versions'|'quality'>('quality')
const page = shallowRef<Awaited<ReturnType<typeof adminApi.balanceVersions>>>()
const loading = ref(false)
const error = ref('')
const min = ref(10)
const quality = computed(()=>props.report?.quality)
const outcomes = computed(()=>props.report?.outcomes)
const env = computed(()=>props.report?.environment)
const peak = computed(()=>quality.value && env.value?.knownPlayerSamples ? quality.value.peak/env.value.knownPlayerSamples : null)
const ratio = computed(()=>quality.value?.inclusions ? quality.value.handKnown / quality.value.inclusions : null)
const current = computed(()=>props.active?.effectVersion ?? props.scope.effectVersion)
const sources = {draw:'抽取',play:'使用',activation:'发动',settlement:'结算'}
const eligible = computed(()=>outcomes.value?.eligible)
const phases = computed(()=>{
  const o=outcomes.value
  return o ? [['可见排位',o.visible],['未结束',o.unfinished],['协议和局',o.draws],['异常或无效',o.invalid],
    ['资料不足',o.insufficient],['可分析胜负',eligible.value],['按结束原因排除',o.eligible-o.selected],['实际纳入',o.selected]] as const : []
})
let ticket=0
let pending:AbortController|undefined
function when(value:string) {
  const date=new Date(value)
  return Number.isFinite(date.getTime()) ? date.toLocaleString('zh-CN',{timeZone:props.scope.beijing?'Asia/Shanghai':'UTC',hour12:false,year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit'}) : '时间未知'
}
async function load(number=1) {
  pending?.abort()
  pending=new AbortController()
  const id=++ticket
  page.value=undefined
  error.value=''
  loading.value=true
  try {
    if (!hasPermission('admin.analytics.read')) throw Error('当前账号无法读取分析')
    const data=await adminApi.balanceVersions({...props.scope,latest:false,effectVersion:'all'},number,pending.signal)
    if (id!==ticket) return
    if (data.page!==number || !Number.isSafeInteger(data.total) || data.total<0 || !Array.isArray(data.items) ||
      data.items.length!==Math.max(0,Math.min(10,data.total-(number-1)*10)) ||
      data.items.some(v=> !v.environment || !v.effectVersion || ['all','current','environment'].includes(v.effectVersion) ||
        (v.environment!==v.effectVersion && !v.environment.startsWith('env:'))))
      throw Error('版本列表已变化，请重新读取。')
    page.value=data
    content.value?.scrollTo(0,0)
  } catch (cause) {
    if (id===ticket) error.value=cause instanceof Error ? cause.message : '版本读取失败'
  } finally { if (id===ticket) loading.value=false }
}
function clear() {
  pending?.abort()
  ticket++
  page.value=undefined
  error.value=''
  loading.value=false
}
function close() { clear(); drawer.value?.close() }
function open(view:typeof mode.value) {
  if (!hasPermission('admin.analytics.read')) return
  mode.value=view
  min.value=props.scope.minimumSample
  drawer.value?.showModal()
  content.value?.scrollTo(0,0)
  if(view==='versions') void load()
}
function select(id:string) { close(); emit('version',id) }
watch([()=>props.scope,()=>props.report],close,{deep:true,flush:'sync'})
onBeforeUnmount(clear)
defineExpose({open, close})
</script>
<template>
  <dialog ref="drawer" :aria-label="mode==='versions'?'选择平衡环境':'样本质量与口径'" @click.self="close" @cancel="clear">
    <div class="frame">
      <header><h3>{{ mode==='versions'?'选择平衡环境':'样本质量与口径' }}</h3><button type="button" autofocus @click="close">关闭</button></header>
      <div class="body" ref="content">
        <template v-if="mode==='versions'">
          <div class="modes">
            <button v-for="key in ['environment','current','all']" :key="key" :aria-pressed="scope.effectVersion===key" @click="select(key)">{{ versionName(key) }}</button>
          </div>
          <p>仅合并已确认兼容的构建。全部版本用于描述历史分布，不作为同一环境下的强度判断。</p>
          <h4>实际统计范围</h4>
          <p>{{ versionName(current) }} · {{ scope.seasonId?'本赛季':scope.from+' 至 '+scope.to }}</p>
          <p v-if="!['environment','current','all'].includes(current)" class="identity">{{ current }}</p>
          <p v-if="report?.fallbackFrom">当前环境无纳入样本，已回看最近有样本的环境。原范围 {{ report.fallbackFrom }}</p>
          <h4>期间版本 {{ page ? '· '+page.total+' 个' : '' }}</h4>
          <p>沿用日期、赛季及结束原因，按最后开局倒序。时间按{{ scope.beijing?'北京时间':'UTC' }}显示。</p>
          <p v-if="loading" role="status">正在读取环境与构建…</p>
          <p v-if="error" role="alert">{{ error }} <button @click="load()">重试</button></p>
          <p v-if="page?.total===0">此期间没有可选择的已记录版本，请调整日期。</p>
          <article v-for="v in page?.items" :key="v.effectVersion">
            <div class="identity"><strong>{{ versionName(v.effectVersion) }}</strong><span>{{ v.matches }} 场 · {{ v.samples }} 份</span></div>
            <p>{{ when(v.firstUtc) }} 至 {{ when(v.lastUtc) }}</p>
            <p>{{ v.seasonId || '赛季不唯一或未知' }} · {{ v.rulesVersion || '规则不唯一或未知' }}</p>
            <details><summary>完整卡效标识</summary><p>{{ v.effectVersion }}</p></details>
            <div class="modes">
              <button v-if="v.environment!==v.effectVersion" :aria-pressed="current===v.environment" @click="select(v.environment)">{{ versionName(v.environment) }}</button>
              <button :aria-pressed="current===v.effectVersion" @click="select(v.effectVersion)">仅此构建</button>
            </div>
          </article>
        </template>
        <template v-else>
          <div class="modes"><label>最低携带份数 <input type="number" min="1" max="1000" v-model.number="min"/></label>
            <button @click="close(); emit('minimum',queryMinimum(min))">应用门槛</button></div>
          <template v-if="report && env && outcomes">
            <h4>样本去向</h4>
            <p>已移除后台排除的账号和对局。每局可计双方，参赛方份数包含重复玩家。</p>
            <div class="data" v-for="[label,count] in phases" :key="label"><span>{{ label }}</span><strong>{{ Number.isSafeInteger(count) ? count : '—' }} 场</strong></div>
            <AnalyticsOutcomes :data="outcomes" :excluded="scope.excludeOutcomes" comparison="当前参赛方" :minimum="report.minimum" @apply="close();emit('outcomes',$event)"/>
            <h4>玩家与样本集中度</h4>
            <p>共 {{ env.samples }} 份，{{ env.knownPlayerSamples }} 份识别到 {{ env.distinctPlayers }} 名玩家。单人最高贡献 {{ percent(peak) }}，以已知玩家份数计算。</p>
            <p class="warn" v-if="env.samples && (env.knownPlayerSamples<.8*env.samples || (peak??0)>.25)">玩家覆盖偏低或贡献集中，请复核样本来源。</p>
            <h4>单卡证据</h4>
            <div class="data"><span>进入清单</span><strong>{{ report.total }} 张</strong></div>
            <div class="data"><span>上手可比 / 携带可比</span><strong>{{ report.handCount }} / {{ report.carriedCount }} 张</strong></div>
            <div class="data"><span>两项均可比</span><strong>{{ quality?.bothCount ?? '—' }} 张</strong></div>
            <div class="data"><span>触及关注线 / 达到重点线</span><strong>{{ report.alertCount }} / {{ quality?.strongCount ?? '—' }} 张</strong></div>
            <template v-if="quality">
              <h4>上手记录覆盖 · {{ percent(ratio) }}</h4>
              <p>每个参赛方每种携带卡记一份，含未达到清单门槛的单卡。共 {{ quality.inclusions }} 份，明确 {{ quality.handKnown }}，未知 {{ quality.handUnknown }}，准备中断等未开始 {{ quality.notStarted }}。</p>
              <h4>历史事实覆盖</h4>
              <p>下表为事实条数。零条表示未观察到对应记录，不能推断该行为没有发生。</p>
              <table><thead><tr><th>事实</th><th>明确</th><th>推断</th><th>部分</th></tr></thead>
                <tbody><tr v-for="(label,key) in sources" :key="key"><th>{{ label }}</th>
                  <td>{{ quality[key]?.exact ?? '—' }}</td><td>{{ quality[key]?.inferred ?? '—' }}</td><td>{{ quality[key]?.partial ?? '—' }}</td>
                </tr></tbody>
              </table>
            </template>
          </template>
          <button v-if="scope.excludeOutcomes" @click="close();emit('outcomes','')">恢复全部结束原因</button>
          <h4>筛查标准</h4>
          <p>每组至少 {{ Math.max(30,scope.minimumSample) }} 份。上手差比较已上手与确认未上手两组。携带差按双方主宰、先后手和具体卡效版本比较携带与未携带两组。差值仅描述关联。</p>
          <p>单人占已知样本超过 25% 或玩家识别不足 80% 时标记来源受限。</p>
          <p>观察线 / 重点线　非镜像胜率 55% / 58% 或 45% / 42%，使用率 20% / 30%，对阵 65% / 70%，上手差 8 / 12、携带差 5 / 8 个百分点。单卡双项同向、上手差区间不跨零、覆盖充足且来源分散才升为重点。</p>
        </template>
      </div>
      <footer v-if="mode==='versions' && page && page.total>10">
        <button :disabled="page.page<=1" @click="load(page.page-1)">上一页</button>
        第 {{ page.page }} / {{ Math.ceil(page.total/10) }} 页
        <button :disabled="page.page*10>=page.total" @click="load(page.page+1)">下一页</button>
      </footer>
    </div>
  </dialog>
</template>
<style scoped>
dialog{position:fixed;inset:0 0 0 auto;max-height:100dvh;height:100dvh;width:min(480px,100%);max-width:100%;background:#0d1922;color:#e1edf1;border:none;border-left:1px solid #405961;padding:0;margin:0;overflow:hidden;overflow-wrap:anywhere}
dialog::backdrop{background:#0009}
.frame{display:grid;grid-template-rows:auto minmax(0,1fr) auto;height:100%;font-size:14px;line-height:1.55}
header,footer,.identity,.data,.modes{display:flex;gap:8px;align-items:center;justify-content:space-between;flex-wrap:wrap}
header,footer{background:#162631;padding:12px 16px}header{padding-top:max(12px,env(safe-area-inset-top))}footer{padding-bottom:max(12px,env(safe-area-inset-bottom))}
.body{overflow:auto;overscroll-behavior:contain;padding:16px}
h3,h4{margin:0;font-size:17px}h4{font-size:15px;color:#f1d399;margin:20px 0 8px}
p,summary,.identity{margin:6px 0 9px;color:#aec1ca;font-size:13px}summary{cursor:pointer;color:#8fddd6}
.data,article{border-top:1px solid #293e4b;padding:8px 0}strong{font-size:14px;color:#e3f1f5}
button,input{color:#deedf1;border:1px solid #425e6c;border-radius:6px;background:#172c37;cursor:pointer;padding:8px 10px;font:inherit;max-width:100%}
input{width:75px;color-scheme:dark}button:hover:not(:disabled),button[aria-pressed=true]{border-color:#4b9d9a;color:#a1f0e3;background:#123438}button:disabled{opacity:.5;cursor:default}
button:focus-visible,input:focus-visible,summary:focus-visible{outline:2px solid #ffda8c;outline-offset:2px}
.modes{justify-content:flex-start}.warn{color:#f6cf8e}
table{table-layout:fixed;width:100%;border-collapse:collapse}td,th{text-align:right;padding:6px 0;border-bottom:1px solid #293e4b}th:first-child{text-align:left}thead th{color:#adc3ce}
@media(max-width:400px){.body{padding:12px}button{padding:8px}}
</style>
