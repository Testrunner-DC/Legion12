<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { authState, platformState, adminApi, getEffectiveOperationsPolicy, hasPermission, type OperationsConfigView } from '@/l12/platform'
import { l12State } from '@/l12/net'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import { useAdminRiskAction } from './useAdminRiskAction'

const gate = ref<Awaited<ReturnType<typeof getEffectiveOperationsPolicy>>['maintenance']>()
const checkedAt = ref('')
const scheduled = computed(() => {
  if (!gate.value || !current.value) return '未核对'
  const plan = current.value.config.maintenance
  if (!plan.enabled) return '未启用'
  if (!gate.value.entryBlocked) return '未阻断'
  const now = Date.parse(checkedAt.value)
  if (plan.endsAt && now >= Date.parse(plan.endsAt)) return '已到期'
  if (plan.startsAt && now < Date.parse(plan.startsAt) - 3600000) return '已预约，未到准入限制时间'
  return plan.startsAt && now < Date.parse(plan.startsAt) ? '开始前一小时，已阻断' : '维护生效，已阻断'
})
function acceptPolicy(policy: Awaited<ReturnType<typeof getEffectiveOperationsPolicy>>) {
  if (!current.value || current.value.version !== policy.version || (l12State.operationsPolicy?.version ?? 0) > policy.version)
    throw new Error('配置版本已变化，请重新核对准入')
  gate.value = policy.maintenance
  checkedAt.value = new Date().toISOString()
}
const current = ref<OperationsConfigView | null>(null)
const hours = ref(2)
const busy = ref(false)
const notice = ref('')
const failed = ref(false)
const active = computed(() => current.value?.immediateMaintenance?.enabled === true)
const supported = computed(() => current.value?.immediateMaintenance !== undefined)
const validHours = computed(() => Number.isInteger(hours.value) && hours.value >= 1 && hours.value <= 168)
const canWrite = computed(() => hasPermission('admin.operations.write'))
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction()

let session = 0
async function refresh() {
  if (busy.value) return
  const owner = session
  busy.value = true
  gate.value = undefined
  notice.value = ''
  try {
    const config = await adminApi.operationsConfig()
    if (session !== owner) return
    current.value = config
    if (current.value.immediateMaintenance) hours.value = current.value.immediateMaintenance.expectedDurationHours
    const policy = await getEffectiveOperationsPolicy()
    if (session !== owner) return
    acceptPolicy(policy)
    failed.value = false
  } catch (error) {
    if (session !== owner) return
    failed.value = true
    notice.value = error instanceof Error ? error.message : '维护状态读取失败，请重试'
  } finally { if (session === owner) busy.value = false }
}
async function performMaintenanceChange(begin: boolean) {
  if (busy.value || !current.value || !supported.value || !canWrite.value || (begin && !validHours.value)) return
  const owner = session
  busy.value = true
  notice.value = ''
  failed.value = false
  try {
    const result = begin
      ? await adminApi.beginImmediateMaintenance(hours.value, '管理员开启即时维护，允许进行中对局完成', current.value.version)
      : await adminApi.endImmediateMaintenance('管理员结束即时维护', current.value.version)
    if (session !== owner) return
    current.value = result.current
    gate.value = undefined
    notice.value = begin
      ? `即时维护已开启：新对局已关闭，进行中的对局可以打完。预计维护 ${result.current.immediateMaintenance?.expectedDurationHours ?? hours.value} 小时。`
      : '即时维护已结束；原预约维护计划保持不变。'
    // Failed read-back must not misreport a successfully applied command.
    try {
      const policy = await getEffectiveOperationsPolicy()
      if (session !== owner) return
      acceptPolicy(policy)
      if (policy.version >= (l12State.operationsPolicy?.version ?? 0)) l12State.operationsPolicy = policy
      if (!begin && policy.maintenance.entryBlocked) notice.value += '预约维护仍在生效，新对局暂未开放。'
      else if (!begin) notice.value += '新对局已恢复开放。'
    } catch { if (session === owner) notice.value += '实时策略读取暂不可用，请刷新确认入口状态。' }
  } catch (error) {
    if (session !== owner) return
    failed.value = true
    notice.value = `${error instanceof Error ? error.message : '维护操作失败'}；请刷新状态后再操作。`
    throw error
  } finally { if (session === owner) busy.value = false }
}
function changeMaintenance(begin: boolean) {
  if (busy.value || !current.value || !supported.value || !canWrite.value || (begin && !validHours.value)) return
  requestRiskAction({
    review: { id: 'immediate-maintenance / v' + current.value.version, reason: begin ? '管理员开启即时维护，允许进行中对局完成' : '管理员结束即时维护' }, allowed: () => canWrite.value,
    inputs: () => [current.value?.version, active.value, supported.value, hours.value],
    title: begin ? '立即进入维护' : '结束即时维护', target: begin ? `预计 ${hours.value} 小时` : '当前即时维护', targetLabel: '维护状态',
    impact: begin ? '所有新对局入口会立即关闭，进行中对局仍可完成与重连。预计时长只用于广播，不会自动结束维护。' : '即时维护门禁会解除；若预约维护仍在生效，新对局仍不会开放。',
    confirmLabel: begin ? '确认进入维护' : '确认结束即时维护', severity: begin ? 'danger' : 'warning',
    run: () => performMaintenanceChange(begin),
  })
}
watch([() => authState.verified, () => platformState.account?.id, () => platformState.token,
  () => platformState.account?.permissionVersion, () => platformState.account?.role,
  () => platformState.account?.permissions?.join()], () => {
  const owner = ++session
  current.value = null
  gate.value = undefined
  busy.value = failed.value = false
  notice.value = checkedAt.value = ''
  hours.value = 2
  // Wait for synchronous credential and permission changes to settle.
  queueMicrotask(() => {
    if (owner === session && authState.verified && hasPermission('admin.operations.read')) void refresh()
  })
}, { flush: 'sync' })
onBeforeUnmount(() => { session++ })
onMounted(refresh)
</script>

