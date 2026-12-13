<script setup lang="ts">
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { adminApi, hasPermission, platformState, type PlatformAccount, type PlatformSession, type AccountRankedRestriction } from '@/l12/platform'
import AdminAccountAccess from './AdminAccountAccess.vue'
import AdminAuditPage from './AdminAuditPage.vue'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import TournamentReputationPanel from './TournamentReputationPanel.vue'
import { useAdminRiskAction } from './useAdminRiskAction'
const route = useRoute(); const router = useRouter()
const role = ref('')
const sessionError = ref('')
const readError = ref('')
const tabs = [{ id: 'profile', label: '基本资料' }, { id: 'access', label: '身份与状态' }, { id: 'sessions', label: '登录会话' }, { id: 'audit', label: '审计记录' }, { id: 'reputation', label: '赛事信誉' }] as const
const tab = computed(() => tabs.some(item => item.id === route.query.tab) ? route.query.tab as typeof tabs[number]['id'] : 'profile')
const account = ref<PlatformAccount | null>(null); const sessions = ref<PlatformSession[]>([])
const loading = ref(false); const notice = ref(''); const reason = ref('')
const rankedRestriction = ref<AccountRankedRestriction | null>(null)
const restrictionDays = ref<number | string>(7); const restrictionReason = ref(''); const restrictionError = ref('')
let loadGeneration = 0
const canRestrictRanked = computed(() => hasPermission('admin.accounts.status.write') && !!account.value
  && account.value.username !== 'Admin' && account.value.id !== platformState.account?.id)
