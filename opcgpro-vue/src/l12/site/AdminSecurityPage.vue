<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { adminApi, hasPermission, type AuditArchiveOperation, type AuditArchiveRecovery, type AuditArchiveSegment, type SecurityStatus } from '@/l12/platform'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import AdminDrawer from './AdminDrawer.vue'
import { useAdminRiskAction } from './useAdminRiskAction'

const status = ref<SecurityStatus | null>(null); const archives = ref<AuditArchiveSegment[]>([])
const preview = ref<AuditArchiveOperation | null>(null); const recovery = ref<AuditArchiveRecovery | null>(null)
const archivePreviewKey = ref('')
let previewGeneration = 0
const previewing = ref(false)
const retentionDays = ref(365); const reason = ref('定期安全审计归档'); const loading = ref(false); const notice = ref('')
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction(() => {
  previewGeneration++; preview.value = null; archivePreviewKey.value = ''
})
const archiveInputKey = computed(() => [retentionDays.value, status.value?.platformVersion ?? '', reason.value.trim()].join('\n'))
const previewReady = computed(() => Boolean(preview.value && !preview.value.applied && archivePreviewKey.value === archiveInputKey.value))

const archiveFailed = ref(false)
const drawer = ref<'recovery'|'archive'|'history'|null>(null)
const rehearsing = ref(false)
async function load() {
  if (loading.value) return
  loading.value = true
  try {
    const [security, history] = await Promise.allSettled([adminApi.securityStatus(), adminApi.auditArchives()])
    status.value = security.status === 'fulfilled' ? security.value : null
    archiveFailed.value = history.status === 'rejected'
    archives.value = history.status === 'fulfilled' ? history.value : []
    if (archiveFailed.value) { preview.value = null; archivePreviewKey.value = '' }
  } finally { loading.value = false }
}
async function performArchive(dryRun: boolean) {
  if (previewing.value || loading.value || archiveFailed.value || !hasPermission('admin.audit.archive') || (!dryRun && !previewReady.value)) return
  if (!status.value || !reason.value.trim()) { notice.value = '请填写归档理由'; return }
  const key = archiveInputKey.value
  const generation = ++previewGeneration
  if (dryRun) { preview.value = null; previewing.value = true }
  try {
    const result = await adminApi.archiveAudit(retentionDays.value, status.value.platformVersion, dryRun, reason.value.trim())
    if (generation !== previewGeneration || key !== archiveInputKey.value || !hasPermission('admin.audit.archive')) return
    if ('commandId' in result) notice.value = `归档命令已提交：${result.commandId}`
    else { preview.value = result; archivePreviewKey.value = dryRun ? archiveInputKey.value : ''; notice.value = result.applied ? '审计归档已执行' : `预演完成：${result.eligibleEvents} 条可归档` }
    if (!dryRun) await load()
  } catch (error) {
    if (!dryRun) throw error
    if (generation === previewGeneration) notice.value = error instanceof Error ? error.message : '归档预演失败'
  } finally {
    if (dryRun) previewing.value = false
    else archivePreviewKey.value = ''
  }
}
function archive() {
  if (!previewReady.value || !preview.value) { notice.value = '请先对当前保留天数、平台版本和理由完成归档预演'; return }
  drawer.value = null
  requestRiskAction({
    review: { id: 'audit / v' + status.value?.platformVersion + ' · 保留 ' + retentionDays.value + ' 天', reason: reason.value.trim(), preview: true }, allowed: () => hasPermission('admin.audit.archive') && previewReady.value,
    inputs: () => [archiveInputKey.value, preview.value, archivePreviewKey.value, loading.value],
    title: '执行审计归档', target: `${preview.value.eligibleEvents} 条审计事件`, targetLabel: '范围', impact: '系统会创建校验归档段；主审计事件保持不删除。', confirmLabel: '确认执行归档', severity: 'danger', run: () => performArchive(false) })
}
async function rehearse() {
  if (rehearsing.value || !hasPermission('admin.security.read')) return
  recovery.value = null
  rehearsing.value = true
  try {
    recovery.value = await adminApi.rehearseAuditRecovery()
    notice.value = recovery.value.success ? '恢复演练通过' : `恢复演练失败。 ${recovery.value.error || '未知错误'}`
  } catch (cause) { notice.value = cause instanceof Error ? cause.message : '恢复演练失败' }
  finally { rehearsing.value = false }
}
watch([archiveInputKey, () => hasPermission('admin.audit.archive')], () => {
  previewGeneration++; preview.value = null; archivePreviewKey.value = ''
}, { flush: 'sync' })
onMounted(load)
</script>

