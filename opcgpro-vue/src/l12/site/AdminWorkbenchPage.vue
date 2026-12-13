<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { adminApi, adminSample, hasPermission, platformState, type AdminWorkbenchItem, type AdminWorkbenchSummary, type RuntimeStatus } from '@/l12/platform'
import AdminDrawer from './AdminDrawer.vue'
import { visibleAdminSections } from './adminSections'
import { localTime } from './AdminListBar.vue'
import UiButton from './UiButton.vue'
import UiNotice from './UiNotice.vue'

const route = useRoute()
const router = useRouter()
const showRuntime = computed(() => !adminSample.revision && route.query.runtime === '1')
const runtime = ref<RuntimeStatus>()
const runtimeError = ref('')
const perf = computed(() => runtime.value?.httpPerformance)
watch([showRuntime, () => hasPermission('admin.runtime.read') && hasPermission('releases.runtime.read'), () => platformState.account?.id,
  () => platformState.token, () => platformState.account?.permissionVersion], async ([show, canRead], _, cleanup) => {
  let current = true
  cleanup(() => { current = false })
  runtime.value = undefined
  runtimeError.value = ''
  if (!show) return
  if (!canRead) { runtimeError.value = '当前账号无运行状态读取权限'; return }
  try {
    const result = await adminApi.runtimeStatus()
    if (current) runtime.value = result
  } catch (cause) {
    if (current) runtimeError.value = cause instanceof Error ? cause.message : '运行状态读取失败'
  }
}, { immediate: true, flush: 'sync' })

const summary = ref<AdminWorkbenchSummary>()
const loading = ref(false)
const error = ref('')
const paths = computed(() => new Set<string>(visibleAdminSections(hasPermission).map(item => item.path)))
const canRead = computed(() => ['admin.bugs.read','admin.accounts.read','admin.runtime.read','admin.security.read','admin.audit.read'].some(p => hasPermission(p)))
const canAudit = computed(() => hasPermission('admin.audit.read'))
const canMonitor = computed(() => hasPermission('admin.runtime.read') || hasPermission('admin.security.read'))
const canQueue = computed(() => hasPermission('admin.bugs.read') || hasPermission('admin.accounts.read'))
const names: Record<string,string> = { storage:'存储容量', security:'安全告警', runtime:'服务运行状态', bugs:'Bug 闭环', renames:'改名审核', audit:'最近活动' }
const signals: Record<string,string> = { critical:'严重', warning:'告警', unavailable:'不可用', attention:'需关注', neutral:'提示', ok:'正常' }
const order = ['critical','warning','unavailable','attention','neutral','ok']
function priority(item: AdminWorkbenchItem) {
  const rank = order.indexOf(item.severity)
  return rank < 0 ? 3 : rank
}
const issues = computed(() => (summary.value?.anomalies ?? []).filter(item => item.severity !== 'ok').sort((a,b) => priority(a)-priority(b)))
const normal = computed(() => (summary.value?.anomalies ?? []).filter(item => item.severity === 'ok'))
const queues = computed(() => (summary.value?.pending ?? []).filter(item => paths.value.has(item.path))
  .sort((a,b) => priority(a)-priority(b)))
function destination(item: AdminWorkbenchItem) {
  if (item.kind === 'runtime' || item.id === 'runtime') return hasPermission('releases.runtime.read') ? '/admin?runtime=1' : ''
  return paths.value.has(item.path) ? item.path : ''
}
function canHandle(item: AdminWorkbenchItem) {
  return item.severity !== 'unavailable' && !!item.count && (item.id === 'bugs'
    ? !adminSample.revision && hasPermission('admin.bugs.write') : item.id === 'renames' && hasPermission('admin.accounts.status.write'))
}
let sequence = 0
async function load() {
  const ticket = ++sequence
  if (!canRead.value) return
  loading.value = true
  error.value = ''
  try {
    const result = await adminApi.workbenchSummary()
    if (ticket === sequence) summary.value = result
  } catch (cause) {
    if (ticket === sequence) error.value = cause instanceof Error ? cause.message : '工作台摘要暂时不可用'
  } finally { if (ticket === sequence) loading.value = false }
}
watch([() => platformState.account?.id, () => platformState.token, () => platformState.account?.permissionVersion,
  () => platformState.account?.permissions?.join(), canRead], () => {
  ++sequence
  summary.value = undefined
  error.value = ''
  loading.value = false
  void load()
}, { immediate: true })
onBeforeUnmount(() => { ++sequence })
</script>