const manualRestrictionActive = computed(() => !!rankedRestriction.value?.restrictionUntil
  && !rankedRestriction.value.clearedAt && Date.parse(rankedRestriction.value.restrictionUntil) > Date.now())
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction()
const accountId = computed(() => String(route.params.accountId || ''))
function selectTab(next: string) { void router.push({ query: { ...route.query, tab: next } }) }
const canRead = computed(() => hasPermission('admin.accounts.read'))
const canReadSessions = computed(() => hasPermission('admin.sessions.read'))
async function load() {
  const generation = ++loadGeneration
  const id = accountId.value
  sessions.value = []
  sessionError.value = readError.value = ''
  rankedRestriction.value = null
  restrictionError.value = ''
  loading.value = true
  if (!riskBusy.value) notice.value = ''
  if (!id || !canRead.value) { account.value = null; loading.value = false; return }
  const current = () => generation === loadGeneration && id === accountId.value && canRead.value
  try {
    const found = await adminApi.account(id)
    if (generation !== loadGeneration || id !== accountId.value) return
    if (found?.id !== id) throw new Error('账号返回与当前目标不一致，请重试')
    account.value = found
    role.value = found.role
    if (tab.value === 'access') {
      try {
        const restriction = await adminApi.accountRankedRestriction(found.id)
        if (!current()) return
        if (restriction.accountId !== id) throw new Error('限制记录不属于当前账号')
        rankedRestriction.value = restriction
      } catch (error) {
        if (current()) restrictionError.value = error instanceof Error ? error.message : '排位禁赛读取失败'
      }
    } else if (tab.value === 'sessions' && canReadSessions.value) {
      try {
        const result = await adminApi.sessions(found.id)
        if (current() && canReadSessions.value) sessions.value = result
      } catch (error) {
        if (current()) sessionError.value = error instanceof Error ? error.message : '登录会话读取失败'
      }
    }
  } catch (error) {
    if (current()) {
      account.value = null
      readError.value = error instanceof Error ? error.message : '账号详情读取失败'
    }
  } finally { if (current()) loading.value = false }
}
function changeRankedRestriction(clear: boolean) {
  if (!canRestrictRanked.value || !account.value || !rankedRestriction.value || riskBusy.value) return
  const days = Number(restrictionDays.value)
  if (!clear && (!Number.isInteger(days) || days < 1 || days > 3650)) { restrictionError.value = '禁赛天数必须为1至3650的整数'; return }
  const comment = restrictionReason.value.trim()
  if (!comment || comment.length > 500) { restrictionError.value = '请填写1至500字的禁赛变更理由'; return }
  const frozen = Object.freeze({ accountId: account.value.id, username: account.value.username, days,
    reason: comment, expectedVersion: rankedRestriction.value.version,
    idempotencyKey: `ranked-restriction-${globalThis.crypto?.randomUUID?.() ?? `${Date.now().toString(16)}-${Math.random().toString(16).slice(2)}`}` })
  restrictionError.value = ''
  requestRiskAction({
    review: { id: frozen.accountId, reason: frozen.reason }, allowed: () => canRestrictRanked.value,
    inputs: () => [accountId.value, tab.value, account.value, rankedRestriction.value?.version, restrictionDays.value, restrictionReason.value, loading.value],
    title: clear ? '解除手工排位禁赛' : '设置排位禁赛', target: frozen.username, targetLabel: '账号',
    impact: clear ? '只解除账号管理设置的手工禁赛；完整性处置禁赛和其他排位限制仍独立生效。'
      : `从服务端确认成功起禁赛 ${frozen.days} 天（每天24小时）。只限制新排位，不影响登录、休闲和进行中的对局，不撤回收益。`,
    confirmLabel: clear ? '确认解除手工禁赛' : `确认禁赛 ${frozen.days} 天`, severity: clear ? 'warning' : 'danger',
    run: async () => {
      if (accountId.value !== frozen.accountId) throw new Error('账号已切换，请关闭后重新确认')
      const command = { reason: frozen.reason, expectedVersion: frozen.expectedVersion, idempotencyKey: frozen.idempotencyKey }
      if (clear) await adminApi.clearAccountRankedRestriction(frozen.accountId, command)
      else await adminApi.setAccountRankedRestriction(frozen.accountId, frozen.days, command)
      if (!riskAction.value || accountId.value !== frozen.accountId) return
      restrictionReason.value = ''; notice.value = '手工排位禁赛已更新并写入审计'; await load()
    },
  })
}
function savedAccess(message: string) {
  notice.value = message
  reason.value = ''
  void load()
}
function revokeSession(session: PlatformSession) {
  if (!account.value || !canReadSessions.value || loading.value || !sessions.value.includes(session) || !hasPermission('admin.sessions.revoke')) return
  const target = account.value
  requestRiskAction({
    review: { id: target.id + ' / ' + session.id }, allowed: () => canReadSessions.value && sessions.value.includes(session) && hasPermission('admin.sessions.revoke'),
    inputs: () => [accountId.value, tab.value, account.value, account.value?.permissionVersion, target.id, target.username, loading.value, sessions.value, session.id],
    title: '撤销登录会话', target: target.username, targetLabel: '账号', impact: '对应设备需要重新登录。', confirmLabel: '确认撤销', run: async () => { await adminApi.revokeSession(target.id, session.id); if (!riskAction.value || target !== account.value) return; sessions.value = sessions.value.filter(item => item.id !== session.id); notice.value = '会话已撤销并写入审计' } })
}
watch([tab, accountId, () => platformState.account?.id, () => platformState.token,
  () => platformState.account?.permissionVersion, () => platformState.account?.permissions?.join(), canRead], () => {
  const generation = ++loadGeneration
  riskAction.value = null
  account.value = null
  sessions.value = []
  rankedRestriction.value = null
  notice.value = readError.value = sessionError.value = reason.value = restrictionReason.value = ''
  restrictionDays.value = 7
  loading.value = true
  void nextTick(() => { if (generation === loadGeneration) void load() })
}, { immediate: true, flush: 'sync' })
onBeforeUnmount(() => { ++loadGeneration })
</script>
<template>
  <section class="account-detail">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :target-label="riskAction.targetLabel" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header><div><router-link to="/admin/users/accounts">← 返回账号列表</router-link><h2>{{ account?.username || '账号详情' }}</h2><code>{{ accountId }}</code></div><button :disabled="loading" @click="load">{{ loading ? '读取中…' : '刷新' }}</button></header>
    <nav v-horizontal-scroll-arrows="'账号详情分区'" aria-label="账号详情分区"><button v-for="item in tabs" :key="item.id" :aria-current="tab === item.id ? 'page' : undefined" @click="selectTab(item.id)">{{ item.label }}</button></nav>
    <p v-if="notice" class="notice" role="status">{{ notice }}</p>
    <p v-if="!canRead" role="alert" data-read-state="error">没有账号读取权限</p>
    <p v-else-if="readError" role="alert" data-read-state="error">{{ readError }} <button @click="load">重试</button></p>
    <p v-else-if="loading" role="status" data-read-state="loading">正在读取账号资料…</p>
    <TournamentReputationPanel v-if="account && account.id === accountId && tab === 'reputation' && hasPermission('admin.accounts.read')" mode="admin" :account-id="accountId" />
    <section v-if="account && tab === 'profile'" class="panel"><h3>基本资料</h3><dl><dt>用户名</dt><dd>{{ account.username }}</dd><dt>账号 ID</dt><dd><code>{{ account.id }}</code></dd><dt>建立时间</dt><dd>{{ new Date(account.createdAt).toLocaleString() }}</dd><dt>邮箱</dt><dd>{{ account.emailMasked || '未绑定' }}</dd></dl></section>
    <section v-else-if="account && tab === 'access'" class="panel">
      <h3>身份与状态 · {{ account.disabled ? '已禁用' : '正常' }}</h3>
      <AdminAccountAccess v-model:role="role" v-model:reason="reason" :account="account" :request="requestRiskAction" @saved="savedAccess"/>
      <p>有效权限 {{ account.permissions?.length ?? '未记录' }} 项 · 版本 {{ account.permissionVersion ?? '未记录' }}</p>
    </section>
    <section v-if="account && tab === 'access'" class="panel ranked-restriction" aria-labelledby="ranked-restriction-title">
      <h3 id="ranked-restriction-title">排位禁赛</h3>
      <p v-if="restrictionError" role="alert">{{ restrictionError }}</p>
      <template v-if="rankedRestriction">
        <p>手工禁赛：{{ manualRestrictionActive ? `至 ${new Date(rankedRestriction.restrictionUntil || '').toLocaleString()}` : '无生效中的手工禁赛' }}</p>
        <p v-if="rankedRestriction.effectiveRestrictionUntil">含完整性处置的禁赛截止：{{ new Date(rankedRestriction.effectiveRestrictionUntil).toLocaleString() }}</p>
        <p v-if="rankedRestriction.reason">最近设置理由：{{ rankedRestriction.reason }}</p>
        <label v-if="canRestrictRanked">禁赛天数<input v-model.number="restrictionDays" type="number" inputmode="numeric" min="1" max="3650" step="1" :disabled="!canRestrictRanked || riskBusy"/></label>
        <label v-if="canRestrictRanked">禁赛变更理由<input v-model="restrictionReason" maxlength="500" :disabled="!canRestrictRanked || riskBusy" placeholder="设置或解除禁赛均须填写理由"/></label>
        <div v-if="canRestrictRanked" class="actions"><button :disabled="!canRestrictRanked || riskBusy || loading" @click="changeRankedRestriction(false)">设置排位禁赛</button><button :disabled="!canRestrictRanked || !manualRestrictionActive || riskBusy || loading" @click="changeRankedRestriction(true)">解除手工禁赛</button></div>
        <p>不影响登录、休闲或正在进行的对局；不会撤回排位收益。到期自动恢复，本入口解除不影响其他处罚。</p>
      </template>
    </section>
    <section v-else-if="account && tab === 'sessions'" class="panel">
      <h3>登录会话</h3>
      <p v-if="!canReadSessions">没有登录会话读取权限</p>
      <p v-else-if="sessionError" role="alert" data-read-state="error">{{ sessionError }} <button @click="load">重试</button></p>
      <template v-else-if="!loading">
        <article v-for="session in sessions" :key="session.id">
          <span><b>{{ session.current ? '当前管理会话' : '其他设备' }}</b><code>{{ session.id }}</code></span>
          <span>{{ new Date(session.createdAt).toLocaleString() }}<small>到期 {{ new Date(session.expiresAt).toLocaleString() }}</small></span>
          <button v-if="hasPermission('admin.sessions.revoke')" @click="revokeSession(session)">撤销</button>
        </article>
        <p v-if="!sessions.length" class="empty">暂无有效会话</p>
      </template>
    </section>
    <AdminAuditPage v-else-if="account && account.id === accountId && tab === 'audit' && !loading" :key="accountId" :account-id="accountId"/>
  </section>
