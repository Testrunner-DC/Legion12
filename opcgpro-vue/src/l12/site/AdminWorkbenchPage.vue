<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { adminApi, hasPermission, platformState, type AdminWorkbenchSummary, type RuntimeStatus } from '@/l12/platform'
import AdminDrawer from './AdminDrawer.vue'
import { visibleAdminSections } from './adminSections'
import AdminGlobalAnalyticsSummary from './AdminGlobalAnalyticsSummary.vue'
import UiButton from './UiButton.vue'
import UiNotice from './UiNotice.vue'

const route = useRoute()
const router = useRouter()
const showRuntime = computed(() => route.query.runtime === '1')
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

const summary = ref<AdminWorkbenchSummary | null>(null)
const loading = ref(true)
const error = ref('')
const modules = computed(() => visibleAdminSections(hasPermission).filter(item => item.id !== 'overview'))

async function load() {
  loading.value = true
  error.value = ''
  try { summary.value = await adminApi.workbenchSummary() }
  catch (cause) { error.value = cause instanceof Error ? cause.message : '工作台摘要暂时不可用' }
  finally { loading.value = false }
}
onMounted(load)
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
        <p>{{ runtime.serviceVersion }} · {{ new Date(runtime.observedAt).toLocaleString() }}</p>
      </template>
      <p v-else role="status">正在读取运行状态…</p>
    </AdminDrawer>
    <header>
      <div><small>CONTROL CENTER</small><h2>工作台</h2><p>待办、异常和最近活动由服务端一次聚合，并按当前账号权限过滤。</p></div>
      <div class="sampling"><span v-if="summary">采样于 {{ new Date(summary.sampledAt).toLocaleString() }}</span><UiButton :busy="loading" @click="load">{{ loading ? '读取中…' : '刷新摘要' }}</UiButton></div>
    </header>
    <UiNotice v-if="error" kind="error">{{ error }}</UiNotice>
    <UiNotice v-else-if="loading && !summary" :busy="true">正在读取工作台…</UiNotice>
    <UiNotice v-if="summary?.partial" kind="warning">部分摘要暂时不可用；其余数据仍可操作。不可用区块：{{ summary.unavailableSections.join('、') }}</UiNotice>
    <AdminGlobalAnalyticsSummary v-if="hasPermission('admin.analytics.read')" compact heading="全局数据概览"/>
    <section class="summary-section" aria-labelledby="pending-title"><h3 id="pending-title">待处理事项</h3><div class="action-grid"><router-link class="ui-card" v-for="item in summary?.pending || []" :key="item.id" :to="item.path" :data-state="item.severity"><small>{{ item.kind }}</small><b>{{ item.count ?? item.label }}</b><span>{{ item.detail }}</span></router-link><UiNotice v-if="summary && !summary.pending.length" kind="empty">权限范围内没有待办。</UiNotice></div></section>
    <section class="summary-section" aria-labelledby="anomaly-title"><h3 id="anomaly-title">运行与异常</h3><div class="action-grid"><router-link class="ui-card" v-for="item in summary?.anomalies || []" :key="item.id" :to="item.id === 'runtime' ? '/admin?runtime=1' : item.path" :data-state="item.severity"><small>{{ item.kind }}</small><b>{{ item.label }}</b><span>{{ item.detail }}</span></router-link><UiNotice v-if="summary && !summary.anomalies.length" kind="empty">权限范围内没有异常摘要。</UiNotice></div></section>
    <section class="summary-section" aria-labelledby="activity-title"><h3 id="activity-title">最近活动</h3><div class="activity-list"><router-link class="ui-card" v-for="item in summary?.recentActivities || []" :key="item.id" :to="item.occurredAt ? { path: '/admin/system/audit', query: { eventId: item.id } } : item.path"><span><b>{{ item.label }}</b><small>{{ item.kind }} · {{ item.occurredAt ? new Date(item.occurredAt).toLocaleString() : '本次采样' }}</small></span><em>{{ item.detail }}</em></router-link><UiNotice v-if="summary && !summary.recentActivities.length" kind="empty">权限范围内暂无最近活动。</UiNotice></div></section>
    <section class="summary-section" aria-labelledby="modules-title"><h3 id="modules-title">全部可用任务</h3><div class="module-grid"><router-link class="ui-card" v-for="item in modules" :key="item.id" :to="item.path"><small>{{ item.domain }}</small><b>{{ item.icon }} {{ item.label }}</b><span>进入任务</span></router-link></div></section>
  </section>
</template>

<style scoped>
.workbench{display:grid;gap:16px}.workbench>header{display:flex;align-items:flex-start;justify-content:space-between;gap:16px;padding:20px;border:1px solid #35424a;background:#101821}.workbench h2{margin:5px 0;font-size:24px}.workbench p{margin:4px 0;color:#87949a;line-height:1.6}.workbench small{color:#d5b85e;font-size:12px;font-weight:900;letter-spacing:.08em}.sampling{display:grid;justify-items:end;gap:8px;color:#87949a;font-size:12px}.summary-section{display:grid;gap:9px}.summary-section h3{margin:0;color:#c5ced2;font-size:15px}.action-grid,.module-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px}.action-grid a,.module-grid a,.activity-list a{display:flex;min-width:0;flex-direction:column;gap:8px;padding:18px;border:1px solid #35424a;background:#0e161d;color:#fff;text-decoration:none}.action-grid a:hover,.module-grid a:hover,.activity-list a:hover{border-color:#c1a44e}.action-grid a[data-state="warning"],.action-grid a[data-state="critical"],.action-grid a[data-state="attention"],.action-grid a[data-state="unavailable"]{border-color:#9a583f;background:#21130e}.action-grid b{font-size:25px}.action-grid span,.module-grid span{color:#87949a;font-size:14px}.module-grid{grid-template-columns:repeat(4,minmax(0,1fr))}.module-grid b{overflow-wrap:anywhere}.activity-list{display:grid;gap:8px}.activity-list a{display:grid;grid-template-columns:minmax(160px,.7fr) minmax(0,1fr);align-items:center;padding:12px 16px}.activity-list a span{display:grid;gap:3px}.activity-list em{color:#aeb8bc;font-style:normal;overflow-wrap:anywhere}
@media(max-width:1050px){.module-grid{grid-template-columns:repeat(3,minmax(0,1fr))}}@media(max-width:700px){.workbench>header{align-items:stretch;flex-direction:column}.sampling{justify-items:stretch}.action-grid,.module-grid{grid-template-columns:1fr}.activity-list a{grid-template-columns:1fr}.workbench button{width:100%}}
</style>
