<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { hasPermission, type AdminAudit } from '@/l12/platform'
import AdminDrawer from './AdminDrawer.vue'
import AdminHistoryNav from './AdminHistoryNav.vue'
import PagedCollection from './PagedCollection.vue'
import { useAdminHistory } from './adminHistory'
import AdminListBar, { localTime } from './AdminListBar.vue'
const showCategory = ref(false)
const categories = { account:'账号权限', session:'会话安全', security:'安全', command:'命令', content:'内容', effect:'卡效', release:'发布' }
const outcomes: Record<string, string> = { succeeded:'成功', executed:'已执行', failed:'失败', denied:'拒绝' }

const props = defineProps<{ accountId?: string }>()
const route = useRoute()
const eventId = computed(() => props.accountId ? '' : String(route.query.eventId ?? '').trim())
const scope = ref<'target' | 'actor'>('target')
const filters = reactive({ category: '', outcome: '', actorId: '', commandId: '', correlationId: '', targetAccountId: '', fromUtc: '', untilUtc: '' })
const fields = { category: '类型', outcome: '结果', actorId: '操作者', commandId: '命令', correlationId: '关联', targetAccountId: '目标账号', fromUtc: '起始 UTC', untilUtc: '截止前 UTC' }
const link = computed(() => props.accountId || eventId.value ? '' : String(route.query.commandId || route.query.correlationId || '').trim())
const linkKey = computed(() => route.query.commandId ? 'commandId' : 'correlationId')
const active = computed(() => Object.keys(fields).filter(k => filters[k as keyof typeof fields]) as (keyof typeof fields)[])
function clearFilter(key: keyof typeof fields) {
  filters[key] = ''
  void load()
}
const selected = ref<AdminAudit>()
const draft = ref<Omit<typeof filters, 'category'|'outcome'>>()
const timeInvalid = computed(() => Boolean(draft.value?.fromUtc && draft.value.untilUtc && draft.value.fromUtc >= draft.value.untilUtc))
const dirty = computed(() => !!draft.value && Object.entries(draft.value).some(([k,v]) => filters[k as keyof typeof filters] !== v))
function advanced() {
  const { actorId, commandId, correlationId, targetAccountId, fromUtc, untilUtc } = filters
  draft.value = { actorId, commandId, correlationId, targetAccountId, fromUtc, untilUtc }
}
function apply() {
  if (!draft.value || !allowed.value || timeInvalid.value) return
  const values = draft.value
  draft.value = undefined
  Object.assign(filters, values)
  void load()
}
const { state, rows, allowed, move, load } = useAdminHistory<AdminAudit>('admin.audit.read',
  () => '/api/admin/v1/audit', () => {
    if (props.accountId) return scope.value === 'target' ? { targetAccountId: props.accountId } : { actorId: props.accountId }
    return eventId.value ? { eventId: eventId.value } : { ...filters,
      fromUtc: filters.fromUtc ? filters.fromUtc + 'Z' : undefined, untilUtc: filters.untilUtc ? filters.untilUtc + 'Z' : undefined }
  }, () => { draft.value = undefined; selected.value = undefined })