</template>
<style scoped>
.account-detail{display:grid;grid-template-columns:minmax(0,1fr);gap:14px;overflow-wrap:anywhere}.account-detail>*{min-width:0}.panel input{box-sizing:border-box;width:100%}.account-detail>header{display:flex;align-items:flex-start;justify-content:space-between;gap:16px}.account-detail h2{margin:8px 0}.account-detail a{color:#d9bc68;text-decoration:none}.account-detail button,.account-detail input,.account-detail select{min-height:40px;border:1px solid #4c5961;background:#080e13;color:#fff;padding:8px}.account-detail>nav{display:flex;gap:7px;overflow-x:auto}.account-detail>nav button{white-space:nowrap}.account-detail>nav button[aria-current="page"]{border-color:#c1a44e;background:#211b0e;color:#f0d579}.panel{display:grid;gap:14px;padding:20px;border:1px solid #35424a;background:#101821}.panel h3{margin:0}.panel dl{display:grid;grid-template-columns:130px minmax(0,1fr);gap:10px;margin:0}.panel dt{color:#849198}.panel dd{margin:0;overflow-wrap:anywhere}.panel label{display:grid;gap:6px}.panel article{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr) auto;align-items:center;gap:12px;padding:12px 0;border-top:1px solid #303c43}.panel article span{display:grid;gap:4px}.panel small,.panel p{color:#b6c7d1}.actions{display:flex;gap:8px}.danger{border-color:#84424b!important;background:#291116!important;color:#ef8994!important}.notice{padding:10px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584}
@media(max-width:650px){.account-detail>header{flex-direction:column}.account-detail>header>button{width:100%}.account-detail>nav{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));overflow:visible}.account-detail>nav button{min-width:0;white-space:normal}.panel dl{grid-template-columns:1fr}.panel article{grid-template-columns:1fr}.panel article button{width:100%}.actions{display:grid}}
</style>
