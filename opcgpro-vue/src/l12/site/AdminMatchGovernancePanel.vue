<script setup lang="ts">
import PagedCollection from './PagedCollection.vue'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import AdminDrawer from './AdminDrawer.vue'
import AdminListBar, { localTime } from './AdminListBar.vue'
const showRoom = ref(false)
import AdminHistoryNav from './AdminHistoryNav.vue'
import { useAdminHistory, useAdminReturn } from './adminHistory'
import { useRoute } from 'vue-router'
import AdminMatchContextLinks from './AdminMatchContextLinks.vue'
import { hasPermission } from '@/l12/platform'
import {
  matchGovernanceAdminApi,
  type MatchDrawRecord,
  type PlayerMatchReport,
} from '@/l12/matchGovernance'

const emit = defineEmits<{ notice: [message: string] }>()
const route = useRoute()
const view = ref<'draws' | 'reports'>('draws')
const exact = computed(() => String(route.query.matchId ?? '').trim())
const focusId = ref('')
const opened = ref('')
const editStatus = ref('')
const status = ref('')
const search = ref(typeof route.query.search === 'string' ? route.query.search : '')
const note = ref('')
const comment = ref('')
const saveError = ref('')
const saving = reactive<Record<string, boolean>>({})
const canWrite = computed(() => hasPermission('admin.match-governance.write'))
const { state, rows, allowed, position, read, load, move } = useAdminHistory<MatchDrawRecord | PlayerMatchReport>(
  'admin.match-governance.read', () => '/api/admin/match-governance/' + (view.value === 'draws' ? 'draw-requests' : 'player-reports'),
  () => ({ status: status.value, search: search.value.trim(), matchId: exact.value }), () => {
    close()
    focusId.value = ''
  })
const restored = useAdminReturn('governance', () => ({
  view: view.value, status: status.value, search: search.value, position: position(), focus: focusId.value,
}))
const draws = computed(() => view.value === 'draws' ? rows.value as MatchDrawRecord[] : [])
const reports = computed(() => view.value === 'reports' ? rows.value as PlayerMatchReport[] : [])
const row = computed(() => rows.value.find(r => r.id === opened.value))
const dirty = computed(() => {
  const item = row.value
  return !!item && (note.value !== (item.adminNotes ?? '') || !!comment.value ||
    editStatus.value !== ('adminStatus' in item ? item.adminStatus : item.status))
})
const busy = computed(() => view.value === 'draws' ? isSaving('draw', opened.value) : isSaving('report', opened.value))
function close() {
  opened.value = editStatus.value = note.value = comment.value = saveError.value = ''
}
function open(item: MatchDrawRecord | PlayerMatchReport) {
  close()
  focusId.value = opened.value = item.id
  note.value = item.adminNotes ?? ''
  editStatus.value = 'adminStatus' in item ? item.adminStatus : item.status
}
watch(canWrite, close, { flush: 'sync' })

function mutationKey(kind: 'draw' | 'report', id: string) { return `${kind}:${id}` }
function isSaving(kind: 'draw' | 'report', id: string) { return Boolean(saving[mutationKey(kind, id)]) }


async function save(item: MatchDrawRecord | PlayerMatchReport) {
  const draw = 'adminStatus' in item
  const key = mutationKey(draw ? 'draw' : 'report', item.id)
  if (!canWrite.value || saving[key] || row.value !== item) return
  saving[key] = true
  saveError.value = ''
  const original = rows.value
  try {
    const body = { status: editStatus.value, adminNotes: note.value, comment: comment.value || undefined }
    const updated = draw ? await matchGovernanceAdminApi.updateDrawRequest(item.id, body)
      : await matchGovernanceAdminApi.updatePlayerReport(item.id, body)
    if (original !== rows.value || row.value !== item) return
    if (updated.id !== item.id) throw new Error('治理记录回执不匹配，请刷新核对')
    const remains = !status.value || updated.status === status.value || ('adminStatus' in updated && updated.adminStatus === status.value)
    rows.value = remains ? rows.value.map(entry => entry.id === item.id ? updated : entry) : rows.value.filter(entry => entry.id !== item.id)
    close()
    emit('notice', `${draw ? '平局申请' : '玩家举报'} ${item.id} 已更新并写入审计`)
  } catch (error) {
    if (original === rows.value && row.value === item)
      saveError.value = error instanceof Error ? error.message : '更新失败，请重试'
  } finally { delete saving[key] }
}