<template>
  <section class="immediate-maintenance" data-ui-contract="immediate-maintenance-independent">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :target-label="riskAction.targetLabel" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header><div><h3>立即维护</h3><p>只关闭新开对局，现有对局可继续和重连；网站、后台保持可用。</p></div><button type="button" :disabled="busy" @click="refresh">刷新状态</button></header>
    <div v-if="gate && current" class="admission">
      <b>{{ gate.entryBlocked ? '新对局关闭' : '新对局开放' }}</b>
      <span>即时维护 · {{ active ? '生效，已阻断' : '未开启' }}</span>
      <span>预约维护 · {{ scheduled }}</span>
      <small>策略 v{{ current.version }} · 核对时间 {{ new Date(checkedAt).toLocaleString() }} · 预约时段以本地时间显示，未保存编辑不计入。</small>
    </div>
    <p v-else class="maintenance-state">{{ busy ? '正在核对准入…' : '新对局准入未取得，请刷新确认' }}</p>
    <p v-if="current && !supported" class="maintenance-note">当前后端尚不支持即时维护，请先部署匹配版本。</p>
    <div v-if="canWrite" class="immediate-maintenance-actions">
      <label>预计维护时长（小时）<input v-model.number="hours" type="number" min="1" max="168" step="1" :disabled="busy || active"/></label>
      <button type="button" class="maintenance-begin" :disabled="busy || !canWrite || !current || !supported || active || !validHours" @click="changeMaintenance(true)">{{ busy ? '处理中…' : '维护服务器' }}</button>
      <button type="button" :disabled="busy || !canWrite || !supported || !active" @click="changeMaintenance(false)">结束即时维护</button>
    </div>
    <p class="maintenance-note">预计时长仅用于广播，到时不会自动开放。与下方预约维护独立，不保存或覆盖本页其他编辑；结束即时维护不会取消预约计划。操作后保存预约区时如提示版本已变化，请先刷新配置。</p>
    <p v-if="notice" class="maintenance-result" :class="{ failed }" role="status" aria-live="polite">{{ notice }}</p>
  </section>
</template>

<style scoped>
.admission{display:flex;align-items:center;flex-wrap:wrap;gap:10px 18px;margin-top:12px}.admission b{font-size:18px;color:#f1d58b}.admission small{width:100%}
.immediate-maintenance{padding:18px;border:1px solid #8e7540;background:#131b1e;margin-bottom:18px;color:#e7e8e1;font-size:14px;line-height:1.65}
.immediate-maintenance header{display:flex;align-items:flex-start;justify-content:space-between;gap:16px}
.immediate-maintenance h3{margin:0;font-size:20px;font-weight:800}.immediate-maintenance p{margin:8px 0}
.maintenance-state{color:#efcf7c;font-weight:700}.maintenance-note{color:#a1adad}
.immediate-maintenance-actions{display:flex;align-items:flex-end;flex-wrap:wrap;gap:12px;margin:16px 0}
.immediate-maintenance-actions label{display:flex;flex-direction:column;gap:6px;min-width:0}
.immediate-maintenance input{width:200px;max-width:100%;padding:10px;border:1px solid #647071;background:#0b1114;color:#fff}
.immediate-maintenance button{padding:10px 16px;min-height:42px;border:1px solid #718183;background:#15282b;color:#edf5ed;font-weight:700}
.immediate-maintenance button.maintenance-begin{border-color:#be9852;background:#3b2b16;color:#ffe2a4}
.immediate-maintenance button:focus-visible{outline:2px solid #70d5dd;outline-offset:2px}
.maintenance-result{padding:12px;border-left:3px solid #5bc5ac;background:#132c29}.maintenance-result.failed{border-color:#d67c7c;background:#361b22}
@media(max-width:600px){.immediate-maintenance header{flex-wrap:wrap}.immediate-maintenance-actions>*{width:100%}.immediate-maintenance input{width:100%}}
</style>