<template>
  <section class="workbench ui-state-scope">
    <AdminDrawer v-if="showRuntime" title="服务运行状态" @close="router.replace('/admin')">
      <p v-if="runtimeError" role="alert">{{ runtimeError }}</p>
      <template v-else-if="runtime && perf">
        <h3>{{ perf.withinBudget == null ? '样本不足' : perf.withinBudget ? '请求性能在预算内' : '请求性能超出预算' }}</h3>
        <p>最近 {{ perf.windowSeconds }} 秒 · {{ perf.sampleCount }} 个有效样本</p>
        <ul v-if="perf.budgetFailures.length"><li v-for="reason in perf.budgetFailures" :key="reason">{{ reason }}</li></ul>
        <p>延迟 P95　{{ perf.p95LatencyBand }} · 慢请求 {{ perf.slowRequestCount }} 次</p>
        <p>限流 {{ perf.rateLimitedCount }} 次 · 服务错误 {{ perf.serverErrorCount }} 次</p>
        <p>在线 {{ runtime.onlineAccountCount }} 人 · 进行中 {{ runtime.activeGameCount }} 场</p>
        <p>{{ runtime.serviceVersion }} · {{ localTime(runtime.observedAt) + '（本地）' }}</p>
      </template>
      <p v-else-if="runtime" role="status">未返回请求性能样本</p>
      <p v-else role="status">正在读取运行状态…</p>
    </AdminDrawer>
    <header>
      <div>
        <h2>工作台</h2>
        <small v-if="summary">服务端采样 · {{ localTime(summary.sampledAt) }}（本地）</small>
      </div>
      <div class="actions">
        <router-link v-if="hasPermission('admin.analytics.read')" to="/admin/operations/global">全局数据与趋势 →</router-link>
        <UiButton v-if="canRead" :busy="loading" @click="load">{{ loading ? '读取中…' : '刷新摘要' }}</UiButton>
      </div>
    </header>
    <UiNotice v-if="!canRead" kind="info">当前账号没有工作台摘要读取权限，可从导航进入已授权任务。</UiNotice>
    <UiNotice v-else-if="error" kind="error">
      读取失败 · {{ error }}<strong v-if="summary">。以下为上次成功采样，请刷新后再判断。</strong>
      <template #action><UiButton @click="load">重试</UiButton></template>
    </UiNotice>
    <UiNotice v-else-if="loading" :busy="true">{{ summary ? '正在刷新，以下为上次采样。' : '正在读取工作台…' }}</UiNotice>
    <template v-if="summary && canRead">
      <UiNotice v-if="summary?.partial" kind="warning">
        部分摘要暂时不可用 · {{ summary.unavailableSections.map(key => names[key] || key).join('、') }}。其余区块可查看。
      </UiNotice>
      <p v-if="canMonitor && adminSample.revision">运行状态、存储与安全告警请切换到「真实测试」查看。</p>
      <section v-else-if="canMonitor" class="block" aria-labelledby="anomaly-title">
        <h3 id="anomaly-title">运行与异常</h3>
        <article v-for="item in issues" :key="item.id" class="signal" :data-state="item.severity">
          <strong>{{ signals[item.severity] || '待核实' }}</strong>
          <router-link v-if="destination(item)" :to="destination(item)">{{ item.label }}</router-link>
          <b v-else>{{ item.label }}</b><span>{{ item.detail }}</span>
          <router-link v-if="destination(item)" :to="destination(item)" tabindex="-1">查看详情 ›</router-link>
          <small v-else>无详情权限</small>
        </article>
        <p v-if="!issues.length && !normal.length">未返回运行摘要</p>
        <div v-if="normal.length" class="normal">
          <span v-for="item in normal" :key="item.id">
            <router-link v-if="destination(item)" :to="destination(item)">{{ item.label }}</router-link>
            <b v-else>{{ item.label }}</b> · {{ item.detail }}
          </span>
        </div>
      </section>
      <section v-if="canQueue" class="block" aria-labelledby="pending-title">
        <h3 id="pending-title">待处理事项</h3>
        <div class="queues">
          <router-link v-for="item in queues" :key="item.id" :data-state="item.severity"
            :to="item.path === '/admin/users/bugs' ? {path:item.path,query:{status:'unfinished'}} : item.path">
            <span>{{ item.label }}<small>{{ item.path === '/admin/users/bugs' ? '未结束' : item.path === '/admin/users/renames' ? '待审核' : item.detail }}</small></span>
            <strong v-if="item.severity !== 'unavailable' && item.count != null">{{ item.count }} <small>条</small></strong>
            <b v-else>不可用</b>
            <span>{{ canHandle(item) ? '处理' : '查看' }} →</span>
          </router-link>
        </div>
        <p v-if="!queues.length">未返回待办摘要</p>
      </section>
      <section v-if="canAudit" class="block activity-list" aria-labelledby="activity-title">
        <h3 id="activity-title">最近活动</h3>
        <router-link v-for="item in summary.recentActivities" :key="item.id" :data-state="item.severity"
          :to="item.occurredAt ? {path:'/admin/system/audit',query:{eventId:item.id}} : '/admin/system/audit'">
          <time>{{ item.occurredAt ? localTime(item.occurredAt) : '未返回时间' }}</time>
          <b>{{ item.label }}</b><span>{{ item.detail }}</span>
          <strong>{{ item.severity === 'warning' ? '失败或拒绝' : item.severity === 'unavailable' ? '不可用' : '查看审计' }} ›</strong>
        </router-link>
        <p v-if="!summary.recentActivities.length && !summary.unavailableSections?.includes('audit')">暂无最近活动</p>
      </section>
    </template>
  </section>
