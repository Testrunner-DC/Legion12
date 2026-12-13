<script setup lang="ts">
import PagedCollection from './PagedCollection.vue'
import { computed, onMounted, reactive, ref, watch } from 'vue'
import AdminDrawer from './AdminDrawer.vue'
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
const notes = reactive<Record<string, string>>({})
const comments = reactive<Record<string, string>>({})
const saving = reactive<Record<string, boolean>>({})
const canWrite = computed(() => hasPermission('admin.match-governance.write'))
const { state, rows, allowed, position, read, load, move } = useAdminHistory<MatchDrawRecord | PlayerMatchReport>(
  'admin.match-governance.read', () => '/api/admin/match-governance/' + (view.value === 'draws' ? 'draw-requests' : 'player-reports'),
  () => ({ status: status.value, search: search.value.trim(), matchId: exact.value }), () => {
    opened.value = focusId.value = ''
    for (const draft of [notes, comments]) for (const key of Object.keys(draft)) delete draft[key]
  })
const restored = useAdminReturn('governance', () => ({
  view: view.value, status: status.value, search: search.value, position: position(), focus: focusId.value,
}))
const draws = computed(() => view.value === 'draws' ? rows.value as MatchDrawRecord[] : [])
const reports = computed(() => view.value === 'reports' ? rows.value as PlayerMatchReport[] : [])
watch(rows, items => { for (const row of items) notes[row.id] ??= row.adminNotes ?? '' })
function open(id: string, currentStatus: string) {
  focusId.value = opened.value = id
  editStatus.value = currentStatus
}

function mutationKey(kind: 'draw' | 'report', id: string) { return `${kind}:${id}` }
function isSaving(kind: 'draw' | 'report', id: string) { return Boolean(saving[mutationKey(kind, id)]) }


async function saveDraw(row: MatchDrawRecord) {
  const key = mutationKey('draw', row.id)
  if (!canWrite.value || saving[key]) return
  saving[key] = true
  const original = rows.value
  try {
    const updated = await matchGovernanceAdminApi.updateDrawRequest(row.id, {
      status: editStatus.value, adminNotes: notes[row.id], comment: comments[row.id],
    })
    if (original !== rows.value) return
    rows.value = rows.value.map(item => item.id === updated.id ? updated : item)
    if (opened.value === row.id) opened.value = ''
    comments[row.id] = ''
    emit('notice', `平局申请 ${row.id} 已更新并写入审计`)
  } catch (error) { emit('notice', error instanceof Error ? error.message : '平局申请更新失败') }
  finally { saving[key] = false }
}

