<script setup lang="ts">
import { computed, inject, nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { adminApi, adminSample, hasPermission, platformState, tournamentEligibilityApi,
  type AdminAccountFilters, type AdminAccountListPosition, type PlatformAccount } from '@/l12/platform'
import { directorScope, independentDirectorScope, permissionLabel } from './adminAccountPermissions'
import AdminAccountFilterBar from './AdminAccountFilterBar.vue'

// 赛事资质状态文案（用户 2026-11-27：批准后要能在账号列表直接看出是否已具备）。
function tournamentEligibilityLabel(account: PlatformAccount) {
  if (account.role === 'admin') return '管理员自带'
  switch (account.tournamentEligibilityStatus) {
    case 'approved': return '已具备'
    case 'pending': return '待审核'
    case 'rejected': return '已驳回'
    case 'none': return '未申请'
    default: return '未记录'
  }
}
import AdminAccountAccess from './AdminAccountAccess.vue'
import PagedCollection from './PagedCollection.vue'
import AdminDrawer from './AdminDrawer.vue'
import AdminListBar, { localTime } from './AdminListBar.vue'
const position = inject<{ saved?: AdminAccountListPosition }>('account-list-position', {})
const saved = position.saved
delete position.saved
const showExtra = ref(saved?.extra ?? false)
const grid = ref<HTMLElement>()
const deletedDialog = ref<HTMLDialogElement>()
watch(deletedDialog, el => { if (el && !el.open) el.showModal() }, { flush: 'post' })
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import { useAdminRiskAction, type AdminRiskAction } from './useAdminRiskAction'

type AccountPage = Awaited<ReturnType<typeof adminApi.accountsPage>>
const pageSize = 10
const activeResult = ref<AccountPage | null>(null)
const deletedResult = ref<AccountPage | null>(null)
const activePage = ref(saved?.page ?? 1)
const deletedPage = ref(1)
const partitionCounts = ref<{ activeCount: number; deletedCount: number } | null>(null)
const search = ref(saved?.search ?? '')
const filters = ref<AdminAccountFilters>(saved?.filters ?? {})
const permissionKeys = ref<string[]>([])
const notice = ref('')
const loading = ref(false)
const deletedLoading = ref(false)
const activeError = ref('')
const deletedError = ref('')
const showDeleted = ref(false)

const reasons = reactive<Record<string, string>>({})
const temporaryPassword = ref('')
const temporaryPasswordAccount = ref('')
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction()
const detailLinks = computed(() => [
  { key: 'profile', name: '基本资料' }, { key: 'access', name: '身份及排位限制' },
  { key: 'sessions', name: '登录会话', permission: 'admin.sessions.read' },
  { key: 'reputation', name: '赛事信誉' }, { key: 'audit', name: '审计记录', permission: 'admin.audit.read' },
].filter(link => !link.permission || hasPermission(link.permission)))
const activeAccounts = computed(() => activeResult.value?.items ?? [])
const account = ref<PlatformAccount>()
const index = computed(() => activeAccounts.value.findIndex(row => row.id === account.value?.id))
// All scope, authorization and concurrency checks use the server row, never the editable role.
const selected = computed(() => activeAccounts.value[index.value])
const scope = computed(() => selected.value && directorScope(selected.value))
const roleChanged = computed(() => !!account.value && account.value.role !== selected.value?.role)
const validVersion = computed(() => Number.isSafeInteger(selected.value?.permissionVersion) && (selected.value?.permissionVersion ?? 0) > 0)
const mayChangeDirector = computed(() => !adminSample.revision && hasPermission('admin.accounts.roles.write')
  && selected.value?.role === 'player' && selected.value.username !== 'Admin' && selected.value.id !== platformState.account?.id)
const mayChangeTournament = computed(() => !adminSample.revision && hasPermission('tournaments.manage') && selected.value?.role === 'player')
const dirty = computed(() => roleChanged.value || !!(account.value && reasons[account.value.id]))
function manage(next?: PlatformAccount) {
  if (account.value) delete reasons[account.value.id]
  account.value = next ? { ...next } : undefined
  if (next) notice.value = ''
}
const deletedAccounts = computed(() => deletedResult.value?.items ?? [])
const activeCount = computed(() => partitionCounts.value?.activeCount ?? null)
const deletedCount = computed(() => partitionCounts.value?.deletedCount ?? null)
let activeRequest = 0, deletedRequest = 0, actorGeneration = 0
let disposed = false, mounted = false
let searchTimer: ReturnType<typeof setTimeout> | null = null
let partitionOwner: () => boolean = () => false
function cancelSearchTimer() { if (searchTimer !== null) clearTimeout(searchTimer); searchTimer = null }
function actorOwner() {
  const generation = actorGeneration, id = platformState.account?.id, token = platformState.token
  return () => !disposed && !!id && !!token && generation === actorGeneration && id === platformState.account?.id && token === platformState.token
}
function invalidateActive() { manage(); ++activeRequest; activeResult.value = null; activeError.value = ''; loading.value = false }
function invalidateDeleted() { ++deletedRequest; deletedResult.value = null; deletedError.value = ''; deletedLoading.value = false }
function validatePage(next: AccountPage, deleted: boolean) {
  if (!Array.isArray(next.items) || next.pageSize !== pageSize || next.items.length > pageSize
    || ![next.page, next.total, next.activeCount, next.deletedCount].every(Number.isSafeInteger)
    || next.page < 1 || next.total < 0 || next.activeCount < 0 || next.deletedCount < 0
    || next.page > Math.max(1, Math.ceil(next.total / pageSize))
    || next.items.length !== Math.min(pageSize, Math.max(0, next.total - (next.page - 1) * pageSize))
    || next.items.some(item => !!item.deleted !== deleted)) throw new Error('账号分页响应无效，请刷新重试')
}
async function loadPage(deleted: boolean, nextPage: number) {
  if (disposed || !hasPermission('admin.accounts.read') || !platformState.account?.id || !platformState.token || (deleted && !showDeleted.value)) return
  const requestedPage = Math.max(1, Math.trunc(nextPage) || 1)
  if (deleted) { invalidateDeleted(); deletedPage.value = requestedPage; deletedLoading.value = true }
  else { invalidateActive(); activePage.value = requestedPage; loading.value = true }
  const request = deleted ? deletedRequest : activeRequest, ownsActor = actorOwner()
  const query = { page: requestedPage, pageSize, search: search.value.trim(), deleted, ...(!deleted && filters.value) }
  const isCurrent = () => ownsActor() && request === (deleted ? deletedRequest : activeRequest)
    && query.search === search.value.trim() && (!deleted || showDeleted.value)
  partitionOwner = isCurrent
  try {
    const next = await adminApi.accountsPage(query)
    if (!isCurrent()) return
    validatePage(next, deleted)
    if (deleted) { deletedResult.value = next; deletedPage.value = next.page }
    else {
      activeResult.value = next
      activePage.value = next.page
      permissionKeys.value = next.permissionKeys ?? []
    }
    if (partitionOwner === isCurrent || !partitionOwner()) {
      partitionCounts.value = { activeCount: next.activeCount, deletedCount: next.deletedCount }
      partitionOwner = isCurrent
    }
  } catch (cause) {
    if (!isCurrent()) return
    const message = cause instanceof Error ? cause.message : '账号列表读取失败'
    if (deleted) deletedError.value = message
    else activeError.value = message
  } finally { if (isCurrent()) { if (deleted) deletedLoading.value = false; else loading.value = false } }
}
function loadActive(page = activePage.value) { cancelSearchTimer(); return loadPage(false, page) }
function applyFilters(next: AdminAccountFilters) {
  filters.value = next
  notice.value = ''
  void loadActive(1)
}
function loadDeleted(page = deletedPage.value) { return loadPage(true, page) }
async function load() {
  const ownsActor = actorOwner()
  await loadActive()
  if (ownsActor() && showDeleted.value) await loadDeleted()
}
function requestScopedRiskAction(action: Omit<AdminRiskAction, 'run'> & { run: (isCurrent: () => boolean) => Promise<void> }) {
  const isCurrent = actorOwner()
  requestRiskAction({ ...action, run: async () => {
    if (!isCurrent()) return
    try { await action.run(isCurrent) } catch (cause) { if (isCurrent()) throw cause }
  } })
}
function requireReason(account: PlatformAccount) {
  const reason = reasons[account.id]?.trim()
  if (!reason) notice.value = '请先填写操作理由'
  return reason
}
function savedAccess(message: string) {
  notice.value = message
  void load()
}
function remember(id: string) {
  position.saved = { id, page: activePage.value, search: search.value, extra: showExtra.value, filters: { ...filters.value } }
}
function changeQualification(kind: 'director' | 'tournament') {
  const row = selected.value
  if (!row || !validVersion.value || riskBusy.value) return
  const { id, username, permissionVersion: version } = row
  if (version == null) return
  const director = kind === 'director'
  const grant = director ? !row.directorGranted : row.tournamentEligibilityStatus !== 'approved'
  const allowed = () => selected.value === row && !roleChanged.value && !row.deleted && row.permissionVersion === version
    && (director ? mayChangeDirector.value && (!grant || !row.disabled) : mayChangeTournament.value)
  if (!allowed()) return
  const reason = reasons[id]?.trim() || (!director && grant ? '管理员在账号页直接授予' : '')
  if (!reason || reason.length > 500) { notice.value = '请填写操作理由（1 至 500 字）'; return }
  const action = grant ? '授予' : '撤销'
  const name = director ? '完全导播' : '赛事资质'
  const impact = director
    ? grant ? '允许查看双方手牌。仅限' + independentDirectorScope + '不能导播本人对局，不授予裁判权限。'
      : '撤销独立授权，仍保留本人主办赛事的导播资格。赛事资质不变。'
    : grant ? '该账号可主办赛事，并导播本人主办的赛事。不会获得完全导播。'
      : '该账号将失去赛事资质。已主办赛事的导播资格和独立授权不变。'
  requestScopedRiskAction({
    title: action + name, target: username, targetLabel: '账号', impact, confirmLabel: '确认' + action,
    severity: 'danger', review: { id, reason }, allowed,
    inputs: () => [activeResult.value, row.id, row.username, row.role, row.permissionVersion, row.disabled,
      row.directorGranted, row.tournamentEligibilityStatus, account.value?.role, reasons[id], adminSample.revision],
    run: async isCurrent => {
      if (!isCurrent() || !allowed()) return
      try {
        if (director) {
          const result = await adminApi.setAccountDirector(id, grant, reason, version)
          if (result.id !== id || !!result.directorGranted !== grant || result.permissionVersion !== version + 1)
            throw new Error('导播变更结果与提交不一致，请核对账号和审计记录')
        } else {
          const result = grant ? await tournamentEligibilityApi.grant(id, reason, version)
            : await tournamentEligibilityApi.revoke(id, reason, version)
          if (result.accountId !== id || (result.status === 'approved') !== grant)
            throw new Error('资质变更结果与提交不一致，请核对账号和审计记录')
        }
      } catch (error) {
        // A conflict or a lost response must never leave a stale write button available.
        if (isCurrent() && selected.value === row) await loadActive()
        throw error
      }
      if (!isCurrent() || selected.value !== row) return
      // Both operations advance permissionVersion and may remove this row from the current filter.
      const request = activeRequest + 1
      await loadActive()
      if (!isCurrent() || activeRequest !== request) return
      const updated = activeAccounts.value.find(item => item.id === id)
      if (updated) manage(updated)
      notice.value = `已${action} ${username} 的${name}，操作已写入审计` +
        (!activeResult.value ? '。列表读取失败，请刷新核对' : !updated ? '。该账号已不在当前页' : '')
    },
  })
}
function revokeSessions(account: PlatformAccount) {
  requestScopedRiskAction({
    review: { id: account.id }, allowed: () => hasPermission('admin.sessions.revoke'),
    inputs: () => [activeResult.value, activePage.value, search.value, account.id, account.username, account.permissionVersion, account.role, account.disabled],
    title: '撤销全部会话', target: account.username, targetLabel: '账号', impact: '该账号所有设备需要重新登录，撤销不可恢复。', confirmLabel: '确认撤销', run: async isCurrent => { const result = await adminApi.revokeSessions(account.id); if (!isCurrent()) return; notice.value = `已撤销 ${result.revokedCount} 个会话` } })
}
function resetPassword(account: PlatformAccount) {
  const reason = requireReason(account); if (!reason) return
  requestScopedRiskAction({
    review: { id: account.id, reason }, allowed: () => hasPermission('admin.accounts.status.write'),
    inputs: () => [activeResult.value, activePage.value, search.value, account.id, account.username, account.permissionVersion, account.role, account.disabled, reasons[account.id]],
    title: '生成一次性临时密码', target: account.username, targetLabel: '账号', impact: '新密码只显示一次，同时撤销该账号全部会话。', confirmLabel: '生成并撤销会话', run: async isCurrent => { const result = await adminApi.resetAccountPassword(account.id, reason, account.permissionVersion); if (!isCurrent()) return; if (!result.temporaryPassword) throw new Error('服务端未返回临时密码，请检查命令记录'); temporaryPassword.value = result.temporaryPassword; temporaryPasswordAccount.value = account.username; reasons[account.id] = ''; await load() } })
}
function deleteAccount(account: PlatformAccount) {
  const reason = requireReason(account); if (!reason) return
  requestScopedRiskAction({
    review: { id: account.id, reason }, allowed: () => hasPermission('admin.accounts.status.write'),
    inputs: () => [activeResult.value, activePage.value, search.value, account.id, account.username, account.permissionVersion, account.role, account.disabled, reasons[account.id]],
    title: '删除账号与清理数据', target: account.username, targetLabel: '账号', impact: '账号将被逻辑删除，个人数据被清理，全部会话立即撤销。后台不提供恢复。', confirmLabel: '确认删除与清理', severity: 'danger', run: async isCurrent => { const result = await adminApi.deleteAccount(account.id, reason, account.permissionVersion); if (!isCurrent()) return; notice.value = `已清理 ${result.removedPrivateRecords} 条私有记录并撤销 ${result.revokedSessions} 个会话`; reasons[account.id] = ''; await load() } })
}
async function copyPassword() {
  const isCurrent = actorOwner()
  if (!isCurrent()) return
  try { await navigator.clipboard.writeText(temporaryPassword.value); if (isCurrent()) notice.value = '临时密码已复制' }
  catch { if (isCurrent()) notice.value = '复制失败，请手动选择' }
}
watch(search, () => {
  cancelSearchTimer(); invalidateActive(); invalidateDeleted(); activePage.value = 1; deletedPage.value = 1
  const isCurrent = actorOwner(), rawSearch = search.value
  searchTimer = setTimeout(() => {
    searchTimer = null
    if (!isCurrent() || rawSearch !== search.value) return
    void loadActive(1)
    if (showDeleted.value) void loadDeleted(1)
  }, 250)
}, { flush: 'sync' })
watch(showDeleted, open => {
  deletedPage.value = 1
  if (open) void loadDeleted(1)
  else invalidateDeleted()
}, { flush: 'sync' })
function retireActor() {
  ++actorGeneration; cancelSearchTimer(); invalidateActive(); invalidateDeleted()
  activePage.value = 1; deletedPage.value = 1; partitionCounts.value = null; showDeleted.value = false
  filters.value = {}; permissionKeys.value = []
  notice.value = ''; temporaryPassword.value = ''; temporaryPasswordAccount.value = ''
  Object.keys(reasons).forEach(key => delete reasons[key]); riskAction.value = null; riskError.value = ''
}
watch([() => adminSample.revision, () => platformState.account?.id, () => platformState.token, () => platformState.account?.role, () => platformState.account?.permissionVersion, () => platformState.account?.permissions?.join()], () => {
  retireActor()
  const isCurrent = actorOwner()
  void nextTick(() => { if (mounted && isCurrent()) void load() })
}, { flush: 'sync' })
onMounted(async () => {
  mounted = true
  const current = actorOwner()
  await load()
  if (!saved || !current()) return
  await nextTick()
  if (!current()) return
  const buttons = grid.value?.querySelectorAll<HTMLButtonElement>('.account-row button')
  const i = activeAccounts.value.findIndex(row => row.id === saved.id)
  buttons?.[i]?.focus()
})
onBeforeUnmount(() => { disposed = true; retireActor() })
</script>

<template>
  <section ref="grid" class="accounts-page panel admin-list" :class="{ compact: !showExtra }">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :target-label="riskAction.targetLabel" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <AdminRiskActionDialog v-if="temporaryPassword" title="一次性临时密码已生成" :target="temporaryPasswordAccount" target-label="账号" impact="该密码只显示这一次，请通过受控渠道交付。" confirm-label="我已安全保存" severity="warning" :allow-cancel="false" :busy="false" @confirm="temporaryPassword = ''"><div class="secret"><code>{{ temporaryPassword }}</code><button @click="copyPassword">复制</button></div></AdminRiskActionDialog>
    <header><div><h2>账号、权限与会话</h2><p>账号变更立即执行并完整审计。根 Admin 与操作者自身受保护。</p></div><div class="toolbar"><input v-model="search" type="search" maxlength="200" placeholder="搜索用户名 / ID / 邮箱"><button @click="showDeleted = true">已删除 {{ deletedCount ?? '—' }}</button><button :disabled="loading" @click="load">刷新</button></div></header>
    <AdminAccountFilterBar :filters="filters" :permission-keys="permissionKeys" @apply="applyFilters"/>
    <AdminListBar v-model="showExtra" optional="资质和权限数" :total="activeResult?.total" :page="activePage" :count="activeAccounts.length">
      <button v-if="search.trim()" type="button" @click="search = ''">搜索 · {{ search.trim() }} ×</button>
    </AdminListBar>
    <p v-if="notice && !account" class="notice" role="status">{{ notice }}</p>
    <p v-if="activeError" class="notice" role="alert">{{ activeError }} <button type="button" @click="loadActive()">重试</button></p>
    <p v-else-if="loading" role="status" data-read-state="loading">正在读取账号列表…</p>
    <div v-if="activeAccounts.length" class="admin-grid headings"><span>账号 / 编号</span><span>状态</span><span>长期身份</span><span>导播资格</span><span v-if="showExtra">赛事资质</span><span v-if="showExtra" class="numeric">权限（项）</span><span>操作</span></div>
    <PagedCollection :items="activeAccounts" :page-size="pageSize" :server-page="activePage" :server-total="activeResult?.total ?? 0" :busy="loading" @page="loadActive" v-slot="{ items }">
      <article v-for="account in items" :key="account.id" class="account-row admin-grid">
        <span><bdi>{{ account.username }}</bdi><code>{{ account.id }}</code></span>
        <span>{{ account.disabled ? '已禁用' : '正常' }}<template v-if="account.mustChangeUsername"> · 待修改用户名</template></span>
        <span>{{ account.role === 'admin' ? '管理员' : '玩家' }}</span>
        <span class="director-status"><span><span class="qualification">导播 · </span>{{ directorScope(account).name }}</span><small v-if="directorScope(account).source">{{ directorScope(account).source }}</small></span>
        <span v-if="showExtra" class="tournament-status"><span class="qualification">赛事资质 · </span>{{ tournamentEligibilityLabel(account) }}</span>
        <span v-if="showExtra" class="numeric"><span class="qualification">权限</span>{{ account.permissions?.length ?? '未记录' }} 项</span>
        <button type="button" :aria-label="'查看 ' + account.username + ' ' + account.id" @click="manage(account)">查看</button>
      </article>
    </PagedCollection>
    <AdminDrawer v-if="account && selected && scope" title="账号管理" :index="index" :count="activeAccounts.length" :dirty="dirty" :busy="riskBusy"
      @step="manage(activeAccounts[$event])" @close="manage()">
      <div class="management">
        <div>
          <h3><bdi>{{ account.username }}</bdi> · {{ account.disabled ? '已禁用' : '正常' }}</h3>
          <code>{{ account.id }}</code>
          <p v-if="selected.disabled" class="notice">账号已禁用，以下权限暂停生效。</p>
          <div class="qualifications">
            <div><span>赛事资质</span><strong>{{ tournamentEligibilityLabel(selected) }}</strong></div>
            <div><span>导播资格</span><strong>{{ scope.name }}</strong><small v-if="scope.source">{{ scope.source }}</small></div>
          </div>
          <p>{{ scope.detail }}</p>
          <p v-if="scope.source">导播可看双方手牌，不能导播本人对局，不额外授予裁判权限。</p>
          <details class="permissions">
            <summary>身份权限 {{ selected.permissions?.length ?? '未记录' }} 项 · 版本 {{ selected.permissionVersion ?? '未记录' }}</summary>
            <ul v-if="selected.permissions?.length">
              <li v-for="key in selected.permissions" :key="key">{{ permissionLabel(key) }}<small>{{ key }}</small></li>
            </ul>
            <p v-else>暂无身份权限记录。</p>
          </details>
        </div>
        <nav aria-label="账号资料分区">
          <router-link v-for="part in detailLinks" :key="part.key"
            :to="{ path: '/admin/users/accounts/' + encodeURIComponent(account.id), query: { tab: part.key } }"
            @click="remember(account.id)">{{ part.name }} ›</router-link>
        </nav>
        <p v-if="notice" class="notice" role="status">{{ notice }}</p>
        <AdminAccountAccess :key="account.id" v-model:role="account.role" v-model:reason="reasons[account.id]"
          :account="selected" :request="requestRiskAction" in-drawer @saved="savedAccess">
          <template #qualifications>
            <span v-if="!validVersion && (mayChangeTournament || mayChangeDirector)" role="alert">缺少权限版本，请刷新后再操作。</span>
            <button v-if="mayChangeTournament" type="button" :disabled="roleChanged || riskBusy || !validVersion"
              @click="changeQualification('tournament')">{{ selected.tournamentEligibilityStatus === 'approved' ? '撤销' : '授予' }}赛事资质</button>
            <button v-if="mayChangeDirector" type="button" class="director-action"
              :disabled="roleChanged || riskBusy || !validVersion || (selected.disabled && !selected.directorGranted)"
              @click="changeQualification('director')">{{ selected.directorGranted ? '撤销' : '授予' }}完全导播</button>
            <span v-if="mayChangeDirector && selected.disabled && !selected.directorGranted">已禁用账号不能授予完全导播。</span>
          </template>
          <template #default>
            <button v-if="hasPermission('admin.sessions.revoke')" :disabled="roleChanged" @click="revokeSessions(account)">撤销全部会话</button>
            <button v-if="hasPermission('admin.accounts.status.write')" :disabled="roleChanged || account.username === 'Admin' || account.id === platformState.account?.id" @click="resetPassword(account)">重置密码</button>
            <button v-if="hasPermission('admin.accounts.status.write')" class="danger" :disabled="roleChanged || account.username === 'Admin' || account.id === platformState.account?.id" @click="deleteAccount(account)">删除与清理</button>
          </template>
        </AdminAccountAccess>
      </div>
    </AdminDrawer>
    <p v-if="activeResult && !activeAccounts.length && !loading" class="empty">没有符合条件的有效账号。</p>
    <Teleport to="body">
      <dialog v-if="showDeleted" ref="deletedDialog" class="deleted-dialog ui-state-scope" aria-label="已删除账号"
        @cancel.prevent="showDeleted = false" @click.self="showDeleted = false">
        <section>
          <header><h2>已删除账号</h2><button autofocus @click="showDeleted = false">关闭</button></header>
          <p v-if="search.trim()">搜索 · {{ search.trim() }}</p>
          <p v-if="deletedError" class="notice" role="alert">{{ deletedError }} <button @click="loadDeleted()">重试</button></p>
          <p v-else-if="deletedLoading" role="status">正在读取已删除账号…</p>
          <PagedCollection :items="deletedAccounts" :page-size="pageSize" :server-page="deletedPage" :server-total="deletedResult?.total ?? 0" :busy="deletedLoading" label="已删除账号" @page="loadDeleted" v-slot="{ items }"><article v-for="account in items" :key="account.id"><b>{{ account.username }}</b><code>{{ account.id }}</code><span>{{ account.deletedAt ? localTime(account.deletedAt) : '未记录删除时间' }}</span></article></PagedCollection><p v-if="deletedResult && !deletedAccounts.length && !deletedLoading">没有符合条件的记录。</p>
        </section>
      </dialog>
    </Teleport>
  </section>
</template>

<style scoped>
.panel{padding:20px;border:1px solid #35424a;background:#0e161d}.panel>header,.toolbar{display:flex;align-items:center;justify-content:space-between;gap:10px}.panel h2{margin:0 0 6px}.panel p,.panel small{color:#b3c1c9;margin:4px 0}.panel button,.panel input,.panel select{min-height:38px;padding:7px 10px;border:1px solid #4b5961;background:#080e13;color:#fff}.accounts-page{--cols:2fr 1fr .85fr 1.25fr 1.1fr .85fr 66px}.accounts-page.compact{--cols:2fr 1fr 1fr 1.3fr 80px}.account-row>span{display:grid;gap:1px}.account-row code{color:#b3c1c9;overflow-wrap:anywhere}.account-row label{display:grid;gap:5px;color:#87949a}.danger{border-color:#84424b!important;color:#ef8994!important}.notice{padding:10px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584!important}.secret{display:grid;gap:10px}.secret code{user-select:all;color:#ffe09a;font-size:18px;overflow-wrap:anywhere}.deleted-dialog::backdrop{background:#02060bbe}.deleted-dialog{box-sizing:border-box;position:fixed;inset:0 0 0 auto;margin:0;width:min(520px,100%);max-width:100%;height:100dvh;max-height:100dvh;overflow:auto;padding:0;border:0;border-left:1px solid #65737a;background:#101a23;color:#f0f4f7;overflow-wrap:anywhere}
.deleted-dialog>section{padding:16px;min-height:100%;box-sizing:border-box}
.deleted-dialog header{display:flex;justify-content:space-between;align-items:center;gap:8px}
.deleted-dialog header h2{font-size:18px}
.deleted-dialog button{color:#f2d188;border:1px solid #546579;background:#101821;padding:9px}
.management{display:grid;gap:16px;min-width:0;padding:14px 0}
.qualifications{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;margin:12px 0 8px}
.qualifications>div{display:grid;gap:4px;align-content:start;padding:10px;border:1px solid #395062;background:#152431}
.qualifications span,.qualifications small,.permissions small{color:#b6cad8;font-size:14px}
.qualifications strong,.management .director-action,.permissions summary{color:#f0d18a}
.management .director-action{background:#302818;border-color:#a88b54}
.management button{cursor:pointer;font:inherit;min-width:0}
.permissions summary{cursor:pointer;line-height:1.5;padding:8px 0}
.permissions ul{padding:0;list-style:none;margin:0;display:grid;gap:8px}
.permissions li{border-bottom:1px solid #374d60;padding:4px 0}
.permissions small{display:block;overflow-wrap:anywhere}
.management h3{margin:0 0 6px}.management nav{display:flex;flex-wrap:wrap;gap:8px}
.management nav a{color:#f1d28c;text-decoration:none;background:#182737;border:1px solid #374d60;padding:8px 10px}
.management nav a:hover{text-decoration:underline}.management button:disabled{opacity:.55}
.deleted-dialog article{display:grid;grid-template-columns:1fr 1fr;gap:12px;padding:12px 0;border-top:1px solid #35424a}.empty{padding:18px;text-align:center}
@media(max-width:900px){.panel>header{align-items:stretch;flex-direction:column}.toolbar{align-items:stretch;flex-wrap:wrap}.account-row{grid-template-columns:1fr}.deleted-dialog article{grid-template-columns:1fr}}@media(max-width:560px){.toolbar{display:grid}.toolbar>*{width:100%;box-sizing:border-box}}
.accounts-page,.account-row,.account-row>*,.toolbar{min-width:0;max-width:100%}.accounts-page{box-sizing:border-box}.account-row{overflow-wrap:anywhere}.account-row button,.account-row input,.account-row select,.toolbar>*{min-width:0;max-width:100%;white-space:normal}
@media(max-width:560px){.toolbar{grid-template-columns:minmax(0,1fr) auto}.toolbar input{grid-column:1/-1}.management{gap:10px}}
@media(min-width:901px){.toolbar{flex-shrink:0}.toolbar button{white-space:nowrap}}
@container (min-width:761px){.qualification{display:none}}
</style>