function selectView(next: 'draws' | 'reports') {
  view.value = next
  status.value = ''
  void load()
}

function modeLabel(mode: string) {
  return ({ ranked: '排位', tournament: '赛事', casual: '休闲', friendly: '好友房', sandbox: '沙盒' } as Record<string, string>)[mode] || mode
}

function statusLabel(value: string) {
  return ({ pending: '待对方处理', accepting: '正在确认', accepted: '已接受', rejected: '已拒绝', expired: '已过期', cancelled: '已取消',
    new: '新记录', reviewing: '处理中', resolved: '已处理', closed: '已关闭' } as Record<string, string>)[value] || value
}

watch(() => route.query.matchId, () => { search.value = status.value = ''; void load() })
onMounted(async () => {
  if (!restored) return load()
  view.value = restored.view
  status.value = restored.status
  search.value = restored.search
  await read(restored.position)
  if (rows.value.some(row => row.id === restored.focus)) focusId.value = restored.focus
})
</script>

<template>
  <section class="governance-panel admin-list" :class="{ expanded: showRoom }" data-ui-contract="match-governance-admin">
    <header>
      <div><small>MATCH GOVERNANCE</small><h2>对局治理</h2><p>平局申请与玩家举报独立于普通 Bug；这里只显示处置所需的最小对局与身份信息。</p></div>
      <button :disabled="state.loading" @click="load">{{ state.loading ? '加载中…' : '刷新' }}</button>
    </header>
    <nav aria-label="对局治理记录类型"><button :class="{ active: view === 'draws' }" @click="selectView('draws')">平局申请</button><button :class="{ active: view === 'reports' }" @click="selectView('reports')">玩家举报</button></nav>
    <p v-if="exact">指定对局 · {{ exact }}　<router-link to="/admin/matches/governance">清除定位</router-link></p>
    <div class="filters"><input v-model="search" placeholder="记录 / 对局 / 房间 / 玩家 / 内容" @keyup.enter="load"/><select aria-label="治理状态" v-model="status" @change="load"><option value="">全部状态</option><optgroup v-if="view === 'draws'" label="对局申请状态"><option value="pending">待对方处理</option><option value="accepting">正在确认</option><option value="accepted">已接受</option><option value="rejected">已拒绝</option><option value="expired">已过期</option><option value="cancelled">已取消</option></optgroup><optgroup label="管理处理状态"><option value="new">新记录</option><option value="reviewing">处理中</option><option value="resolved">已处理</option><option value="closed">已关闭</option></optgroup></select><button @click="load">查询</button></div>
    <AdminListBar v-model="showRoom" optional="房间">
      <AdminHistoryNav :state="state" :allowed="allowed" :count="rows.length" @move="move"/>
      <button v-if="status" type="button" @click="status = ''; load()">状态 · {{ statusLabel(status) }} ×</button>
      <button v-if="search.trim()" type="button" @click="search = ''; load()">搜索 · {{ search.trim() }} ×</button>
    </AdminListBar>

    <div v-if="rows.length" class="admin-grid headings"><span>时间（本地）</span><span>双方玩家</span><span>模式 / 对局编号</span><span v-if="showRoom">房间</span><span>{{ view === 'draws' ? '申请 / 管理状态' : '处理状态' }}</span><span>操作</span></div>

    <div v-if="view === 'draws'" class="records">
      <PagedCollection :items="draws" :page-size="50" v-slot="{ items }">
        <article class="admin-grid" v-for="row in items" :key="row.id" :class="{ marked: focusId === row.id }">
          <time>{{ localTime(row.requestedAt) }}</time>
          <b>{{ row.requesterName }} → {{ row.responderName }}</b>
          <span>{{ modeLabel(row.modeId) }} · <code>{{ row.matchId }}</code></span>
          <span v-if="showRoom">房间 {{ row.roomCode || '未记录' }}</span>
            <span class="verdict">申请 · {{ statusLabel(row.status) }}<br>管理 · {{ statusLabel(row.adminStatus) }}</span>

          <button type="button" @click="open(row)">查看申请{{ canWrite ? '与处理' : '' }}</button>
        </article>
      </PagedCollection>
      <div v-if="state.ready && !draws.length" class="empty">当前筛选下没有平局申请</div>
    </div>

    <div v-else class="records">
      <PagedCollection :items="reports" :page-size="50" v-slot="{ items }">
        <article class="admin-grid" v-for="row in items" :key="row.id" :class="{ marked: focusId === row.id }">
          <time>{{ localTime(row.createdAt) }}</time>
          <b>{{ row.reporterName }} 举报 {{ row.reportedName }}</b>
          <span>{{ modeLabel(row.modeId) }} · <code>{{ row.matchId }}</code></span>
          <span v-if="showRoom">房间 {{ row.roomCode || '未记录' }}</span>
            <span class="verdict">{{ statusLabel(row.status) }}</span>

          <button type="button" @click="open(row)">查看举报{{ canWrite ? '与处理' : '' }}</button>
        </article>
      </PagedCollection>
      <div v-if="state.ready && !reports.length" class="empty">当前筛选下没有玩家举报</div>
    </div>
    <AdminDrawer v-if="row" :title="view === 'draws' ? '平局申请' : '玩家举报'" :index="rows.indexOf(row)" :count="rows.length"
      :dirty="dirty" :busy="busy" @step="open(rows[$event]!)" @close="close">
      <div :key="row.id" class="records">
        <div class="summary">
          <h3>{{ 'adminStatus' in row ? row.requesterName + ' → ' + row.responderName : row.reporterName + ' 举报 ' + row.reportedName }}</h3>
          <code>{{ row.id }}</code>
          <p v-if="'adminStatus' in row">申请 · {{ statusLabel(row.status) }}　管理 · {{ statusLabel(row.adminStatus) }}<br>管理操作只记录处置，不变更对局结果。</p>
          <p v-else>举报 · {{ statusLabel(row.status) }}　被举报账号 {{ row.reportedId || '未记录' }}</p>
          <p>{{ 'adminStatus' in row ? row.reason : row.description }}</p>
          <small v-if="'adminStatus' in row">申请 {{ localTime(row.requestedAt) }}<template v-if="row.respondedAt"> · 处理 {{ localTime(row.respondedAt) }}</template></small>
          <small v-else>提交 {{ localTime(row.createdAt) }} · 更新 {{ localTime(row.updatedAt) }}</small>
          <AdminMatchContextLinks v-if="row.matchId" :match-id="row.matchId"/>
          <p v-else>无关联对局编号</p>
          <p v-if="'reporterId' in row && hasPermission('admin.accounts.read')">
            <router-link v-if="row.reporterId" :to="`/admin/users/accounts/${encodeURIComponent(row.reporterId)}`">举报人账号</router-link>
            <router-link v-if="row.reportedId" :to="`/admin/users/accounts/${encodeURIComponent(row.reportedId)}`">被举报人账号</router-link>
          </p>
          <details><summary>审计记录（{{ row.history.length }}）</summary>
            <ol><PagedCollection :items="row.history" v-slot="{ items }">
              <li v-for="audit in items" :key="audit.id"><b>{{ audit.action }}</b> · {{ audit.actorName }} · {{ localTime(audit.createdAt) }}<p v-if="audit.fromValue || audit.toValue">{{ statusLabel(audit.fromValue || '—') }} → {{ statusLabel(audit.toValue || '—') }}</p><p v-if="audit.comment">{{ audit.comment }}</p></li>
            </PagedCollection></ol>
          </details>
        </div>
        <form @submit.prevent="save(row)">
          <label>{{ view === 'draws' ? '管理状态' : '处理状态' }}
            <select v-model="editStatus" :disabled="!canWrite || busy"><option value="new">新记录</option><option value="reviewing">处理中</option><option value="resolved">已处理</option><option value="closed">已关闭</option></select>
          </label>
          <label>管理备注<textarea v-model="note" :disabled="!canWrite || busy" rows="3" maxlength="5000"/></label>
          <label>本次审计说明<textarea v-model="comment" :disabled="!canWrite || busy" rows="2" maxlength="2000"/></label>
          <p v-if="saveError" role="alert">{{ saveError }}</p>
          <button v-if="canWrite" :disabled="busy" type="submit">{{ busy ? '保存中…' : '保存并审计' }}</button>
        </form>
      </div>
    </AdminDrawer>
  </section>