async function saveReport(row: PlayerMatchReport) {
  const key = mutationKey('report', row.id)
  if (!canWrite.value || saving[key]) return
  saving[key] = true
  const original = rows.value
  try {
    const updated = await matchGovernanceAdminApi.updatePlayerReport(row.id, {
      status: editStatus.value, adminNotes: notes[row.id], comment: comments[row.id],
    })
    if (original !== rows.value) return
    rows.value = rows.value.map(item => item.id === updated.id ? updated : item)
    if (opened.value === row.id) opened.value = ''
    comments[row.id] = ''
    emit('notice', `玩家举报 ${row.id} 已更新并写入审计`)
  } catch (error) { emit('notice', error instanceof Error ? error.message : '玩家举报更新失败') }
  finally { saving[key] = false }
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
  <section class="governance-panel" data-ui-contract="match-governance-admin">
    <header>
      <div><small>MATCH GOVERNANCE</small><h2>对局治理</h2><p>平局申请与玩家举报独立于普通 Bug；这里只显示处置所需的最小对局与身份信息。</p></div>
      <button :disabled="state.loading" @click="load">{{ state.loading ? '加载中…' : '刷新' }}</button>
    </header>
    <nav aria-label="对局治理记录类型"><button :class="{ active: view === 'draws' }" @click="selectView('draws')">平局申请</button><button :class="{ active: view === 'reports' }" @click="selectView('reports')">玩家举报</button></nav>
    <p v-if="exact">指定对局 · {{ exact }}　<router-link to="/admin/matches/governance">清除定位</router-link></p>
    <div class="filters"><input v-model="search" placeholder="记录 / 对局 / 房间 / 玩家 / 内容" @keyup.enter="load"/><select v-model="status" @change="load"><option value="">全部状态</option><template v-if="view === 'draws'"><option value="pending">待对方处理</option><option value="accepting">正在确认</option><option value="accepted">已接受</option><option value="rejected">已拒绝</option><option value="expired">已过期</option><option value="cancelled">已取消</option></template><template v-else><option value="new">新记录</option><option value="reviewing">处理中</option><option value="resolved">已处理</option><option value="closed">已关闭</option></template></select><button @click="load">查询</button></div>
    <AdminHistoryNav :state="state" :allowed="allowed" :count="rows.length" @move="move"/>

    <div v-if="view === 'draws'" class="records">
      <PagedCollection :items="draws" :page-size="50" v-slot="{ items }">
        <article v-for="row in items" :key="row.id" :class="{ marked: focusId === row.id }">
          <div class="summary">
            <small>{{ new Date(row.requestedAt).toLocaleString() }} · {{ modeLabel(row.modeId) }}</small>
            <h3>{{ row.requesterName }} → {{ row.responderName }}</h3>
            <small>对局 {{ row.matchId }} · 房间 {{ row.roomCode }}</small>
            <span>{{ statusLabel(row.status) }} · {{ statusLabel(row.adminStatus) }}</span>
          </div>
          <button type="button" @click="open(row.id, row.adminStatus)">查看申请{{ canWrite ? '与处理' : '' }}</button>
          <AdminDrawer v-if="opened === row.id" title="平局申请" @close="opened = ''">
            <div class="summary">
              <code>{{ row.id }}</code>
              <p>{{ row.reason }}</p>
              <small>申请 {{ new Date(row.requestedAt).toLocaleString() }}<template v-if="row.respondedAt"> · 处理 {{ new Date(row.respondedAt).toLocaleString() }}</template></small>
              <AdminMatchContextLinks :match-id="row.matchId"/>
              <details><summary>审计记录（{{ row.history.length }}）</summary><ol><PagedCollection :items="row.history" v-slot="{ items: paged4517 }"><li v-for="audit in paged4517" :key="audit.id"><b>{{ audit.action }}</b> · {{ audit.actorName }} · {{ new Date(audit.createdAt).toLocaleString() }}<p v-if="audit.comment">{{ audit.comment }}</p></li></PagedCollection></ol></details>
            </div>
              <form @submit.prevent="saveDraw(row)"><label>管理状态<select v-model="editStatus" :disabled="!canWrite || isSaving('draw', row.id)"><option value="new">新记录</option><option value="reviewing">处理中</option><option value="resolved">已处理</option><option value="closed">已关闭</option></select></label><label>管理备注<textarea v-model="notes[row.id]" :disabled="!canWrite || isSaving('draw', row.id)" rows="3" maxlength="5000"/></label><label>本次审计说明<textarea v-model="comments[row.id]" :disabled="!canWrite || isSaving('draw', row.id)" rows="2" maxlength="2000"/></label><button v-if="canWrite" :disabled="isSaving('draw', row.id)" type="submit">{{ isSaving('draw', row.id) ? '保存中…' : '保存并审计' }}</button></form>
          </AdminDrawer>
        </article>
      </PagedCollection>
      <div v-if="state.ready && !draws.length" class="empty">当前筛选下没有平局申请</div>
    </div>

    <div v-else class="records">
      <PagedCollection :items="reports" :page-size="50" v-slot="{ items }">
        <article v-for="row in items" :key="row.id" :class="{ marked: focusId === row.id }">
          <div class="summary">
            <small>{{ new Date(row.createdAt).toLocaleString() }} · {{ modeLabel(row.modeId) }}</small>
            <h3>{{ row.reporterName }} 举报 {{ row.reportedName }}</h3>
            <small>对局 {{ row.matchId }} · 房间 {{ row.roomCode }}</small>
            <span>{{ statusLabel(row.status) }}</span>
          </div>
          <button type="button" @click="open(row.id, row.status)">查看举报{{ canWrite ? '与处理' : '' }}</button>
          <AdminDrawer v-if="opened === row.id" title="玩家举报" @close="opened = ''">
            <div class="summary">
              <code>{{ row.id }}</code>
              <p>{{ row.description }}</p>
              <small>提交 {{ new Date(row.createdAt).toLocaleString() }} · 更新 {{ new Date(row.updatedAt).toLocaleString() }}</small>
              <AdminMatchContextLinks :match-id="row.matchId" :account-id="row.reporterId || undefined"/>
              <details><summary>审计记录（{{ row.history.length }}）</summary><ol><PagedCollection :items="row.history" v-slot="{ items: paged6097 }"><li v-for="audit in paged6097" :key="audit.id"><b>{{ audit.action }}</b> · {{ audit.actorName }} · {{ new Date(audit.createdAt).toLocaleString() }}<p v-if="audit.comment">{{ audit.comment }}</p></li></PagedCollection></ol></details>
            </div>
              <form @submit.prevent="saveReport(row)"><label>处理状态<select v-model="editStatus" :disabled="!canWrite || isSaving('report', row.id)"><option value="new">新记录</option><option value="reviewing">处理中</option><option value="resolved">已处理</option><option value="closed">已关闭</option></select></label><label>管理备注<textarea v-model="notes[row.id]" :disabled="!canWrite || isSaving('report', row.id)" rows="3" maxlength="5000"/></label><label>本次审计说明<textarea v-model="comments[row.id]" :disabled="!canWrite || isSaving('report', row.id)" rows="2" maxlength="2000"/></label><button v-if="canWrite" :disabled="isSaving('report', row.id)" type="submit">{{ isSaving('report', row.id) ? '保存中…' : '保存并审计' }}</button></form>
          </AdminDrawer>
        </article>
      </PagedCollection>
      <div v-if="state.ready && !reports.length" class="empty">当前筛选下没有玩家举报</div>
    </div>
  </section>
</template>

<style scoped>
.governance-panel{box-sizing:border-box;min-width:0;max-width:100%;border:1px solid #35424a;background:#101821;padding:20px}.governance-panel>header{display:flex;min-width:0;align-items:flex-end;justify-content:space-between;gap:18px;padding-bottom:13px;border-bottom:1px solid #36434a}.governance-panel h2{margin:4px 0}.governance-panel p{color:#8a979c;font-size:14px;line-height:1.7}.governance-panel small{display:block;color:#75838a;font-size:14px}.governance-panel button,.governance-panel input,.governance-panel select,.governance-panel textarea{box-sizing:border-box;max-width:100%;padding:9px;border:1px solid #4c5961;background:#080e13;color:#fff;font:700 14px 'Microsoft YaHei','微软雅黑'}.governance-panel>nav{display:flex;min-width:0;margin-top:14px}.governance-panel>nav button{min-width:140px}.governance-panel>nav button.active{border-color:#d2b65d;background:#29220f;color:#edd27b}.filters{display:flex;min-width:0;gap:7px;margin:10px 0}.filters input{min-width:260px;flex:1}.records article{display:grid;min-width:0;grid-template-columns:minmax(0,1fr) 300px;gap:18px;padding:18px 0;border-top:1px solid #303c43}.summary{position:relative;min-width:0;padding-right:92px}.summary code{color:#dfc36f;overflow-wrap:anywhere}.summary h3{margin:7px 0}.summary>p{color:#d0d5d3;white-space:pre-wrap;overflow-wrap:anywhere}.summary>span{position:absolute;top:0;right:0;padding:5px 7px;border:1px solid #706032;background:#251e0d;color:#e8cb72;font-size:14px}.summary details{margin-top:12px}.summary summary{cursor:pointer;color:#d9bf6d;font-size:14px;font-weight:900}.summary ol{max-height:190px;overflow:auto;padding-left:20px;color:#aeb8b8;font-size:14px}.summary li p{margin:3px 0}.records form{display:grid;min-width:0;gap:8px}.records label{display:grid;min-width:0;gap:5px;color:#aab4b6;font-size:14px;font-weight:900}.records textarea{width:100%;min-width:0;resize:vertical}.records form button{border-color:#397762;background:#0c281e;color:#8ce0bd}.empty{padding:38px;color:#77858a;text-align:center;font-size:14px}@media(max-width:850px){.governance-panel{padding:14px}.governance-panel>header{align-items:stretch;flex-direction:column}.governance-panel>nav{display:grid;grid-template-columns:repeat(2,minmax(0,1fr))}.governance-panel>nav button{min-width:0;white-space:normal}.filters{flex-direction:column}.filters input{width:100%;min-width:0}.records article{grid-template-columns:1fr}.summary{padding-right:0}.summary>span{position:static;display:inline-block;margin-top:8px}}
.records article{grid-template-columns:minmax(0,1fr) auto;align-items:center;overflow-wrap:anywhere}.records .marked{border-left:3px solid #e0be63;padding-left:10px}.summary{padding-right:0}.summary>span{position:static;display:inline-block;margin-top:8px}.governance-panel small{color:#b0bfc6}.governance-panel a{color:#efd182}.records form{margin-top:16px}.governance-panel>nav.history-nav{flex-wrap:wrap}.governance-panel>nav.history-nav button{min-width:0}
@media(max-width:650px){.records article{grid-template-columns:1fr;gap:8px}.governance-panel>nav.history-nav{display:flex}}
</style>
