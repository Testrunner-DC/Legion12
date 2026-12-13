<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { adminApi, hasPermission, platformState, type AdminCommand } from '@/l12/platform'
import PagedCollection from './PagedCollection.vue'
import AdminDrawer from './AdminDrawer.vue'
import AdminListBar, { localTime } from './AdminListBar.vue'
const props = defineProps<{ commandId?: string }>()
const showActor = ref(true)
const labels: Record<string,string> = { requested: '历史待处理', executed: '已执行', failed: '失败', rejected: '已拒绝' }
const risks: Record<string, string> = { low:'低风险', medium:'中风险', high:'高风险', critical:'严重风险' }
type CommandPage = Awaited<ReturnType<typeof adminApi.commandsPage>>
const commands = ref<AdminCommand[]>([]), result = ref<CommandPage | null>(null)
const selected = ref<AdminCommand | null>(null), selectedId = ref('')
const status = ref(''), page = ref(1), pageSize = 10
const loading = ref(false), notice = ref(''), detailLoading = ref(false), detailError = ref('')
let listSequence = 0, selectionSequence = 0, actorGeneration = 0, disposed = false, mounted = false
function actorOwner() {
  const generation = actorGeneration, id = platformState.account?.id, token = platformState.token
  return () => !disposed && !!id && !!token && hasPermission('admin.commands.read')
    && generation === actorGeneration && id === platformState.account?.id && token === platformState.token
}
function queryScope() { return JSON.stringify({ page: page.value, pageSize, status: status.value }) }
function closeDetail() { ++selectionSequence; selected.value = null; selectedId.value = ''; detailLoading.value = false; detailError.value = '' }
function invalidateList() { ++listSequence; result.value = null; commands.value = []; loading.value = false; notice.value = ''; closeDetail() }
async function load(nextPage = page.value) {
  if (!actorOwner()()) return
  invalidateList(); page.value = Math.max(1, Math.trunc(nextPage) || 1)
  const sequence = listSequence, ownsActor = actorOwner()
  const query = { page: page.value, pageSize, status: status.value }
  const isCurrent = () => ownsActor() && sequence === listSequence && status.value === query.status
  loading.value = true
  try {
    const next = await adminApi.commandsPage(query)
    if (!isCurrent()) return
    if (!Array.isArray(next.items) || next.pageSize !== pageSize || ![next.page, next.total].every(Number.isSafeInteger)
      || next.page < 1 || next.total < 0 || next.page > Math.max(1, Math.ceil(next.total / pageSize))
      || next.items.length !== Math.min(pageSize, Math.max(0, next.total - (next.page - 1) * pageSize))
      || next.items.some(item => !item || typeof item.id !== 'string' || !item.id)
      || new Set(next.items.map(item => item.id)).size !== next.items.length) throw new Error('命令分页响应无效，请刷新重试')
    result.value = next; page.value = next.page; commands.value = next.items
  } catch (cause) { if (isCurrent()) notice.value = cause instanceof Error ? cause.message : '命令记录读取失败' }
  finally { if (isCurrent()) loading.value = false }
}
async function show(id: string, exact = false) {
  const inScope = () => exact ? !!id && id === props.commandId : Boolean(result.value) && commands.value.some(item => item.id === id)
  if (!actorOwner()() || loading.value || !inScope()) return
  closeDetail(); selectedId.value = id; detailLoading.value = true
  const sequence = selectionSequence, list = listSequence, scope = queryScope(), ownsActor = actorOwner()
  const isCurrent = () => ownsActor() && sequence === selectionSequence && list === listSequence
    && scope === queryScope() && selectedId.value === id && inScope()
  try {
    const next = await adminApi.command(id)
    if (!isCurrent()) return
    if (!next || next.id !== id) throw new Error('命令详情回执不匹配，请重新选择')
    selected.value = next
  } catch (cause) { if (isCurrent()) detailError.value = cause instanceof Error ? cause.message : '命令详情读取失败' }
  finally { if (isCurrent()) detailLoading.value = false }
}
watch(status, () => { invalidateList(); page.value = 1 }, { flush: 'sync' })
function retireActor() { ++actorGeneration; invalidateList(); page.value = 1 }
watch([() => platformState.account?.id, () => platformState.token, () => platformState.account?.permissionVersion,
  () => hasPermission('admin.commands.read')], () => {
  retireActor(); const ownsActor = actorOwner()
  void nextTick(() => { if (mounted && ownsActor()) openRoute() })
}, { flush: 'sync' })
function openRoute() {
  invalidateList()
  if (props.commandId) void show(props.commandId, true)
  else void load(1)
}
watch(() => props.commandId, openRoute)
onMounted(() => { mounted = true; openRoute() })
onBeforeUnmount(() => { disposed = true; retireActor() })
</script>
<template>
  <section class="commands-page admin-list">
    <div v-if="commandId" class="lookup">
      <h2>关联操作记录</h2>
      <button type="button" @click="show(commandId, true)">查看 {{ commandId }}</button>
      <router-link to="/admin/system/commands">全部操作记录</router-link>
    </div>
    <template v-else>
    <header><div><h2>管理操作记录</h2><p>新操作直接执行并写入审计。历史待处理请求不会自动执行。</p></div><div><select aria-label="操作状态" v-model="status" @change="load(1)"><option value="">全部状态</option><option value="requested">历史待处理</option><option value="executed">已执行</option><option value="failed">失败</option><option value="rejected">已拒绝</option></select><button :disabled="loading" @click="load()">刷新</button></div></header>
    <p v-if="notice" class="notice" role="alert">{{ notice }} <button type="button" @click="load()">重试</button></p><p v-else-if="loading" role="status" data-read-state="loading">正在读取命令记录…</p>
    <AdminListBar v-model="showActor" optional="操作者" :total="result?.total" :page="page" :count="commands.length">
      <button v-if="status" type="button" @click="status = ''; load(1)">状态 · {{ labels[status] || status }} ×</button>
    </AdminListBar>
    <section class="panel" :class="{ compact: !showActor }">
      <div v-if="commands.length" class="admin-grid headings"><span>发起时间（本地）</span><span>命令编号</span><span>类型</span><span v-if="showActor">操作者</span><span>状态 / 风险</span></div>
        <PagedCollection :items="commands" :page-size="pageSize" :server-page="page" :server-total="result?.total ?? 0" :busy="loading" @page="load" v-slot="{ items }">
          <button v-for="command in items" :key="command.id" class="row admin-grid" @click="show(command.id)">
            <time>{{ localTime(command.requestedAt) }}</time><code>{{ command.id }}</code>
            <b>{{ command.type }}</b><span v-if="showActor">{{ command.actorName || '未记录' }}</span>
            <span>{{ command.dryRun ? '预览 · ' : '' }}{{ labels[command.status] || command.status || '未知' }} · {{ risks[command.risk] || command.risk || '风险未知' }}</span>
            <small v-if="command.failureReason">失败原因　{{ command.failureReason }}</small>
          </button>
        </PagedCollection>
        <p v-if="result && !commands.length && !loading">暂无命令记录。</p>
      </section>
    </template>
      <AdminDrawer v-if="selectedId" title="命令详情" :index="commandId ? undefined : commands.findIndex(row => row.id === selectedId)" :count="commands.length" @step="show(commands[$event]!.id)" @close="closeDetail">
        <div class="detail">
        <h3>{{ selectedId }}</h3>
        <p v-if="detailLoading">正在读取命令详情…</p><p v-else-if="detailError" class="notice" role="alert">{{ detailError }} <button @click="show(selectedId, !!commandId)">重试</button></p>
        <template v-else-if="selected"><nav v-if="hasPermission('admin.audit.read')" aria-label="审计追溯">
          <router-link :to="{ path:'/admin/system/audit', query:{ commandId: selected.id } }">按命令追溯</router-link>
          <router-link v-if="selected.correlationId" :to="{ path:'/admin/system/audit', query:{ correlationId: selected.correlationId } }">查询同一关联编号</router-link>
        </nav><dl><dt>类型 / 状态</dt><dd>{{ selected.type }} · {{ labels[selected.status] || selected.status }}</dd><dt>权限 / 作用域</dt><dd>{{ selected.permission }} · {{ selected.scope }}</dd><dt>关联 ID</dt><dd><code>{{ selected.correlationId }}</code></dd><dt>结果</dt><dd>{{ selected.resultMessage || selected.failureReason || (selected.status === 'requested' ? '待处理' : '无附加结果说明') }}</dd></dl><details><summary>请求与结果原始结构</summary><pre>{{ JSON.stringify({ payload: selected.payload, result: selected.result }, null, 2) }}</pre></details></template>
        </div>
      </AdminDrawer>

  </section>
