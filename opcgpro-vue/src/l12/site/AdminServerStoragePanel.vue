<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import AdminDrawer from './AdminDrawer.vue'
import { adminApi, hasPermission, platformState, type RuntimeStatus, type ServerStorageStatus } from '@/l12/platform'

const emit = defineEmits<{ notice: [value: string] }>()
const runtime = ref<RuntimeStatus | null>(null)
const runtimeError = ref('')
const details = ref<'categories'|'runtime'|null>(null)
const canReadStorage = computed(() => hasPermission('admin.security.read'))
const canReadRuntime = computed(() => hasPermission('admin.runtime.read') && hasPermission('releases.runtime.read'))
let generation = 0
const observedAt = computed(() => runtime.value ? new Date(runtime.value.observedAt).toLocaleString() : '未加载')
const httpBudgetState = computed(() => {
  const performance = runtime.value?.httpPerformance
  if (!performance?.sampleSufficient || performance.withinBudget == null) return '采样不足'
  return performance.withinBudget ? '预算内' : '超出预算'
})
const status = ref<ServerStorageStatus | null>(null)
const loading = ref(false)
const error = ref('')
// The last successful sample stays on screen when a read fails: an empty panel is worse than a
// clearly dated one.
const lastSuccessAt = ref('')

function format(bytes: number) {
  if (!Number.isFinite(bytes) || bytes < 0) return '—'
  const units = ['B', 'KB', 'MB', 'GB', 'TB']
  let value = bytes
  let index = 0
  while (value >= 1024 && index < units.length - 1) { value /= 1024; index++ }
  return `${value >= 10 || index === 0 ? Math.round(value) : value.toFixed(1)} ${units[index]}`
}
function percent(used: number, total: number) { return total > 0 ? Math.min(100, Math.round(used / total * 100)) : 0 }
function pad(value: number) { return value.toString().padStart(2, '0') }
function formatUtc(value: string) {
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return '—'
  return `${date.getUTCFullYear()}-${pad(date.getUTCMonth() + 1)}-${pad(date.getUTCDate())} ${pad(date.getUTCHours())}:${pad(date.getUTCMinutes())}:${pad(date.getUTCSeconds())}`
}
function formatLocal(value: string) {
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return '—'
  return `${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`
}

const warningPercent = computed(() => status.value?.thresholds?.warningPercent ?? 80)
const criticalPercent = computed(() => status.value?.thresholds?.criticalPercent ?? 90)
function toneOf(usedPercent: number): 'ok' | 'warn' | 'critical' {
  if (usedPercent >= criticalPercent.value) return 'critical'
  if (usedPercent >= warningPercent.value) return 'warn'
  return 'ok'
}
function toneLabel(tone: 'ok' | 'warn' | 'critical') {
  return tone === 'critical' ? '接近满载' : tone === 'warn' ? '偏高' : '正常'
}
const volumes = computed(() => [...(status.value?.volumes ?? [])]
  .map(volume => ({ ...volume, usedPercent: percent(volume.usedBytes, volume.totalBytes) }))
  .sort((left, right) => right.usedPercent - left.usedPercent))
const tightestVolumeId = computed(() => volumes.value[0]?.id ?? '')

const trendSummary = computed(() => {
  const points = status.value?.trend ?? []
  if (points.length < 2) return null
  const first = points[0]
  const last = points[points.length - 1]
  const common = Object.keys(first.volumeUsedPercent)
    .filter(id => Number.isFinite(last.volumeUsedPercent[id]))
    .map(id => ({ id, delta: last.volumeUsedPercent[id] - first.volumeUsedPercent[id] }))
  if (!common.length) return null
  const largest = common.sort((a, b) => Math.abs(b.delta) - Math.abs(a.delta))[0]
  return { samples: points.length, from: first.observedAt, to: last.observedAt, ...largest }
})
function volumeLabel(id: string) { return status.value?.volumes.find(volume => volume.id === id)?.label || '存储卷' }

