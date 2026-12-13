<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, shallowRef, triggerRef, watch } from 'vue'
import { adminApi, hasPermission, platformState, type UsernameChangeRequest } from '@/l12/platform'
import AdminDrawer from './AdminDrawer.vue'
import { localTime } from './AdminListBar.vue'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import { useAdminRiskAction } from './useAdminRiskAction'

const states = { pending: '待审核', approved: '已通过', rejected: '已驳回' }
const requests = shallowRef<UsernameChangeRequest[]>([])
const filter = ref('pending')
const busy = ref(false)
const loadError = ref('')
const sampledAt = ref(0)
const notice = ref('')
const note = ref('')
const validation = ref('')
const list = ref<HTMLElement>()
const refresh = ref<HTMLButtonElement>()
const editor = ref<HTMLTextAreaElement>()
const page = ref(1)
const pageSize = 10
const pages = computed(() => Math.max(1, Math.ceil(requests.value.length / pageSize)))
const rows = computed(() => requests.value.slice((page.value - 1) * pageSize, page.value * pageSize))
const index = ref(-1)
const selected = computed(() => rows.value[index.value])
const canRead = computed(() => hasPermission('admin.accounts.read'))
const canReview = computed(() => canRead.value && hasPermission('admin.accounts.status.write'))
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction()
let read = 0

function elapsed(item: UsernameChangeRequest) {
  const start = Date.parse(item.createdAt)
  const end = item.status === 'pending' ? sampledAt.value : Date.parse(item.reviewedAt || '')
  if (!Number.isFinite(start) || !Number.isFinite(end) || end < start || end > Date.now()) return '不可判定'
  const minutes = Math.floor((end - start) / 60000)
  if (minutes < 1) return '不足 1 分钟'
  if (minutes < 60) return minutes + ' 分钟'
  const hours = Math.floor(minutes / 60)
  if (hours < 24) return hours + ' 小时' + (minutes % 60 ? ' ' + (minutes % 60) + ' 分' : '')
  return Math.floor(hours / 24) + ' 天' + (hours % 24 ? ' ' + (hours % 24) + ' 小时' : '')
}
function select(i = -1) {
  index.value = i
  note.value = ''
  validation.value = ''
}
async function load() {
  const ticket = ++read
  select()
  page.value = 1
  loadError.value = notice.value = ''
  requests.value = []
  sampledAt.value = 0
  busy.value = canRead.value
  if (!canRead.value) return
  try {
    const next = await adminApi.usernameChangeRequests(filter.value)
    if (ticket !== read) return
    sampledAt.value = Date.now()
    requests.value = next
  } catch (error) {
    if (ticket === read) loadError.value = error instanceof Error ? error.message : '请重试'
  } finally { if (ticket === read) busy.value = false }
}
function review(request: UsernameChangeRequest, approve: boolean) {
  if (!canReview.value || request !== selected.value || request.status !== 'pending') return
  const reason = note.value.trim()
  if (!approve && !reason) {
    validation.value = '驳回时请填写处理说明'
    editor.value?.focus()
    return
  }
  validation.value = ''
  const ticket = read
  const action = approve ? '通过' : '驳回'
  const current = () => ticket === read && selected.value === request && canReview.value && request.status === 'pending'
  requestRiskAction({
    review: { id: request.accountId + ' / ' + request.id, reason }, allowed: current,
    inputs: () => [requests.value, request.id, request.accountId, request.currentUsername, request.requestedUsername, note.value, filter.value],
    title: action + '改名申请', target: request.currentUsername + ' → ' + request.requestedUsername, targetLabel: '用户名',
    impact: approve ? '通过后用户名立即变更，服务端会复查名称占用并写入审计。' : '驳回后本次申请结束，处理说明会留在审核记录中。',
    confirmLabel: '确认' + action, severity: approve ? 'warning' : 'danger',
    run: async () => {
      const updated = await adminApi.reviewUsernameChangeRequest(request.id, approve, reason)
      if (!current() || !riskAction.value) return
      if (updated.id !== request.id || updated.accountId !== request.accountId || updated.status !== (approve ? 'approved' : 'rejected'))
        throw new Error('审核返回与目标不一致，请刷新核对')
      const position = index.value
      const offset = (page.value - 1) * pageSize + position
      select()
      requests.value.splice(offset, 1)
      if (!filter.value || filter.value === updated.status) {
        // The server sorts pending requests first, then newest creation time.
        const created = Date.parse(updated.createdAt)
        const at = requests.value.findIndex(item => item.status !== 'pending' && Date.parse(item.createdAt) <= created)
        requests.value.splice(at < 0 ? requests.value.length : at, 0, updated)
      }
      triggerRef(requests)
      page.value = Math.min(page.value, pages.value)
      notice.value = '已' + action + ' · ' + request.currentUsername + ' → ' + request.requestedUsername + ' · ' + request.id
      requestAnimationFrame(() => {
        if (ticket !== read || selected.value) return
        const buttons = list.value?.querySelectorAll<HTMLButtonElement>('.rename-row')
        const target = buttons?.[Math.min(position, buttons.length - 1)] ?? refresh.value
        target?.focus()
      })
    },
  })
}
watch([filter, () => platformState.account?.id, () => platformState.token, () => platformState.account?.permissionVersion,
  () => platformState.account?.permissions?.join(), canRead], () => {
  ++read
  busy.value = canRead.value
  select()
  requests.value = []
  notice.value = ''
  loadError.value = ''
  riskAction.value = null
  const ticket = read
  void nextTick(() => { if (ticket === read) void load() })
}, { immediate: true, flush: 'sync' })
onBeforeUnmount(() => { ++read })
</script>