</template>

<style scoped>
.workbench{display:grid;min-width:0;gap:14px;color:#e8eef3;font-size:14px;overflow-wrap:anywhere}
.workbench>header,.actions,.normal,.queues a{display:flex;align-items:center;flex-wrap:wrap;gap:12px}
.workbench>header,.queues a{justify-content:space-between}
.workbench small,time,.signal span,.activity-list a span,.normal{font-size:14px;color:#b9c9d3}
.workbench a{color:#eed08c;text-decoration:none}
.workbench a:hover{text-decoration:underline}
.block{min-width:0;border:1px solid #30404d;border-radius:6px;background:#101a24}
.block h3{margin:0;padding:12px 16px;font-size:16px;font-weight:600}
.signal,.activity-list a{display:grid;grid-template-columns:76px minmax(130px,.7fr) 2fr auto;gap:12px;align-items:center;padding:12px 16px;border-top:1px solid #293945}
.signal>*,.activity-list a>*,.queues a>*{min-width:0}
.activity-list a{grid-template-columns:160px minmax(120px,1fr) 2fr auto;padding-block:10px}
.signal strong,.activity-list strong{color:#f0cb74;font-weight:600}
[data-state=critical] strong,[data-state=warning] strong{color:#ffad94}
.signal[data-state=critical],.signal[data-state=warning]{background:#281c1b}
.normal{border-top:1px solid #293945;padding:11px 16px;column-gap:22px}
.queues{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,300px),1fr));gap:12px;padding:0 16px 16px}
.queues a{border:1px solid #364a59;border-radius:5px;padding:14px;background:#152330}
.queues a>span:first-child,.activity-list b{color:#ecf2f6}
.queues span small{display:block;margin-top:3px}
.queues strong{font-size:23px;font-weight:600;color:#f0f4f6;margin-left:auto}
.queues a:hover,.activity-list a:hover{background:#1b2d3a;text-decoration:none}
.block p{margin:0 16px 14px;color:#b9c9d3}
@container (max-width:720px){
  .signal,.activity-list a{grid-template-columns:1fr auto;gap:5px 10px}
  .signal span,.activity-list a span,.activity-list time{grid-column:1/-1}
  .signal a,.activity-list strong{justify-self:start}
}
@media(max-width:740px){.signal,.activity-list a{grid-template-columns:1fr;gap:6px}.queues a{padding:12px}.actions{justify-content:space-between;width:100%}}
</style>