const categoryStates: Record<string, string> = {
  ok: '',
  missing: '未部署/路径不存在',
  denied: '无权限读取（服务账号不可读）',
  timeout: '读取超时',
}
function categoryStateLabel(category: { state: string }) { return categoryStates[category.state] ?? '状态未知' }
// The volume a category belongs to is decided by the server; the page only looks it up.
function categoryShare(category: { bytes: number; volumeId: string | null; state: string }) {
  if (category.state !== 'ok' || !category.volumeId) return ''
  const volume = volumes.value.find(item => item.id === category.volumeId)
  if (!volume || volume.totalBytes <= 0) return ''
  const share = Math.max(0, Math.round(category.bytes * 100 / volume.totalBytes))
  return `占${volume.label} ${share}%`
}
// A gate timeout can serve a previous snapshot with identical observed and cached times.
const staleLabel = computed(() => {
  const cached = status.value?.cachedFrom
  if (!cached || !status.value) return ''
  if (!status.value.stale && Date.parse(cached) === Date.parse(status.value.observedAt)) return ''
  return `本次读取未能及时完成，以下为 UTC ${formatUtc(cached)} 的采样`
})
const sampledLabel = computed(() => {
  const observed = status.value?.observedAt
  if (!observed) return ''
  return `服务器采样 UTC ${formatUtc(observed)} ｜ 本地 ${formatLocal(observed)}`
})
const refreshLabel = computed(() => {
  if (loading.value) return '刷新中…'
  return lastSuccessAt.value ? `刷新（数据 ${formatLocal(lastSuccessAt.value)}）` : '刷新'
})