</template>
<style scoped>
.detail nav,.lookup{display:flex;flex-wrap:wrap;gap:10px;align-items:center}.detail nav a,.lookup a{color:#b9ddeb}.lookup button{max-width:100%;overflow-wrap:anywhere}
.commands-page{display:grid;gap:6px}.commands-page>header,.commands-page>header>div{display:flex;align-items:flex-start;flex-wrap:wrap;justify-content:space-between;gap:10px}.commands-page>header>div:first-child{display:block}.commands-page header p{margin:0}.commands-page h2,.commands-page h3{margin:0 0 6px}.commands-page p,.commands-page .row span,.commands-page small{color:#becbd1}.commands-page button,.commands-page select{min-height:38px;padding:7px 10px;border:1px solid #4b5961;background:#080e13;color:#fff}.panel{min-width:0;padding:16px;border:1px solid #35424a;background:#0e161d}.row small{grid-column:1/-1}.panel{--cols:155px 1.6fr 1.2fr 1fr 1fr}.panel.compact{--cols:155px 1.6fr 1.2fr 1fr}.detail{padding-top:16px}.detail dl{display:grid;grid-template-columns:120px minmax(0,1fr);gap:8px}.detail dd{margin:0;overflow-wrap:anywhere}.detail pre{overflow:auto;padding:10px;background:#080e13;color:#aeb8bc}.notice{padding:10px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584!important}
@media(max-width:850px){.commands-page>header{flex-direction:column}.detail dl{grid-template-columns:1fr}}
.commands-page,.commands-page>header,.commands-page>header>div,.panel,.row,.detail pre{box-sizing:border-box;min-width:0;max-width:100%}.row b,.row span{min-width:0;overflow-wrap:anywhere}.commands-page>header>div:last-child{flex-wrap:wrap}
</style>