<template>
  <section class="security-page">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :target-label="riskAction.targetLabel" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header><div><h2>安全治理</h2><p>查看安全结论、审计可用性和恢复边界；归档执行必须先预演。</p></div><button :disabled="loading" @click="load">刷新</button></header>
    <p v-if="notice" class="notice" role="status">{{ notice }}</p>
    <p v-if="loading" role="status" data-read-state="loading">正在读取安全状态…</p>
    <template v-else>
    <p v-if="!status || archiveFailed" role="alert" data-read-state="error">
      {{ [!status && '安全状态', archiveFailed && '审计归档'].filter(Boolean).join('、') }}读取失败
      <button type="button" @click="load()">重试</button>
    </p>
    <section v-if="status" class="metrics"><article><small>活跃管理员</small><b>{{ status.activeApprovers }}</b><span>具备管理权限的账号</span></article><article><small>高风险审计</small><b>{{ status.highRiskAuditAvailable ? '可用' : '阻断' }}</b><span>保留 {{ status.auditRetentionDays }} 天</span></article><article><small>禁用 / 登录锁定</small><b>{{ status.disabledAccounts }} / {{ status.activeLoginLocks }}</b></article><article><small>平台版本</small><b>v{{ status.platformVersion }}</b></article></section>
    <section v-if="status?.alerts.length" class="panel alerts"><h3>需要关注</h3><article v-for="alert in status.alerts" :key="alert.code" :data-severity="alert.severity"><b>{{ alert.code }} · {{ alert.count }}</b><span>{{ alert.message }}</span></article></section>
    <p v-if="status && !status.alerts.length" class="alerts">本次读取未返回安全告警。</p>
    <section v-if="status" class="panel actions">
      <h3>审计与恢复</h3>
      <p>归档 {{ status.auditArchiveSegments }} 段 · 最近归档 {{ status.lastAuditArchiveAt ? new Date(status.lastAuditArchiveAt).toLocaleString() : '无记录' }}</p>
      <div><button type="button" @click="drawer='recovery'">恢复演练</button>
      <button v-if="hasPermission('admin.audit.archive')" type="button" :disabled="archiveFailed" @click="drawer='archive'">归档预演与执行</button>
      <button type="button" :disabled="archiveFailed" @click="drawer='history'">归档历史</button></div>
    </section>
    <AdminDrawer v-if="drawer && status" :title="drawer === 'recovery' ? '恢复演练' : drawer === 'archive' ? '独立审计归档' : '归档历史'"
      :busy="rehearsing || previewing" @close="drawer = null">
      <p v-if="notice" class="notice" role="status">{{ notice }}</p>
      <section v-if="drawer === 'recovery'" class="panel"><h3>恢复边界</h3><p>服务器离线恢复：{{ status?.offlineBootstrapUsed ? '一次性入口已使用' : status?.offlineBootstrapEnabled && status?.offlineBootstrapCredentialConfigured ? '显式启用' : '默认关闭或未配置' }}</p><p>仅服务器 CLI 可用；后台操作不要求另一名管理员批准。</p><p>MFA：{{ status?.mfa.enrollmentEnabled ? '已启用' : '未启用' }}</p><button :disabled="rehearsing" @click="rehearse">执行只读恢复演练</button><p v-if="recovery">{{ recovery.success ? '通过' : '失败' }} · {{ recovery.segments }} 段 / {{ recovery.events }} 条</p></section>
      <section v-if="drawer === 'archive' && !archiveFailed" class="panel archive">
        <template v-if="status && hasPermission('admin.audit.archive')"><label>保留天数<input v-model.number="retentionDays" type="number" min="30" max="3650"></label><label>理由<input v-model="reason" maxlength="500"></label><div><button :disabled="previewing || loading" @click="performArchive(true)">1. 预演</button><button class="danger" :disabled="!previewReady || previewing || loading || !hasPermission('admin.audit.archive')" @click="archive">2. 执行</button></div></template>
        <p v-if="previewReady && preview">本次涉及 {{ preview.eligibleEvents }} 条。主审计事件仍保留。</p>
      </section>
      <section v-if="drawer === 'history' && !archiveFailed" class="panel archive">
        <p v-if="!archives.length">暂无归档记录</p><article v-for="item in archives" :key="item.id"><code>{{ item.id }}</code><span>{{ item.eventCount }} 条 · {{ new Date(item.createdAt).toLocaleString() }}</span></article></section>
    </AdminDrawer>
    </template>
  </section>
</template>

<style scoped>
.actions, [data-read-state]{grid-column:1/-1}.actions>div{display:flex;flex-wrap:wrap;gap:8px}
.panel,.notice{overflow-wrap:anywhere}.archive>div{display:flex;flex-wrap:wrap;gap:8px}
.security-page{display:grid;grid-template-columns:1fr 1fr;gap:14px}.security-page>header,.security-page>.notice,.metrics,.alerts{grid-column:1/-1}.security-page>header{display:flex;justify-content:space-between;gap:16px}.security-page h2,.security-page h3{margin:0 0 8px}.security-page p,.security-page span,.security-page small{color:#89979d}.security-page button,.security-page input{box-sizing:border-box;min-height:38px;padding:7px 10px;border:1px solid #4b5961;background:#080e13;color:#fff}.metrics{display:grid;grid-template-columns:repeat(4,1fr);gap:9px}.metrics article,.panel{display:grid;gap:8px;padding:16px;border:1px solid #35424a;background:#0e161d}.metrics b{font-size:22px}.alerts article,.archive article{display:flex;justify-content:space-between;gap:12px;padding:9px 0;border-top:1px solid #303c43}.alerts article[data-severity="critical"]{color:#ef8994}.archive label{display:grid;gap:5px}.archive>div{display:flex;gap:8px}.danger{border-color:#84424b!important;color:#ef8994!important}.notice{padding:10px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584!important}
@media(max-width:800px){.security-page{grid-template-columns:1fr}.security-page>header,.metrics,.alerts{grid-column:auto}.security-page>header{flex-direction:column}.security-page>header button{width:100%}.metrics{grid-template-columns:1fr 1fr}}@media(max-width:520px){.metrics{grid-template-columns:1fr}.archive>div{display:grid}}
.security-page,.security-page>header,.security-page>header>div,.metrics,.metrics article,.panel,.archive label{box-sizing:border-box;min-width:0;max-width:100%}.security-page button,.security-page input{max-width:100%;white-space:normal}.security-page p,.security-page span,.security-page code{overflow-wrap:anywhere}@media(max-width:520px){.security-page>header button,.archive button,.archive input{width:100%}}
</style>