async function load() {
  const id = ++generation
  loading.value = true
  error.value = runtimeError.value = ''
  const storageRequest = async () => {
    if (!canReadStorage.value) return
    try {
      const result = await adminApi.serverStorage()
      if (id !== generation) return
      status.value = result
      lastSuccessAt.value = result.observedAt
    } catch (cause) {
      if (id !== generation) return
      const message = cause instanceof Error ? cause.message : '服务器存储状态读取失败'
      error.value = lastSuccessAt.value
        ? `本次读取失败，以下为 UTC ${formatUtc(lastSuccessAt.value)} 的数据。 ${message}`
        : `本次读取失败。 ${message}`
      emit('notice', message)
    }
  }
  const runtimeRequest = async () => {
    if (!canReadRuntime.value) return
    try {
      const result = await adminApi.runtimeStatus()
      if (id === generation) runtime.value = result
    } catch (cause) {
      if (id === generation) runtimeError.value = cause instanceof Error ? cause.message : '运行状态读取失败'
    }
  }
  await Promise.all([storageRequest(), runtimeRequest()])
  if (id === generation) loading.value = false
}
watch([canReadStorage, canReadRuntime, () => platformState.account?.id, () => platformState.token,
  () => platformState.account?.permissionVersion], () => {
  details.value = null
  status.value = null
  runtime.value = null
  lastSuccessAt.value = ''
  void load()
}, { immediate: true, flush: 'sync' })
onBeforeUnmount(() => { generation++ })
</script>
<template>
  <section class="storage-panel">
    <header>
      <div>
        <h2>服务器状态与存储</h2>
        <p>各项独立采样，刷新时按当前权限读取。</p>
      </div>
      <div class="header-actions">
        <button v-if="runtime" type="button" class="ghost" @click="details = 'runtime'">运行与延迟详情</button>
        <button type="button" :disabled="loading" @click="load">{{ refreshLabel }}</button>
      </div>
    </header>
    <p v-if="loading" role="status" data-read-state="loading">正在读取服务器状态…</p>
    <p v-if="runtimeError" class="failure" role="alert">运行状态读取失败。{{ runtimeError }}<span v-if="runtime"> · 上次采样 {{ observedAt }}</span></p>
    <template v-if="runtime">
      <section class="runtime-grid">
        <article><small>服务版本</small><b>{{ runtime.serviceVersion }}</b><span>{{ observedAt }}</span></article>
        <article><small>在线账号 / WS</small><b>{{ runtime.onlineAccountCount }} / {{ runtime.webSocketConnectionCount }}</b><span>账号 / 连接</span></article>
        <article><small>房间 / 对局</small><b>{{ runtime.roomCount }} / {{ runtime.activeGameCount }}</b><span>房间 / 进行中</span></article>
        <article class="http-budget" :class="{ failed: runtime.httpPerformance.withinBudget === false }"><small>HTTP 低卡顿预算</small><b>{{ httpBudgetState }}</b><span>最近 {{ runtime.httpPerformance.windowSeconds }} 秒 · {{ runtime.httpPerformance.sampleCount }} 个有效样本</span></article>
        <article><small>应用延迟</small><b>{{ runtime.httpPerformance.averageDurationMilliseconds }} ms</b><span>P95 {{ runtime.httpPerformance.p95LatencyBand }}</span></article>
        <article><small>429 / 5xx</small><b>{{ runtime.httpPerformance.rateLimitedCount }} / {{ runtime.httpPerformance.serverErrorCount }}</b><span>{{ runtime.httpPerformance.rateLimitedPercent }}% / {{ runtime.httpPerformance.serverErrorPercent }}%</span></article>
      </section>
      <AdminDrawer v-if="details === 'runtime'" title="运行与延迟详情" @close="details = null">
        <section class="runtime-grid">
          <article><small>卡牌数据</small><b>{{ runtime.cardCount }}</b><span>当前加载卡牌</span></article>
          <article><small>卡图 CDN</small><b>{{ runtime.cdn?.state }}</b><span>{{ runtime.cdn?.configured ? '已配置' : '未配置' }} · {{ runtime.cdn?.detail || runtime.cdn?.name }}</span></article>
          <article><small>样本构成</small><b>{{ runtime.httpPerformance.readSampleCount }} / {{ runtime.httpPerformance.mutationSampleCount }}</b><span>读取 / 写入 · 状态探针 {{ runtime.httpPerformance.diagnosticRequestCount }}</span></article>
          <article><small>在途 / 峰值</small><b>{{ runtime.httpPerformance.inFlight }} / {{ runtime.httpPerformance.peakInFlight }}</b><span>当前 / 最近一分钟峰值</span></article>
          <article><small>慢请求</small><b>{{ runtime.httpPerformance.slowRequestCount }}</b><span>{{ runtime.httpPerformance.slowRequestPercent }}% · 超过 {{ runtime.httpPerformance.slowRequestThresholdMilliseconds }} ms</span></article>
          <article><small>计划性 503 / 客户端断开</small><b>{{ runtime.httpPerformance.expectedUnavailableCount }} / {{ runtime.httpPerformance.clientCancelledCount }}</b><span>独立观察，不计入 5xx 故障率</span></article>
        </section>
      </AdminDrawer>
    </template>
    <template v-if="canReadStorage">
    <p v-if="staleLabel" class="stale" role="status">{{ staleLabel }}</p>
    <p v-if="error" class="failure" role="alert">{{ error }} <button type="button" :disabled="loading" @click="load">重试</button></p>
    <template v-if="status">
      <section class="health-summary" :data-health="status.health"><small>{{ staleLabel || error || loading ? '上次容量结论' : '容量结论' }}</small><h3>{{ status.conclusion }}</h3><p>{{ status.impact }}</p><b>{{ status.recommendedAction }}</b></section>
      <p :class="{ stale: status.unavailableSourceCount }">采样新鲜度 · {{ sampledLabel }} · {{ status.sampleState === 'unavailable' ? '暂无可用卷' : status.sampleState === 'partial' ? '部分可用' : '完整' }} · 不可用来源 {{ status.unavailableSourceCount ?? '—' }}</p>
      <p>权威阈值 · {{ status.thresholds?.source || '沿用默认值' }} · 关注 {{ warningPercent }}% · 紧张 {{ criticalPercent }}%</p>
      <section class="volumes">
        <article v-for="volume in volumes" :key="volume.id" :class="`tone-${toneOf(volume.usedPercent)}`">
          <div>
            <b>{{ volume.label }}</b>
            <span v-if="volume.id === tightestVolumeId" class="tightest">最紧张</span>
            <span class="usage">{{ format(volume.usedBytes) }} / {{ format(volume.totalBytes) }}（{{ volume.usedPercent }}%）· {{ toneLabel(toneOf(volume.usedPercent)) }}</span>
          </div>
          <div class="bar" role="presentation"><i :style="{ width: `${volume.usedPercent}%` }"></i></div>
          <small>剩余 {{ format(volume.freeBytes) }}</small>
        </article>
      </section>
      <section class="trend"><h3>本次服务进程趋势</h3><small>{{ status.trendDescription }}</small><p v-if="trendSummary">{{ trendSummary.samples }} 个样本 · {{ volumeLabel(trendSummary.id) }} 变化 {{ trendSummary.delta > 0 ? '+' : '' }}{{ trendSummary.delta }} 个百分点 · {{ formatUtc(trendSummary.from) }} 至 {{ formatUtc(trendSummary.to) }} UTC</p><p v-else>样本不足，暂不给出趋势结论。</p></section>
      <button class="details" type="button" @click="details = 'categories'">占用分类 · {{ status.categories.length }} 项</button>
      <AdminDrawer v-if="details === 'categories'" title="占用分类" @close="details = null">
        <p>{{ sampledLabel }}</p>
        <section class="categories"><article v-for="category in status.categories" :key="category.id" :class="`state-${category.state}`"><span><b>{{ category.label }}</b><small v-if="categoryShare(category)" class="share">{{ categoryShare(category) }}</small></span><span class="bytes">{{ category.state === 'ok' ? format(category.bytes) : categoryStateLabel(category) }}</span></article></section>
      </AdminDrawer>
    </template>
    <p v-else-if="!loading && !error" class="empty">暂无可用的服务器存储数据。</p>
    <footer class="sampled">
      <span v-if="status?.stale">本次返回上次采样。</span>
      <span>分类大小缓存约 30 秒，连续刷新可能得到同一份数据。</span>
    </footer>
    </template>
  </section>