const actions: Record<string, string> = {
  'account.role.set': '调整角色', 'account.status.set': '调整账号状态', 'account.password-admin-reset': '重置密码',
  'account.logical-delete': '逻辑删除', 'account.session.revoke': '撤销会话', 'account.sessions.revoke-all': '撤销全部会话',
  'reputation.account-revoke': '撤销赛事信誉记录', 'ranked-ban-set': '设置排位禁赛', 'ranked-ban-clear': '解除排位禁赛',
  'username-changed': '变更用户名', 'username-self-change': '本人改名', 'username-request-approved': '批准改名',
  'director-grant': '授予完全导播', 'director-revoke': '撤销完全导播',
  'logical-delete': '逻辑删除', 'tournament-reputation-fact': '赛事信誉变更',
}
function rawAction(row: AdminAudit) { return row.category + ' · ' + row.action }
function actionLabel(row: AdminAudit) {
  if ((row.category === 'account' || row.category === 'command') && Object.prototype.hasOwnProperty.call(actions, row.action))
    return actions[row.action]
  return rawAction(row)
}
const result = (row: AdminAudit) => {
  const labels = outcomes
  return (row.dryRun ? '预览 · ' : '') + (labels[row.outcome || ''] || row.outcome || '结果未知')
}
function change(next: typeof scope.value) {
  if (scope.value === next) { if (!state.ready && !state.loading) void load(); return }
  scope.value = next
  void load()
}
function loadRoute() {
  if (!props.accountId) {
    filters.commandId = filters.correlationId = ''
    if (link.value) {
      Object.assign(filters, { category: '', outcome: '', actorId: '', targetAccountId: '', fromUtc: '', untilUtc: '' })
      filters[linkKey.value] = link.value
    }
  }
  void load()
}
watch([eventId, link, linkKey], loadRoute)
onMounted(loadRoute)
</script>
<template>
  <section class="audit-page admin-list" :class="{ expanded: showCategory }">
    <h2>{{ accountId ? '账号审计' : '管理与安全审计' }}</h2>
    <template v-if="accountId">
      <div class="scopes">
        <button :disabled="!allowed" :aria-pressed="scope === 'target'" @click="change('target')">涉及该账号的处理</button>
        <button :disabled="!allowed" :aria-pressed="scope === 'actor'" @click="change('actor')">该账号执行的操作</button>
      </div>
      <p v-if="scope === 'target'">按明确的账号编号查找处置和命令。仅记录旧名称或缺少目标编号的历史无法归属。一次处理可能留下多条审计。</p>
      <p v-else>按操作者编号查询。本人操作自己的账号时，两组都能查到。</p>
    </template>
    <p v-else-if="eventId">指定审计记录 · {{ eventId }}　<router-link to="/admin/system/audit">查看全部</router-link></p>
    <form v-else class="filters" @submit.prevent="load">
        <select aria-label="操作类型" v-model="filters.category"><option value="">全部类型</option><option v-for="(name, key) in categories" :key="key" :value="key">{{ name }}</option></select>
        <select aria-label="处理结果" v-model="filters.outcome"><option value="">全部结果</option><option v-for="(name, key) in outcomes" :key="key" :value="key">{{ name }}</option></select>
        <button type="button" :disabled="!allowed" @click="advanced">高级筛选</button>


        <button :disabled="state.loading || !allowed">查询</button>
    </form>
    <AdminDrawer v-if="draft" title="高级筛选" :dirty="dirty" @close="draft = undefined">
      <form class="advanced" @submit.prevent="apply">
        <label>操作者 ID<input v-model.trim="draft.actorId" placeholder="操作者 ID"></label>
        <label>命令 ID<input v-model.trim="draft.commandId" placeholder="命令 ID"></label>
        <label>关联 ID<input v-model.trim="draft.correlationId" placeholder="关联 ID"></label>
        <label>目标账号 ID<input v-model.trim="draft.targetAccountId" placeholder="仅有明确编号的处置或命令"/></label>
        <label>起始时间（UTC，含）<input v-model="draft.fromUtc" type="datetime-local"/></label>
        <label>截止时间（UTC，不含）<input v-model="draft.untilUtc" type="datetime-local"/></label>
        <p v-if="timeInvalid" role="alert">截止时间须晚于起始时间。</p>
        <button :disabled="!allowed || timeInvalid">应用筛选</button>
      </form>
    </AdminDrawer>
    <AdminListBar v-model="showCategory" optional="类型">
      <AdminHistoryNav :state="state" :allowed="allowed" :count="rows.length" @move="move"/>
      <template v-if="allowed && !accountId && !eventId && active.length">
        <span>{{ state.ready ? '已应用' : '当前条件' }}</span>
        <button v-for="key in active" :key="key" type="button" @click="clearFilter(key)">
          {{ fields[key] }} · {{ key === 'category' ? categories[filters.category as keyof typeof categories] : key === 'outcome' ? outcomes[filters.outcome] : filters[key] }} ×
        </button>
      </template>
    </AdminListBar>

    <p v-if="state.ready && !rows.length">{{ eventId ? '未找到该审计记录，可能已归档。' : '当前范围内没有可确认的记录。' }}</p>
    <div v-if="rows.length" class="audit-line admin-grid headings"><span>时间（本地）</span><span v-if="showCategory">类型</span><span>操作者</span><span>操作与对象</span><span>结果</span></div>
    <PagedCollection :items="rows" :page-size="50" v-slot="{ items }">
      <button v-for="row in items" :key="row.id" class="audit-line entry admin-grid" @click="selected = row">
        <time>{{ localTime(row.createdAt) }}</time><span v-if="showCategory">{{ categories[row.category as keyof typeof categories] || row.category }}</span>
        <span>{{ row.actorName }}<small>{{ row.actorId || '未记录编号' }}</small></span>
        <span>{{ actionLabel(row) }}<small>{{ row.target || '对象未记录' }}</small></span>
        <span>{{ result(row) }}<small>{{ row.id }} ›</small></span>
      </button>
    </PagedCollection>
    <AdminDrawer v-if="selected" title="审计详情" :index="rows.findIndex(row => row.id === selected?.id)" :count="rows.length" @step="selected = rows[$event]" @close="selected = undefined">
      <h3>{{ actionLabel(selected) }}</h3>
      <small v-if="actionLabel(selected) !== rawAction(selected)">{{ rawAction(selected) }}</small>
      <p>{{ localTime(selected.createdAt) }} · {{ result(selected) }}</p>
      <dl>
        <dt>操作者</dt><dd>{{ selected.actorName }} · {{ selected.actorId || '未记录编号' }}</dd>
        <dt>处理对象</dt><dd>{{ selected.target || '未记录' }}</dd>
        <dt>变更前</dt><dd>{{ selected.fromValue ?? '未记录' }}</dd>
        <dt>变更后</dt><dd>{{ selected.toValue ?? '未记录' }}</dd>
        <dt>理由</dt><dd>{{ selected.reason || '未记录' }}</dd>
        <template v-if="selected.comment && selected.comment !== selected.reason"><dt>备注</dt><dd>{{ selected.comment }}</dd></template>
        <dt>审计编号</dt><dd>{{ selected.id }}</dd>
        <dt>命令编号</dt><dd>{{ selected.commandId || '—' }} <router-link v-if="selected.commandId && hasPermission('admin.commands.read')" :to="{ path:'/admin/system/commands', query:{ commandId: selected.commandId } }">查看操作结果</router-link></dd>
        <dt>关联编号</dt><dd>{{ selected.correlationId || '—' }} <router-link v-if="selected.correlationId" :to="{ path:'/admin/system/audit', query:{ correlationId: selected.correlationId } }">查同一关联编号</router-link></dd>
        <dt>权限</dt><dd>{{ selected.permission || '—' }}</dd>
      </dl>
    </AdminDrawer>
  </section>