<template>
  <section ref="list" class="username-request-admin admin-list">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :target-label="riskAction.targetLabel" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header>
      <div><h2>改名审核</h2><p>等待时长截至本次读取或实际处理时间。通过后立即改名。</p></div>
      <div class="controls">
        <select v-model="filter" aria-label="审核状态" :disabled="riskBusy">
          <option v-for="(name, key) in states" :key="key" :value="key">{{ name }}</option><option value="">全部</option>
        </select>
        <button ref="refresh" :disabled="busy || riskBusy || !canRead" @click="load">刷新</button>
      </div>
    </header>
    <p v-if="!canRead" role="alert" data-read-state="error">没有改名申请读取权限</p>
    <p v-else-if="busy" role="status" data-read-state="loading">正在读取改名申请…</p>
    <p v-else-if="loadError" role="alert" data-read-state="error">改名申请读取失败 · {{ loadError }} <button type="button" @click="load">重试</button></p>
    <template v-else>
      <p v-if="notice" role="status" class="result">{{ notice }}</p>
      <div v-if="requests.length" class="paging">
        <span role="status">匹配 {{ requests.length }} 条 · 第 {{ page }} / {{ pages }} 页</span>
        <small>读取于 {{ localTime(new Date(sampledAt).toISOString()) }}（本地）</small>
        <div v-if="pages > 1" class="controls">
          <button :disabled="page <= 1" @click="page--">上一页</button>
          <button :disabled="page >= pages" @click="page++">下一页</button>
        </div>
      </div>
      <div v-if="rows.length" class="admin-grid headings">
        <span>原名 / 账号编号</span><span>申请名称</span><span>等待时长</span><span>审核状态</span><span>操作</span>
      </div>
      <button v-for="(item,i) in rows" :key="item.id" class="rename-row admin-grid" @click="select(i)">
        <span><small class="label">原名</small><bdi>{{ item.currentUsername }}</bdi><code>{{ item.accountId }}</code></span>
        <span><small class="label">申请名称</small><bdi>{{ item.requestedUsername }}</bdi></span>
        <span><small class="label">等待时长</small>{{ elapsed(item) }}</span>
        <span :data-status="item.status">{{ states[item.status] || '状态未知' }}</span>
        <span class="open">{{ item.status === 'pending' && canReview ? '审核' : '查看' }} ›</span>
      </button>
      <p v-if="!rows.length" class="empty">暂无符合当前筛选条件的改名申请。</p>
    </template>
    <AdminDrawer v-if="selected" title="改名申请" :index="index" :count="rows.length" :busy="riskBusy" :dirty="!!note.trim()" @step="select" @close="select()">
      <div class="review">
        <div class="comparison">
          <div>原名<bdi>{{ selected.currentUsername }}</bdi></div>
          <div>申请名称<bdi>{{ selected.requestedUsername }}</bdi></div>
        </div>
        <dl>
          <dt>账号编号</dt><dd>{{ selected.accountId }}</dd>
          <dt>申请编号</dt><dd>{{ selected.id }}</dd>
          <dt>审核状态</dt><dd>{{ states[selected.status] || '状态未知' }}</dd>
          <dt>提交时间</dt><dd>{{ localTime(selected.createdAt) }}（本地）</dd>
          <dt>等待时长</dt><dd>{{ elapsed(selected) }}</dd>
          <dt>申请理由</dt><dd>{{ selected.reason || '未填写' }}</dd>
          <template v-if="selected.status !== 'pending'">
            <dt>审核人</dt><dd>{{ selected.reviewedByUsername || '未记录' }}</dd>
            <dt>处理时间</dt><dd>{{ localTime(selected.reviewedAt) }}（本地）</dd>
            <dt>处理说明</dt><dd>{{ selected.reviewNote || '未填写' }}</dd>
          </template>
        </dl>
        <template v-if="selected.status === 'pending' && canReview">
          <label>处理说明（驳回必填）<textarea ref="editor" v-model="note" rows="4" maxlength="400" @input="validation = ''"/></label>
          <span v-if="validation" role="alert">{{ validation }}</span>
          <div class="controls"><button class="reject" @click="review(selected,false)">驳回</button><button class="approve" @click="review(selected,true)">通过并改名</button></div>
        </template>
        <p v-else-if="selected.status === 'pending'">当前账号仅可查看。</p>
      </div>
    </AdminDrawer>
  </section>