</template>
<style scoped>
.runtime-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(190px,100%),1fr));gap:10px;margin-top:16px}
.runtime-grid article{display:grid;gap:5px;align-content:start;padding:12px;border:1px solid #35424a;overflow-wrap:anywhere;color:#c0cccf}
.runtime-grid b{font-size:18px;color:#e7e2d3}
.runtime-grid .failed{border-color:#9b3e49}
.storage-panel,.categories,.storage-panel header,.categories article>*{min-width:0;overflow-wrap:anywhere}
.trend,.details{margin-top:14px}
.categories article{padding:10px 0;border-bottom:1px solid #35424a}
.storage-panel{padding:22px;border:1px solid #35424a;background:#0e161d}
.storage-panel header{display:flex;justify-content:space-between;gap:20px}
.header-actions{display:flex;flex-direction:column;gap:8px;align-items:flex-end}
.storage-panel h2,.storage-panel h3{margin:0;color:#e7e2d3;font-family:inherit}
.storage-panel small{color:#879092}
.storage-panel p{margin:8px 0 0;color:#b9c2c6}
.storage-panel button{padding:8px 14px;border:1px solid #4c5a63;background:#16222b;color:#dfe6e9;font-family:inherit;cursor:pointer}
.storage-panel button:disabled{opacity:.6;cursor:default}
.storage-panel button.ghost{background:transparent}
.failure{margin:14px 0;padding:10px 12px;border:1px solid #9b3e49;background:rgba(38,10,14,.6);color:#f2b7bd}
.stale{margin:14px 0 0;padding:8px 12px;border:1px solid #8a6b25;background:rgba(48,34,10,.6);color:#f1d77e}
.health-summary{margin-top:16px;padding:14px;border:1px solid #35424a;background:#101a22}
.health-summary h3{margin:6px 0;font-size:18px}
.volumes{display:grid;gap:12px;margin-top:16px;grid-template-columns:repeat(auto-fit,minmax(240px,1fr))}
.volumes article{padding:12px;border:1px solid #35424a;background:#101a22;display:flex;flex-direction:column;gap:8px}
.volumes article.tone-warn{border-color:#8a6b25}
.volumes article.tone-critical{border-color:#9b3e49;background:rgba(38,10,14,.55)}
.volumes b{color:#e7e2d3}
.tightest{margin-left:8px;padding:1px 6px;border:1px solid #8a6b25;color:#d8ba68;font-size:12px}
.usage{display:block;color:#b9c2c6;font-variant-numeric:tabular-nums}
.bar{height:6px;background:#1b2831;border-radius:3px;overflow:hidden}
.bar i{display:block;height:100%;background:#6f8f7a}
.tone-warn .bar i{background:#d8ba68}
.tone-critical .bar i{background:#e07a5f}
.categories{display:grid;gap:6px;margin-top:8px}
.categories article{display:flex;justify-content:space-between;gap:12px;color:#b9c2c6}
.bytes{font-variant-numeric:tabular-nums}
.categories small.share{margin-left:8px;color:#879092;font-variant-numeric:tabular-nums}
.categories article.state-denied .bytes{color:#f2b7bd}
.categories article.state-missing .bytes{color:#d8ba68}
.categories article.state-timeout .bytes{color:#d8ba68}
.sampled{display:flex;flex-wrap:wrap;gap:6px 16px;margin-top:16px;color:#879092;font-size:13px;font-variant-numeric:tabular-nums}
@media(max-width:760px){.storage-panel header{align-items:stretch;flex-direction:column}.header-actions{flex-direction:column;align-items:stretch}.header-actions button{width:100%}.volumes{grid-template-columns:1fr}}
</style>
