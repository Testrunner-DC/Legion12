<script setup lang="ts">
import { locationQuery } from './feedbackScene'
import { computed, nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { adminApi, hasPermission, platformState, type BugReport } from '@/l12/platform'
import PagedCollection from './PagedCollection.vue'
import AdminDrawer from './AdminDrawer.vue'
import { localTime } from './AdminListBar.vue'

type ClosureDisposition = NonNullable<BugReport['closureDisposition']>
type BugPage = Awaited<ReturnType<typeof adminApi.bugsPage>>
const editKeys = ['status', 'priority', 'assignee', 'adminNotes', 'fixCommit', 'regressionTest', 'deployedVersion', 'duplicateOf'] as const
type EditFields = Pick<BugReport, typeof editKeys[number]>
type Draft = { edits: Partial<EditFields>; baseFields: EditFields; baseVersion: number; comment: string; closing: boolean; disposition: ClosureDisposition | '' }

const route = useRoute()
const bugs = ref<BugReport[]>([])
const result = ref<BugPage | null>(null)
const page = ref(1)
const pageSize = 10
const router = useRouter()
const stageFromRoute = () => {
  const value = route.query?.status
  return typeof value === 'string' && ['unfinished','new','decision','implementation','retest','deploy','closed'].includes(value) ? value : ''
}
const status = ref(stageFromRoute())
function changeStage(value: string) {
  if (stageFromRoute() === value) return load(1)
  return router.replace({ query: { ...route.query, status: value || undefined } })
}
const priority = ref('')
const search = ref(typeof route.params.bugId === 'string' ? route.params.bugId : '')
const comments = reactive<Record<string, string>>({})
const closing = reactive<Record<string, boolean>>({})
const closureDrafts = reactive<Record<string, ClosureDisposition | ''>>({})
const notice = ref('')
const loading = ref(false)
const loadError = ref('')
const saving = reactive<Record<string, boolean>>({})
const selectedId = ref('')
const selected = computed(() => bugs.value.find(item => item.id === selectedId.value))
const historyItem = ref<BugReport>()
const stageLabel: Record<string, string> = { new: '待分诊', decision: '待裁定', implementation: '实施中', retest: '待复测', deploy: '待部署', closed: '已关闭', resolved: '已解决' }
const priorityLabel: Record<string, string> = { low: '低', normal: '普通', high: '高', critical: '紧急' }
function rowHint(item: BugReport) {
  if (draftConflict(item)) return '版本冲突'
  const original = latestRows.get(item.id)
  if (original && (editKeys.some(key => item[key] !== original[key]) || comments[item.id] || closing[item.id])) return '未保存'
  if (['closed', 'resolved'].includes(item.status)) return closureLabel(item)
  if (item.status === 'deploy' && !item.deployedVersion) return '缺上线版本'
  if (['retest', 'deploy'].includes(item.status) && !item.regressionTest) return '缺复测记录'
  if (item.status === 'retest' && !item.fixCommit) return '缺修复提交'
  return '—'
}
function closeDetail() { selectedId.value = ''; closeHistory() }
function selectBug(item: BugReport) {
  if (!currentRow(item) || !hasPermission('admin.bugs.read')) return
  const keepHistory = !!historyItem.value
  closeHistory()
  selectedId.value = item.id
  notice.value = ''
  if (keepHistory) void loadHistory(item)
}
const history = ref<BugReport['history']>()
const detailError = ref('')
let historySequence = 0
// Cache only unsaved editor fields, not full reports/history or a second list.
// Bases and latestRows hold the current page's authoritative read only.
const drafts = new Map<string, Draft>()
const bases = new Map<string, { fields: EditFields; version: number }>()
const latestRows = new Map<string, BugReport>()
let requestSequence = 0, actorGeneration = 0, mounted = false, disposed = false
const mutationSequences = new Map<string, number>()

function fields(item: BugReport): EditFields {
  return Object.fromEntries(editKeys.map(key => [key, item[key]])) as EditFields
}
function actorOwner() {
  const generation = actorGeneration, id = platformState.account?.id, token = platformState.token
  return () => !disposed && !!id && !!token && generation === actorGeneration
    && id === platformState.account?.id && token === platformState.token
}
function captureDrafts() {
  for (const item of bugs.value) {
    const base = bases.get(item.id); if (!base) continue
    const edits = Object.fromEntries(editKeys.filter(key => item[key] !== base.fields[key]).map(key => [key, item[key]])) as Partial<EditFields>
    const draft: Draft = { edits, baseFields: { ...base.fields }, baseVersion: base.version,
      comment: comments[item.id] ?? '', closing: !!closing[item.id], disposition: closureDrafts[item.id] ?? '' }
    if (Object.keys(edits).length || draft.comment || draft.closing || draft.disposition) drafts.set(item.id, draft)
    else drafts.delete(item.id)
  }
}
function installRow(row: BugReport, version: number) {
  const draft = drafts.get(row.id), comparison = fields(row)
  if (draft) for (const key of editKeys) if (Object.hasOwn(draft.edits, key)) Object.assign(comparison, { [key]: draft.baseFields[key] })
  bases.set(row.id, { fields: comparison, version: draft?.baseVersion ?? version })
  latestRows.set(row.id, row)
  comments[row.id] = draft?.comment ?? ''; closing[row.id] = draft?.closing ?? false; closureDrafts[row.id] = draft?.disposition ?? ''
  return { ...row, ...draft?.edits }
}
function invalidateRead() {
  ++requestSequence; result.value = null; bugs.value = []; bases.clear(); latestRows.clear(); loadError.value = ''; loading.value = false
  closeDetail()
}
function currentRow(item: BugReport) { return actorOwner()() && bugs.value.includes(item) && bases.has(item.id) }
function draftConflict(item: BugReport) { return result.value && bases.get(item.id)?.version !== result.value.platformVersion }
function discardDraft(item: BugReport) {
  if (!currentRow(item) || saving[item.id] || !result.value) return
  const latest = latestRows.get(item.id); if (!latest) return
  closeHistory(); captureDrafts(); drafts.delete(item.id)
  bugs.value = bugs.value.map(row => row.id === item.id ? installRow(latest, result.value!.platformVersion) : row)
}

const dispositionLabels: Record<ClosureDisposition, string> = {
  fixed_verified: '修复已复测',
  data_corrected_verified: '数据修正已核验',
  duplicate: '重复反馈',
  rejected: '不成立或证据不足',
}
const actionLabel = (action: string) => ({
  created: '建立反馈', status: '状态变更', priority: '优先级变更', assignee: '负责人变更',
  notes: '处理摘要变更', comment: '追加处理记录', 'fix-commit': '关联修复提交',
  'regression-test': '关联回归测试', 'deployed-version': '记录部署版本',
  'verified-by': '记录验证人', 'verified-at': '记录验证时间', 'duplicate-of': '关联重复问题',
  'data-correction-proof': '已核验的数据修正证据（本地摘要为操作人绑定）',
  'closure-disposition': '记录关闭类型',
} as Record<string, string>)[action] || action
const displayHistoryValue = (value?: string) => value && (dispositionLabels[value as ClosureDisposition] || value)
const closureLabel = (item: BugReport) => item.status !== 'closed' && item.status !== 'resolved'
  ? '处理中'
  : item.closureDisposition ? dispositionLabels[item.closureDisposition] : '历史关闭'
function closeHistory() {
  ++historySequence
  historyItem.value = undefined
  history.value = undefined
  detailError.value = ''
}
async function loadHistory(item: BugReport) {
  if (!currentRow(item) || !hasPermission('admin.bugs.read')) return
  closeHistory()
  historyItem.value = item
  const sequence = historySequence
  const current = () => sequence === historySequence && currentRow(item) && hasPermission('admin.bugs.read')
  try {
    const detail = await adminApi.bugDetail(item.id)
    if (!current()) return
    if (detail.id !== item.id || !Array.isArray(detail.history)) throw new Error('处理记录回执无效，请重试')
    history.value = detail.history
  } catch (cause) {
    if (current()) detailError.value = cause instanceof Error ? cause.message : '处理记录读取失败'
  }
}
watch(() => hasPermission('admin.bugs.read'), closeDetail, { flush: 'sync' })

async function load(nextPage = page.value) {
  if (!actorOwner()()) return
  captureDrafts(); invalidateRead()
  page.value = Math.max(1, Math.trunc(nextPage) || 1)
  const request = requestSequence, ownsActor = actorOwner()
  const query = { page: page.value, pageSize, status: status.value, priority: priority.value, search: search.value.trim(), includeDetails: false }
  const isCurrent = () => ownsActor() && request === requestSequence
  loading.value = true
  try {
    const next = await adminApi.bugsPage(query)
    if (!isCurrent()) return
    if (!Array.isArray(next.items) || next.pageSize !== pageSize
      || ![next.page, next.total, next.platformVersion].every(Number.isSafeInteger)
      || next.page < 1 || next.total < 0 || next.platformVersion < 0
      || next.page > Math.max(1, Math.ceil(next.total / pageSize))
      || next.items.length !== Math.min(pageSize, Math.max(0, next.total - (next.page - 1) * pageSize))
      || next.items.some(item => !item || typeof item.id !== 'string' || !item.id)
      || new Set(next.items.map(item => item.id)).size !== next.items.length) throw new Error('Bug 分页响应无效，请刷新重试')
    result.value = next; page.value = next.page
    bugs.value = next.items.map(item => installRow(item, next.platformVersion))
    const linked = bugs.value.find(item => item.id === route.params.bugId)
    if (linked) selectBug(linked)
  } catch (cause) { if (isCurrent()) loadError.value = cause instanceof Error ? cause.message : 'Bug 列表读取失败' }
  finally { if (isCurrent()) loading.value = false }
}
async function update(item: BugReport, body: Parameters<typeof adminApi.updateBug>[1], message: string, closes: boolean) {
  if (!currentRow(item) || !hasPermission('admin.bugs.write') || saving[item.id]) return
  captureDrafts()
  const base = bases.get(item.id)!, submitted = fields(item), submittedComment = comments[item.id] ?? ''
  const submittedClosing = !!closing[item.id], submittedDisposition = closureDrafts[item.id] ?? ''
  const ownsActor = actorOwner(), sequence = (mutationSequences.get(item.id) ?? 0) + 1
  mutationSequences.set(item.id, sequence); saving[item.id] = true
  const isCurrent = () => ownsActor() && mutationSequences.get(item.id) === sequence
  try {
    const updated = await adminApi.updateBug(item.id, { ...body, expectedVersion: base.version })
    if (!isCurrent()) return
    captureDrafts()
    const draft = drafts.get(item.id)
    if (draft) {
      const current = { ...draft.baseFields, ...draft.edits }
      for (const key of editKeys) if (body[key] !== undefined && current[key] === submitted[key]
        && (body[key] === submitted[key] || closes && key === 'status')) delete draft.edits[key]
      if (body.comment !== undefined && draft.comment === submittedComment) draft.comment = ''
      if (closes && draft.closing === submittedClosing && draft.disposition === submittedDisposition) { draft.closing = false; draft.disposition = '' }
      if (!Object.keys(draft.edits).length && !draft.comment && !draft.closing && !draft.disposition) drafts.delete(item.id)
    }
    // Never insert a mutation result into a different filtered page. This
    // temporary model only prevents recapturing already-submitted fields.
    if (bugs.value.some(row => row.id === item.id)) bugs.value = bugs.value.map(row => row.id === item.id ? installRow(updated, base.version) : row)
    notice.value = message
    await load(page.value)
  } catch (cause) {
    if (isCurrent()) notice.value = (cause instanceof Error ? cause.message : '更新失败') + '；未保存草稿已保留，请刷新核对，或明确放弃本条草稿后再编辑。'
  } finally { if (isCurrent()) saving[item.id] = false }
}
async function save(item: BugReport) {
  await update(item, {
      status: item.status, priority: item.priority, assignee: item.assignee, adminNotes: item.adminNotes,
      comment: comments[item.id], fixCommit: item.fixCommit, regressionTest: item.regressionTest,
      deployedVersion: item.deployedVersion, duplicateOf: item.duplicateOf,
    }, `${item.id} 已更新并写入审计记录`, false)
}
function openClosure(item: BugReport) {
  if (!currentRow(item) || !hasPermission('admin.bugs.write') || saving[item.id]) return
  closureDrafts[item.id] = item.closureDisposition || ''
  closing[item.id] = true
}
function cancelClosure(item: BugReport) {
  if (!currentRow(item) || saving[item.id]) return
  closing[item.id] = false
  closureDrafts[item.id] = ''
}
async function closeBug(item: BugReport) {
  if (!currentRow(item) || !hasPermission('admin.bugs.write') || saving[item.id]) return
  const disposition = closureDrafts[item.id]
  if (!disposition) { notice.value = '请先选择关闭类型'; return }
  if (disposition === 'fixed_verified') {
    if (!item.fixCommit?.trim() || !item.regressionTest?.trim() || !item.deployedVersion?.trim()) {
      notice.value = '请补齐修复提交、命名回归测试和已上线版本'
      return
    }
  } else if (disposition === 'duplicate') {
    if (!item.duplicateOf?.trim() || item.duplicateOf.trim() === item.id) { notice.value = '请填写另一个真实反馈编号'; return }
  } else if (disposition === 'rejected') {
    if (!comments[item.id]?.trim()) { notice.value = '请填写关闭原因'; return }
  } else { notice.value = '请选择有效的关闭类型'; return }
  // The legacy update endpoint treats omitted assignment/notes as clearing.
  // Keep confirmed values; closing must not implicitly save different drafts.
  const confirmed = latestRows.get(item.id)!
  await update(item, {
      status: 'closed', closureDisposition: disposition,
      assignee: confirmed.assignee ?? '', adminNotes: confirmed.adminNotes ?? '',
      fixCommit: disposition === 'fixed_verified' ? item.fixCommit : undefined,
      regressionTest: disposition === 'fixed_verified' ? item.regressionTest : undefined,
      deployedVersion: disposition === 'fixed_verified' ? item.deployedVersion : undefined,
      duplicateOf: disposition === 'duplicate' ? item.duplicateOf : '',
      comment: disposition === 'rejected' ? comments[item.id] : undefined,
    }, `${item.id} 已按“${dispositionLabels[disposition]}”关闭并写入审计记录`, true)
}
function retireActor() {
  ++actorGeneration; invalidateRead(); drafts.clear(); mutationSequences.clear(); page.value = 1; notice.value = ''
  for (const values of [comments, closing, closureDrafts, saving]) Object.keys(values).forEach(key => delete values[key])
}
watch([status, priority, search], () => { captureDrafts(); invalidateRead(); page.value = 1 }, { flush: 'sync' })
watch([() => route.params.bugId, stageFromRoute], ([value, stage], [last]) => {
  if (last !== value) search.value = typeof value === 'string' ? value : ''
  status.value = stage
  void load(1)
}, { flush: 'sync' })
watch([() => platformState.account?.id, () => platformState.token, () => platformState.account?.permissionVersion], () => {
  retireActor(); const ownsActor = actorOwner()
  void nextTick(() => { if (mounted && ownsActor()) void load(1) })
}, { flush: 'sync' })
onMounted(() => { mounted = true; void load() })
onBeforeUnmount(() => { disposed = true; retireActor() })
</script>

<template>
  <section class="bugs-page panel">
    <header>
      <div><h2>Bug 分诊与证据闭环</h2></div>
      <div class="filters">
        <input v-model="search" maxlength="200" placeholder="编号 / 标题 / 玩家 / 对局" @keyup.enter="load(1)">
        <select aria-label="处理阶段筛选" :value="status" @change="changeStage(($event.target as HTMLSelectElement).value)"><option value="">全部阶段</option><option value="unfinished">未结束</option><option value="new">待分诊</option><option value="decision">待裁定</option><option value="implementation">待实施 / 实施中</option><option value="retest">待复测</option><option value="deploy">待部署</option><option value="closed">已关闭</option></select>
        <select v-model="priority" @change="load(1)"><option value="">全部优先级</option><option value="low">低</option><option value="normal">普通</option><option value="high">高</option><option value="critical">紧急</option></select>
        <button :disabled="loading" @click="load()">查询</button>
      </div>
    </header>
    <p v-if="notice && !selected" class="notice" role="status">{{ notice }}</p>
    <p v-if="loadError" class="notice" role="alert">{{ loadError }} <button type="button" @click="load()">重试</button></p>
    <p v-else-if="loading" role="status" data-read-state="loading">正在读取 Bug 列表…</p>
    <div v-if="status === 'unfinished'" class="queue-filter">
      <span>未结束 · 排除已关闭和已解决</span>
      <strong v-if="result" role="status">当前匹配 {{ result.total }} 条</strong>
      <button type="button" @click="changeStage('')">清除阶段 ×</button>
    </div>
    <div v-if="bugs.length" class="bug-head"><span>编号与标题</span><span>阶段</span><span>优先级</span><span>负责人</span><span>更新（本地）</span><span>提示</span><span>详情</span></div>
    <PagedCollection :items="bugs" :page-size="pageSize" :server-page="page" :server-total="result?.total ?? 0" :busy="loading" @page="load" v-slot="{ items }">
      <article v-for="item in items" :key="item.id" class="bug-row">
        <div><small>{{ item.id }}</small><b :title="item.title">{{ item.title }}</b></div>
        <span>{{ stageLabel[item.status] || item.status }}</span>
        <span :data-priority="item.priority">{{ priorityLabel[item.priority] || item.priority }}</span>
        <span class="owner" :title="item.assignee">{{ item.assignee || '未分配' }}</span>
        <time>{{ localTime(item.updatedAt || item.createdAt) }}</time>
        <span :class="{ attention: rowHint(item) !== '—' }">{{ rowHint(item) }}</span>
        <button type="button" @click="selectBug(item)">查看</button>
      </article>
    </PagedCollection>
    <AdminDrawer v-if="selected" title="反馈详情" :index="bugs.indexOf(selected)" :count="bugs.length" :busy="saving[selected.id]"
      @step="selectBug(bugs[$event]!)" @close="closeDetail">
      <article v-for="item in [selected]" :key="item.id" class="bug-detail">
        <p v-if="notice" class="notice" role="status">{{ notice }}</p>
        <div class="summary">
          <code>{{ item.id }}</code> · {{ stageLabel[item.status] || item.status }}
          <p v-if="item.matchId">对局 {{ item.matchId }}
            <router-link v-if="hasPermission('admin.matches.read')" target="_blank" rel="noopener" :to="`/admin/matches/archive/${encodeURIComponent(item.matchId)}`">新窗口查看档案</router-link>
            <router-link v-if="hasPermission('admin.matches.read') && locationQuery(item.description)" target="_blank" rel="noopener"
              :to="{ name: 'admin-match-replay', params: { matchId: item.matchId }, query: locationQuery(item.description) ?? {} }">定位问题回放 ↗</router-link>
          </p>
          <h3>{{ item.title }}</h3>
          <span class="closure-state" :data-closed="item.status === 'closed' || item.status === 'resolved'">{{ closureLabel(item) }}</span>
          <small>{{ item.reporterName }} · {{ new Date(item.createdAt).toLocaleString() }}</small>
          <small>客户端 {{ item.clientVersion || item.version || 'unknown-client' }} · 服务端 {{ item.serverVersion || 'legacy-unknown' }} · 引擎 {{ item.engineVersion || 'legacy-unknown' }}</small>
          <p class="description">{{ item.description }}</p>
          <p v-if="!hasPermission('admin.bugs.write')">{{ item.assignee || '未分配' }} · {{ item.adminNotes || '暂无处理摘要' }}</p>
          <dl v-if="item.fixCommit || item.regressionTest || item.deployedVersion || item.verifiedBy || item.duplicateOf">
            <template v-if="item.fixCommit"><dt>修复提交</dt><dd>{{ item.fixCommit }}</dd></template>
            <template v-if="item.regressionTest"><dt>{{ item.closureDisposition === 'data_corrected_verified' ? '数据核验' : '回归测试' }}</dt><dd>{{ item.regressionTest }}</dd></template>
            <template v-if="item.deployedVersion"><dt>{{ item.closureDisposition === 'data_corrected_verified' ? '核验时版本' : '上线版本' }}</dt><dd>{{ item.deployedVersion }}</dd></template>
            <template v-if="item.verifiedBy && item.verifiedAt"><dt>{{ item.closureDisposition === 'data_corrected_verified' ? '核验记录' : '复测记录' }}</dt><dd>{{ item.verifiedBy }} · {{ new Date(item.verifiedAt).toLocaleString() }}</dd></template>
            <template v-if="item.duplicateOf"><dt>关联反馈</dt><dd>{{ item.duplicateOf }}</dd></template>
          </dl>
          <button v-if="!historyItem" type="button" @click="loadHistory(item)">处理记录（按需读取）</button>
          <section v-if="historyItem">
            <button type="button" @click="closeHistory">收起处理记录</button>
            <p v-if="detailError" role="alert">{{ detailError }} <button @click="loadHistory(historyItem)">重试</button></p>
            <p v-else-if="!history" role="status">正在读取处理记录…</p>
            <p v-else-if="!history.length">暂无处理记录。</p>
            <ol v-else>
              <PagedCollection :key="historyItem.id" :items="history" v-slot="{ items }">
                <li v-for="entry in items" :key="entry.id">
                  <b>{{ actionLabel(entry.action) }}</b> · {{ entry.actorName }} · {{ localTime(entry.createdAt) }}
                  <p>{{ entry.comment || `${displayHistoryValue(entry.fromValue) || '无'} → ${displayHistoryValue(entry.toValue) || '无'}` }}</p>
                </li>
              </PagedCollection>
            </ol>
          </section>
        </div>
        <fieldset v-if="hasPermission('admin.bugs.write')" :disabled="saving[item.id]" class="editor">
          <p v-if="draftConflict(item)" class="notice">服务器版本已变化；本条未保存草稿和原提交版本已保留。请核对当前记录，或<button type="button" @click="discardDraft(item)">放弃本条未保存草稿并用当前服务端记录</button>。</p>
          <label><span>处理阶段</span><select v-model="item.status"><option value="new">待分诊</option><option value="decision">待裁定</option><option value="implementation">待实施 / 实施中</option><option value="retest">待复测</option><option value="deploy">待部署</option><option v-if="item.status === 'closed' || item.status === 'resolved'" :value="item.status">已关闭</option></select></label>
          <label><span>优先级</span><select v-model="item.priority"><option value="low">低</option><option value="normal">普通</option><option value="high">高</option><option value="critical">紧急</option></select></label>
          <input v-model="item.assignee" placeholder="负责人">
          <textarea v-model="item.adminNotes" rows="2" placeholder="处理摘要"></textarea>
          <textarea v-model="comments[item.id]" rows="2" placeholder="追加处理记录"></textarea>
          <details class="evidence-editor" :open="item.status === 'retest' || item.status === 'deploy'">
            <summary>关联证据（可选）</summary>
            <input v-model="item.fixCommit" placeholder="修复提交">
            <input v-model="item.regressionTest" placeholder="命名回归测试">
            <input v-model="item.deployedVersion" placeholder="当前已上线版本">
            <small>请填写已经上线的版本；系统不会根据修复提交自动推断。</small>
            <input v-model="item.duplicateOf" placeholder="关联的反馈编号">
          </details>
          <button @click="save(item)">保存处理进度</button>
          <button v-if="item.status !== 'closed' && item.status !== 'resolved'" class="close-trigger" @click="openClosure(item)">关闭反馈</button>
          <section v-if="closing[item.id]" class="closure-panel" aria-label="关闭反馈">
            <h4>关闭反馈</h4>
            <select v-model="closureDrafts[item.id]" aria-label="关闭类型">
              <option value="" disabled>选择关闭类型</option>
              <option value="fixed_verified">修复已复测</option>
              <option value="duplicate">重复反馈</option>
              <option value="rejected">不成立或证据不足</option>
            </select>
            <template v-if="closureDrafts[item.id] === 'fixed_verified'">
              <input v-model="item.fixCommit" placeholder="修复提交">
              <input v-model="item.regressionTest" placeholder="命名回归测试">
              <input v-model="item.deployedVersion" placeholder="当前已上线版本">
              <small>复测人与时间会由系统自动记录。</small>
            </template>
            <template v-else-if="closureDrafts[item.id] === 'duplicate'">
              <input v-model="item.duplicateOf" placeholder="另一个真实反馈编号">
            </template>
            <template v-else-if="closureDrafts[item.id] === 'rejected'">
              <textarea v-model="comments[item.id]" rows="3" placeholder="请用一句话说明不成立或证据不足的原因"></textarea>
            </template>
            <div class="closure-actions"><button @click="closeBug(item)">确认关闭</button><button class="secondary" @click="cancelClosure(item)">取消</button></div>
          </section>
        </fieldset>
      </article>

    </AdminDrawer>
    <p v-if="result && !bugs.length && !loading" class="empty">暂无符合筛选条件的反馈。</p>
  </section>
</template>

<style scoped>
.panel{padding:20px;border:1px solid #35424a;background:#0e161d}.panel>header{display:flex;align-items:flex-start;justify-content:space-between;gap:16px}.panel h2,.panel h3,.closure-panel h4{margin:0 0 6px}.panel p,.panel small{color:#8d9ba0;line-height:1.6}.filters{display:flex;flex-wrap:wrap;gap:7px}.filters input{min-width:220px}.panel button,.panel input,.panel select,.panel textarea{box-sizing:border-box;min-height:38px;padding:7px 10px;border:1px solid #4b5961;background:#080e13;color:#fff}.bug-head,.bug-row{display:grid;align-items:center;grid-template-columns:minmax(120px,1fr) 70px 56px minmax(70px,10%) 154px 88px 58px;gap:10px;padding:5px 0;border-top:1px solid #303c43;font-size:14px;overflow-wrap:anywhere}
.bug-head{color:#9db2be;margin-top:12px}.bug-row b,.bug-row small,.owner{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.bug-row time{font-size:13px;color:#b6c7ce;font-variant-numeric:tabular-nums}.attention,.bug-row [data-priority=high],.bug-row [data-priority=critical]{color:#f6cb86}
.description{white-space:pre-wrap}.summary{display:grid;gap:6px;margin:12px 0}.summary p{margin:0;color:#c1d1d9}.summary a{color:#e1c36e}.bug-detail :is(input,textarea,select){width:100%;min-width:0}.bug-detail :is(fieldset,section){min-width:0}
@container (max-width:760px){.bug-head{display:none}.bug-row{grid-template-columns:1fr 1fr 1fr}.bug-row>div{grid-column:1/-1}.bug-row>time{grid-column:span 2}.bug-row>button{grid-column:1/-1}}
.bugs-page{container-type:inline-size}.summary>a{color:#e1c36e}.closure-state{display:inline-block;margin:2px 0 8px;padding:4px 7px;border:1px solid #52616a;color:#aab8be;font-size:12px}.closure-state[data-closed="true"]{border-color:#357d61;color:#80d6af}.summary dl{display:grid;grid-template-columns:90px minmax(0,1fr);gap:6px;margin:12px 0}.summary dt{color:#77858b}.summary dd{margin:0;overflow-wrap:anywhere}.summary details summary,.evidence-editor>summary{cursor:pointer;color:#d8ba68}.summary li{margin:8px 0}.summary li span{margin-left:8px;color:#77858b;font-size:12px}.editor{display:grid;align-content:start;gap:8px}.editor label{display:grid;gap:4px}.editor label>span{color:#8d9ba0;font-size:12px}.editor button{border-color:#9b8138;color:#f1d576}.evidence-editor{padding:9px;border:1px solid #35424a}.evidence-editor>*:not(summary){width:100%;margin-top:8px}.close-trigger{border-color:#7c4f48!important;color:#efb0a7!important}.closure-panel{display:grid;gap:8px;padding:12px;border:1px solid #7c6332;background:#14110a}.closure-actions{display:grid;grid-template-columns:1fr 1fr;gap:8px}.closure-actions .secondary{border-color:#4b5961;color:#c7d0d4}.notice{padding:10px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584!important}.empty{text-align:center}
.queue-filter{display:flex;align-items:center;flex-wrap:wrap;gap:12px;padding:8px 0;color:#cfdae2}.queue-filter strong{color:#f1d381}
@media(max-width:900px){.panel>header{flex-direction:column}.filters,.filters>*{width:100%}}
.bugs-page,.bugs-page>header,.filters,.bug-row,.summary,.editor{box-sizing:border-box;min-width:0;max-width:100%}.filters>*{max-width:100%}.summary{overflow-wrap:anywhere}@media(max-width:900px){.filters input{min-width:0}}
.editor{margin:0;padding:0;border:0}
</style>