</template>

<style scoped>
.username-request-admin{--cols:minmax(0,1.3fr) minmax(0,1.1fr) 130px 84px 64px;padding:18px;border:1px solid #35424a;background:#0e161d;overflow-wrap:anywhere}
header,.paging,.controls{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
.controls{justify-content:flex-end}
.paging{margin:14px 0 8px;font-size:14px;color:#bed0dd}
.controls>*:is(button,select),textarea{font:inherit;border:1px solid #4c5961;background:#0d151d;color:#ecf2f8;padding:8px 14px;min-height:38px}
.controls>button:disabled{opacity:.5}
.rename-row{min-height:52px}
.rename-row code,.label{display:block;margin-top:2px}
.open,[data-status=pending]{color:#efcd83}
[data-status=approved],.result,.controls>.approve{color:#a0e4c1}
[data-status=rejected],.review [role=alert],.controls>.reject{color:#ffb2a6}
.review{display:grid;gap:16px;padding-top:16px}
.comparison{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;color:#b9cbd4}
.comparison>div{padding:12px;background:#1b2834}
.comparison bdi{display:block;font-weight:600;font-size:18px;color:#f1f4f6}
dl{display:grid;grid-template-columns:5em minmax(0,1fr);gap:12px;margin:0}
dt{color:#b9cbd4}dd{margin:0;white-space:pre-wrap}
textarea{display:block;box-sizing:border-box;width:100%;margin-top:8px;resize:vertical}
@container (min-width:761px){.label{display:none}}
@container (max-width:760px){.rename-row.admin-grid{grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}.open{grid-column:2;text-align:right}}
</style>