</template>
<style scoped>
.audit-page a,dd a{color:#b9ddeb}
.audit-page{box-sizing:border-box;min-width:0;padding:clamp(10px,2vw,20px);border:1px solid #35424a;background:#0e161d;overflow-wrap:anywhere;container-type:inline-size}
h2{margin:0 0 14px;font-size:20px}
p,small,dt,.headings{color:#b3c1c9;line-height:1.6}
small{display:block;font-size:13px}
dt{margin-top:14px}dd{margin:3px 0;white-space:pre-wrap}
.filters,.scopes{display:flex;flex-wrap:wrap;gap:8px}
.advanced,.advanced label{display:grid;gap:8px;margin-top:14px}
input,select,button{min-width:0;max-width:100%;box-sizing:border-box;background:#14212b;border:1px solid #495c69;padding:9px;color:#e8eef1;font:inherit;font-size:14px}
input{flex:1 1 150px}button,a{cursor:pointer;color:#eed488}
[aria-pressed=true],.entry:hover,.entry:focus-visible{border-color:#d1b35f;background:#252314}
.audit-page{--cols:155px 1fr 1.6fr 1fr}.audit-page.expanded{--cols:155px .65fr 1fr 1.6fr 1fr}
.audit-line>*{min-width:0;overflow-wrap:anywhere}
.entry{border-width:1px 0 0;background:transparent;color:#f0f3f6}
.entry small{overflow-wrap:anywhere;line-height:1.35}
.entry>span:last-child small{color:#dec67c}
@container (max-width:680px){.audit-line{grid-template-columns:1fr 1fr;gap:8px}.headings{display:none}.entry small{white-space:normal}.scopes button{flex:1 1 160px}}
@container (max-width:380px){.audit-line{grid-template-columns:1fr}.entry>span:last-child{display:flex;justify-content:space-between}}
</style>