</template>

<style scoped>
.governance-panel{box-sizing:border-box;min-width:0;max-width:100%;border:1px solid #35424a;background:#101821;padding:20px}.governance-panel>header{display:flex;min-width:0;align-items:flex-end;justify-content:space-between;gap:18px;padding-bottom:13px;border-bottom:1px solid #36434a}.governance-panel h2{margin:0}.governance-panel p{margin:4px 0;color:#b0bfc6;font-size:14px;line-height:1.7}.governance-panel small{display:block;color:#b0bfc6;font-size:14px}.governance-panel button,.governance-panel input,.governance-panel select,.governance-panel textarea{box-sizing:border-box;max-width:100%;padding:9px;border:1px solid #4c5961;background:#080e13;color:#fff;font:700 14px 'Microsoft YaHei','微软雅黑'}.governance-panel>nav{display:flex;min-width:0;margin-top:14px}.governance-panel>nav button{min-width:140px}.governance-panel>nav button.active{border-color:#d2b65d;background:#29220f;color:#edd27b}.filters{display:flex;min-width:0;gap:7px;margin:10px 0}.filters input{min-width:260px;flex:1}.summary{min-width:0}.summary code{color:#dfc36f;overflow-wrap:anywhere}.summary h3{margin:7px 0}.summary>p{color:#d0d5d3;white-space:pre-wrap;overflow-wrap:anywhere}.summary details{margin-top:12px}.summary summary{cursor:pointer;color:#d9bf6d;font-size:14px;font-weight:900}.summary ol{max-height:190px;overflow:auto;padding-left:20px;color:#aeb8b8;font-size:14px}.summary li p{margin:3px 0}.records form{display:grid;min-width:0;gap:8px}.records label{display:grid;min-width:0;gap:5px;color:#aab4b6;font-size:14px;font-weight:900}.records textarea{width:100%;min-width:0;resize:vertical}.records form button{border-color:#397762;background:#0c281e;color:#8ce0bd}.empty{padding:38px;color:#77858a;text-align:center;font-size:14px}@media(max-width:850px){.governance-panel{padding:14px}.governance-panel>header{align-items:stretch;flex-direction:column}.governance-panel>nav{display:grid;grid-template-columns:repeat(2,minmax(0,1fr))}.governance-panel>nav button{min-width:0;white-space:normal}.filters{flex-direction:column}.filters input{width:100%;min-width:0}.summary{padding-right:0}}
.governance-panel{--cols:155px 1.1fr 1.4fr 1fr 130px}.governance-panel.expanded{--cols:155px 1.1fr 1.4fr .75fr 1fr 130px}
.summary a+a{margin-left:16px}.verdict{color:#f3d58f;font-size:13px}.records .marked{box-shadow:inset 3px 0 #e0be63}.governance-panel a{color:#efd182}.records form{margin-top:16px}
.governance-panel .records article>button{padding:6px}
.governance-panel .admin-list-bar{padding:0}
.governance-panel>header{padding-bottom:6px}
.governance-panel>nav{margin-top:8px}
.filters{margin:8px 0}

</style>
