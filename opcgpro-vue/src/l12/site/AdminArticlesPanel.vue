<script setup lang="ts">
import PagedCollection from './PagedCollection.vue'
import AdminDrawer from './AdminDrawer.vue'
import { authState, platformState } from '@/l12/platform'
import { onBeforeRouteLeave } from 'vue-router'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { adminApi, hasPermission, type Article, type ArticleDraft, type ArticleRevision, type ModianImportBatchResult, type ModianImportPreview, type SiteCategory, type SiteContentKind, type SiteMedia } from '@/l12/platform'
import ArticleDocumentEditor from './ArticleDocumentEditor.vue'
import ArticleContentRenderer from './ArticleContentRenderer.vue'
import MediaUploadField from './MediaUploadField.vue'
import SiteMediaPicker from './SiteMediaPicker.vue'
import { loadSiteMediaReferences } from './siteMediaReferences'
import { parseArticleBody } from './articleBlocks'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import { useAdminRiskAction } from './useAdminRiskAction'

type EditableArticle = Partial<Article> & ArticleDraft

const props = withDefaults(defineProps<{ kind?: SiteContentKind }>(), { kind: 'news' })
const emit = defineEmits<{ notice: [value: string]; dirty: [value: boolean] }>()
const kindCopy = {
  news: { en: 'NEWSROOM', title: '资讯中心', singular: '资讯', summary: '摘要', body: '正文', link: '相关链接' },
  video: { en: 'VIDEO', title: '最新视频', singular: '视频', summary: '', body: '', link: '整卡跳转链接' },
  product: { en: 'PRODUCTS', title: '产品上新', singular: '商品', summary: '商品摘要', body: '商品说明', link: '商品详情链接' },
} as const
const copy = computed(() => kindCopy[props.kind])
const statuses = [
  { id: '', name: '全部状态' }, { id: 'draft', name: '草稿' }, { id: 'published', name: '已发布' },
  { id: 'scheduled', name: '定时发布' }, { id: 'withdrawn', name: '已停用' }, { id: 'archived', name: '已归档' },
]
const articles = ref<Article[]>([])
const categories = ref<SiteCategory[]>([])
const media = ref<SiteMedia[]>([])
const bodyMediaLoading = ref(false)
const bodyMediaError = ref('')
let bodyMediaGeneration = 0
let generation = 0
let session = 0
let revisionRead = 0
const extra = ref<'import'|'schedule'|'history'|''>('')
const historyLoading = ref(false)
const historyError = ref('')
const loadError = ref('')
const savedDraft = ref('')
const dirty = computed(() => !!selected.value && savedDraft.value !== JSON.stringify(selected.value))
const discard = ref(false)
let leave: ((ok: boolean) => void) | undefined
function decide(ok: boolean) {
  discard.value = false
  const callback = leave
  leave = undefined
  callback?.(ok)
}
onBeforeRouteLeave(() => {
  if (busy.value || riskBusy.value || modianBusy.value) return false
  if (!dirty.value) return true
  if (leave) return false
  discard.value = true
  return new Promise<boolean>(resolve => { leave = resolve })
})
function toList() {
  if (busy.value) return
  if (dirty.value) { discard.value = true; return }
  resetSelection()
}
function resetSelection() {
  revisionRead++
  bodyMediaGeneration++
  selected.value = null
  preview.value = false
  revisions.value = []
  extra.value = ''
  media.value = []
  discard.value = false
}
function closeTools() {
  revisionRead++
  historyLoading.value = false
  extra.value = ''
  revisions.value = []
}
onBeforeUnmount(() => { session++; previewGeneration++; generation++; revisionRead++; bodyMediaGeneration++; decide(false) })
const selected = ref<EditableArticle | null>(null)
watch(dirty, value => emit('dirty', value), { flush: 'sync' })
const revisions = ref<ArticleRevision[]>([])
const search = ref('')
const status = ref('')
const category = ref('')
const busy = ref(false)
const notice = ref('')
const preview = ref(false)
const modianBusy = ref(false)
const modianPreview = ref<ModianImportPreview | null>(null)
const modianResult = ref<ModianImportBatchResult | null>(null)
const modianCategoryId = ref('')
const modianSelectedIds = ref<string[]>([])
const modianReimportIds = ref<string[]>([])
const modianOverwriteIds = ref<string[]>([])
let previewGeneration = 0
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction(() => {
  previewGeneration++; modianBusy.value = false; modianPreview.value = null; modianSelectedIds.value = []
  modianReimportIds.value = []; modianOverwriteIds.value = []
})

const activeCategories = computed(() => categories.value.filter(item => item.active))
const selectedIsSaved = computed(() => Boolean(selected.value?.id))
const selectedPreview = computed(() => {
  const uploaded = media.value.find(item => item.id === selected.value?.mediaAssetId)
  return uploaded?.thumbnailUrl || selected.value?.coverUrl || ''
})
const statusLabel = (value?: string) => statuses.find(item => item.id === value)?.name || '未保存'

function emptyArticle(): EditableArticle {
  const first = activeCategories.value[0]
  return {
    title: '', summary: '', body: '', category: first?.name || '', categoryId: first?.id,
    coverUrl: '', mediaAssetId: '', link: '', slug: '', pinned: false, publishAt: '', videoAuthorName: '',
    kind: props.kind, sortOrder: 0,
  }
}
function dateTimeLocal(value?: string) {
  if (!value) return ''
  const date = new Date(value)
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
}
function selectArticle(article: Article) {
  selected.value = { ...article, publishAt: dateTimeLocal(article.publishAt) }
  void hydrateArticleMedia()
  preview.value = false
  savedDraft.value = JSON.stringify(selected.value)
  closeTools()
}
function createArticle() { bodyMediaGeneration++; bodyMediaLoading.value = false; bodyMediaError.value = ''; selected.value = emptyArticle(); savedDraft.value = JSON.stringify(selected.value); revisions.value = []; preview.value = false }
async function hydrateArticleMedia() {
  const draft = selected.value
  if (!draft) return
  const attempt = ++bodyMediaGeneration
  bodyMediaLoading.value = true; bodyMediaError.value = ''
  try {
    const ids = [draft.mediaAssetId || '', ...parseArticleBody(draft.body || '').blocks
      .flatMap(block => block.type === 'image' ? [block.mediaAssetId] : [])]
    const referenced = await loadSiteMediaReferences(ids)
    if (attempt === bodyMediaGeneration && selected.value === draft) media.value = referenced
  } catch (error) {
    if (attempt === bodyMediaGeneration && selected.value === draft)
      bodyMediaError.value = error instanceof Error ? error.message : '正文素材读取失败'
  } finally {
    if (attempt === bodyMediaGeneration && selected.value === draft) bodyMediaLoading.value = false
  }
}
function showNotice(value: string) { notice.value = value; emit('notice', value) }
function categoryChanged() {
  if (!selected.value) return
  const match = categories.value.find(item => item.id === selected.value?.categoryId)
  if (match) selected.value.category = match.name
}
function mediaUploaded(value: SiteMedia) {
  media.value = [value, ...media.value.filter(item => item.id !== value.id)]
  if (selected.value) selected.value.mediaAssetId = value.id
  if (bodyMediaLoading.value) void hydrateArticleMedia()
}
function inlineMediaUploaded(value: SiteMedia) {
  media.value = [value, ...media.value.filter(item => item.id !== value.id)]
}

async function load() {
  const read = ++generation
  loadError.value = ''
  busy.value = true
  if (!riskBusy.value) notice.value = ''
  try {
    const [items, nextCategories] = await Promise.all([
      adminApi.articles({ kind: props.kind, status: status.value, category: category.value, search: search.value.trim() }),
      adminApi.siteCategories(props.kind),
    ])
    if (read !== generation) return
    articles.value = items; categories.value = nextCategories
    if (!nextCategories.some(item => item.id === modianCategoryId.value && item.active))
      modianCategoryId.value = nextCategories.find(item => item.active)?.id || ''
  } catch (error) {
    if (read !== generation) return
    loadError.value = error instanceof Error ? error.message : `${copy.value.title}加载失败`
    showNotice(loadError.value)
  } finally { if (read === generation) busy.value = false }
}
async function save() {
  if (!selected.value || busy.value || !hasPermission('admin.content.draft')) return
  const before = selected.value
  const owner = session
  const categoryRow = categories.value.find(item => item.id === selected.value?.categoryId)
  if (!categoryRow) { showNotice('请选择后台分类管理中存在的分类'); return }
  busy.value = true; notice.value = ''
  try {
    const saved = await adminApi.saveArticle({
      ...selected.value, kind: props.kind, category: categoryRow.name, categoryId: categoryRow.id,
      summary: props.kind === 'video' ? '' : selected.value.summary,
      body: props.kind === 'video' ? '' : selected.value.body,
      coverUrl: '', publishAt: selected.value.publishAt ? new Date(selected.value.publishAt).toISOString() : undefined,
    })
    if (session !== owner || selected.value !== before) return
    selectArticle(saved)
    showNotice(`${copy.value.singular}草稿已保存，线上内容未改变`)
    await load()
  } catch (error) {
    if (owner !== session || selected.value !== before) return
    showNotice(error instanceof Error ? error.message : '稿件保存失败')
  } finally { if (session === owner) busy.value = false }
}
async function performMutation(action: 'publish' | 'withdraw' | 'archive' | 'restore') {
  if (!selected.value?.id) { showNotice('请先保存稿件'); return }
  const owner = session, before = selected.value
  busy.value = true; notice.value = ''
  try {
    const id = selected.value.id
    const updated = action === 'publish' ? await adminApi.publishArticle(id)
      : action === 'withdraw' ? await adminApi.withdrawArticle(id)
        : action === 'archive' ? await adminApi.archiveArticle(id) : await adminApi.restoreArticle(id)
    if (session !== owner || selected.value !== before || selected.value?.id !== id) return
    selectArticle(updated)
    showNotice(action === 'publish' ? (updated.status === 'scheduled' ? '已安排定时发布' : '已正式发布')
      : action === 'withdraw' ? '内容已停用' : action === 'archive' ? '稿件已归档' : '稿件已恢复为草稿')
    await load()
  } catch (error) {
    if (owner !== session || selected.value !== before) return
    showNotice(error instanceof Error ? error.message : '稿件状态更新失败'); throw error
  } finally { if (session === owner) busy.value = false }
}
function mutate(action: 'publish' | 'withdraw' | 'archive' | 'restore') {
  if (dirty.value || busy.value) { showNotice('请先保存当前修改再操作'); return }
  const permission = action === 'publish' || action === 'withdraw' ? 'admin.content.publish' : 'admin.content.draft'
  if (!hasPermission(permission)) { showNotice('当前账号没有执行此操作的权限'); return }
  if (!selected.value?.id) { showNotice('请先保存稿件'); return }
  const labels = { publish: '发布 / 安排发布', withdraw: '停用公开内容', archive: '归档稿件', restore: '恢复为草稿' }
  requestRiskAction({
    review: { id: selected.value.id }, allowed: () => hasPermission(permission) && !dirty.value,
    inputs: () => [selected.value, selected.value?.id, selected.value?.title, selected.value?.publishAt, selected.value?.status, props.kind],
    title: `确认${labels[action]}`,
    target: selected.value.title || '未命名稿件',
    impact: action === 'publish' ? (selected.value.publishAt && Date.parse(selected.value.publishAt) > Date.now() ? '计划公开时间（本地）' + selected.value.publishAt.replace('T', ' ') : '已保存的草稿将立即公开。') : action === 'withdraw' ? '公开入口会立即停止展示该内容。' : action === 'archive' ? '内容将退出公开展示并进入归档。' : '归档内容将恢复为可编辑草稿。',
    confirmLabel: labels[action], severity: action === 'restore' ? 'warning' : 'danger',
    run: () => performMutation(action),
  })
}
async function loadRevisions(id: string) {
  if (!id || id !== selected.value?.id) return
  const token = ++revisionRead
  extra.value = 'history'
  historyLoading.value = true
  historyError.value = ''
  revisions.value = []
  try {
    const result = await adminApi.articleRevisions(id)
    if (revisionRead === token && selected.value?.id === id) revisions.value = result
  } catch (error) {
    if (revisionRead === token) historyError.value = error instanceof Error ? error.message : '版本读取失败'
  } finally { if (revisionRead === token) historyLoading.value = false }
}
async function performRestoreRevision(revision: number) {
  if (!selected.value?.id) return
  const owner = session, before = selected.value
  busy.value = true
  try {
    const restored = await adminApi.restoreArticleRevision(selected.value.id, revision)
    if (session !== owner || selected.value !== before || selected.value?.id !== restored.id) return
    selectArticle(restored)
    showNotice(`版本 ${revision} 已恢复为草稿，尚未影响线上内容`)
    await load()
  } catch (error) {
    if (owner !== session || selected.value !== before) return
    showNotice(error instanceof Error ? error.message : '历史版本恢复失败'); throw error
  } finally { if (session === owner) busy.value = false }
}
function restoreRevision(revision: number) {
  if (dirty.value || !hasPermission('admin.content.draft') || !selected.value?.id || !revisions.value.some(row => row.revision === revision)) return
  requestRiskAction({
    review: { id: selected.value.id + ' / v' + revision }, allowed: () => hasPermission('admin.content.draft') && !dirty.value,
    inputs: () => [selected.value, selected.value?.id, revisions.value, props.kind],
    title: '确认恢复历史版本', target: `${selected.value.title || '未命名稿件'} · v${revision}`, impact: '该历史版本会复制成新的草稿；当前线上快照保持不变。', confirmLabel: '恢复为草稿', severity: 'warning', run: () => performRestoreRevision(revision) })
}

const modianStateLabel = (state: string) => ({
  new: '待导入', imported: '已导入', 'local-edited': '草稿有本地编辑', 'remote-changed': '来源有更新',
  'remote-changed-local-edited': '来源及本地草稿均有变化', 'check-failed': '变更检查失败',
}[state] || state)

async function previewModianUpdates(preserveResult = false) {
  const generation = ++previewGeneration
  modianBusy.value = true
  if (!preserveResult) modianResult.value = null
  try {
    const result = await adminApi.previewModianUpdates()
    if (generation !== previewGeneration) return
    modianPreview.value = result
    modianSelectedIds.value = result.items.filter(item => item.state === 'new').map(item => item.updateId)
    modianReimportIds.value = []
    modianOverwriteIds.value = []
    if (!preserveResult) showNotice(`已检查 ${result.total} 条固定项目更新；默认仅选择尚未导入的条目`)
  } catch (error) { if (generation === previewGeneration) showNotice(error instanceof Error ? error.message : '项目更新检查失败') }
  finally { if (generation === previewGeneration) modianBusy.value = false }
}

function selectAllNewModianUpdates() {
  modianSelectedIds.value = modianPreview.value?.items.filter(item => item.state === 'new').map(item => item.updateId) || []
  modianReimportIds.value = []
  modianOverwriteIds.value = []
}

async function performImportModianUpdates(reimport: string[], overwrite: string[]) {
  const operation = ++previewGeneration
  modianBusy.value = true; modianResult.value = null
  try {
    const key = globalThis.crypto?.randomUUID?.() ?? `modian-${Date.now()}-${Math.random().toString(16).slice(2)}`
    const result = await adminApi.importModianUpdates({
      updateIds: modianSelectedIds.value, categoryId: modianCategoryId.value,
      reimportUpdateIds: reimport, overwriteLocalChangesIds: overwrite,
    }, key)
    if (operation !== previewGeneration) return
    modianResult.value = result
    showNotice(`草稿同步完成：新建 ${result.created}，更新 ${result.updated}，未变化 ${result.unchanged}，需显式重导 ${result.needsReimport}，冲突 ${result.conflicted}，失败 ${result.failed}；没有自动发布`)
    await load()
    if (operation === previewGeneration) await previewModianUpdates(true)
  } catch (error) {
    if (operation !== previewGeneration) return
    showNotice(error instanceof Error ? error.message : '项目更新同步失败'); throw error
  } finally { if (operation === previewGeneration) modianBusy.value = false }
}
function importModianUpdates() {
  if (!hasPermission('admin.content.draft')) return
  if (!modianCategoryId.value) { showNotice('请先选择导入草稿使用的资讯分类'); return }
  if (!modianSelectedIds.value.length) { showNotice('请至少选择一条项目更新'); return }
  const reimport = modianReimportIds.value.filter(id => modianSelectedIds.value.includes(id))
  const overwrite = modianOverwriteIds.value.filter(id => reimport.includes(id))
  requestRiskAction({
    review: { id: modianSelectedIds.value.join('、'), preview: true }, allowed: () => !!modianPreview.value && hasPermission('admin.content.draft'),
    inputs: () => [modianPreview.value, modianCategoryId.value, ...modianSelectedIds.value, ...modianReimportIds.value, ...modianOverwriteIds.value],
    title: overwrite.length ? '确认覆盖本地草稿' : '确认同步项目更新', target: `${modianSelectedIds.value.length} 条项目更新`, impact: overwrite.length ? `其中 ${overwrite.length} 条会覆盖本地草稿编辑；已发布快照保持不变。` : reimport.length ? `其中 ${reimport.length} 条会按来源变化重新导入；不会自动发布。` : '所选条目会生成本站草稿；不会自动发布。', confirmLabel: overwrite.length ? '覆盖并同步' : '同步为草稿', severity: overwrite.length ? 'danger' : 'warning', run: () => performImportModianUpdates(reimport, overwrite) })
}

watch([() => props.kind, () => platformState.account?.id, () => platformState.account?.permissionVersion,
  () => platformState.account?.role, () => platformState.account?.permissions?.join(),
  () => platformState.token, () => authState.verified], () => {
  session++
  busy.value = modianBusy.value = false
  notice.value = loadError.value = historyError.value = ''
  generation++
  previewGeneration++
  resetSelection()
  modianResult.value = modianPreview.value = null
  modianSelectedIds.value = modianReimportIds.value = modianOverwriteIds.value = []
  articles.value = []; categories.value = []
  status.value = category.value = search.value = ''
  if (authState.verified) void load()
}, {flush:'sync'})
onMounted(load)
</script>

<template>
  <section class="article-workbench">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header class="article-page-head">
      <div><h2>{{ copy.title }}<small v-if="!selected"> · {{ articles.length }} 篇</small></h2></div>
      <button v-if="selected" :disabled="busy" @click="toList">返回稿件列表</button>
      <button v-if="!selected && props.kind === 'news' && hasPermission('admin.content.draft')" :disabled="busy" @click="extra = 'import'">导入项目更新</button>
      <button v-if="!selected && hasPermission('admin.content.draft')" :disabled="busy" class="new-button" @click="createArticle">＋ 新建{{ copy.singular }}</button>
    </header>
    <AdminDrawer v-if="extra === 'import'" title="导入资讯草稿" :busy="modianBusy" @close="closeTools">
    <section v-if="props.kind === 'news' && hasPermission('admin.content.draft')" class="modian-import-panel" data-ui-contract="modian-draft-import">
      <header>
        <div><b>固定项目更新导入</b><small>先检查并选择条目，再生成本站资讯草稿。正文图片会复制进素材库并自动生成 16:9 封面；绝不自动发布，也不附加来源链接。</small></div>
        <button :disabled="modianBusy" @click="previewModianUpdates()">{{ modianBusy ? '处理中…' : '检查项目更新' }}</button>
      </header>
      <div class="modian-import-controls">
        <label>草稿分类<select v-model="modianCategoryId"><option v-for="item in activeCategories" :key="item.id" :value="item.id">{{ item.name }}</option></select></label>
        <button v-if="modianPreview" :disabled="modianBusy" @click="selectAllNewModianUpdates">仅选择全部新增</button>
        <button v-if="modianPreview" class="modian-import-run" :disabled="modianBusy || !modianSelectedIds.length" @click="importModianUpdates">同步所选为草稿</button>
      </div>
      <div v-if="modianPreview" class="modian-update-list">
        <PagedCollection :items="modianPreview.items" v-slot="{ items: paged11264 }"><article v-for="item in paged11264" :key="item.updateId" class="modian-update-row" :data-state="item.state">
          <input v-model="modianSelectedIds" type="checkbox" :value="item.updateId" :disabled="item.state === 'check-failed'" :aria-labelledby="`modian-title-${item.updateId}`">
          <span :id="`modian-title-${item.updateId}`"><b>{{ item.title }}</b><small>第 {{ item.sequence || '—' }} 次更新 · {{ new Date(item.originalPublishedAt).toLocaleString() }} · {{ modianStateLabel(item.state) }}</small><em v-if="item.checkMessage">{{ item.checkMessage }}</em></span>
          <label v-if="item.state === 'remote-changed' || item.state === 'remote-changed-local-edited'" class="modian-explicit"><input v-model="modianReimportIds" type="checkbox" :value="item.updateId">允许重导</label>
          <label v-if="item.state === 'remote-changed-local-edited'" class="modian-explicit danger"><input v-model="modianOverwriteIds" type="checkbox" :value="item.updateId" :disabled="!modianReimportIds.includes(item.updateId)">覆盖本地草稿</label>
        </article></PagedCollection>
      </div>
      <div v-if="modianResult" class="modian-result-list"><PagedCollection :items="modianResult.items.filter(row => row.status !== 'unchanged')" :page-size="5" v-slot="{ items: nestedPage }"><p v-for="item in nestedPage" :key="item.updateId"><b>{{ item.status }}</b> {{ item.message }}<small v-if="item.warnings?.length">{{ item.warnings.join('；') }}</small></p></PagedCollection></div>
    </section>
    </AdminDrawer>
    <p v-if="loadError" role="alert">{{ loadError }} <button @click="load">重试</button></p>
    <div class="article-layout">
      <aside v-show="!selected" class="article-list">
        <div class="article-filters">
          <input v-model="search" :placeholder="props.kind === 'video' ? '搜索标题或作者名' : '搜索标题、摘要或正文'" @keyup.enter="load">
          <select v-model="status" @change="load"><option v-for="item in statuses" :key="item.id" :value="item.id">{{ item.name }}</option></select>
          <select v-model="category" @change="load"><option value="">全部分类</option><option v-for="item in categories" :key="item.id" :value="item.id">{{ item.name }}{{ item.active ? '' : '（停用）' }}</option></select>
          <button @click="load">刷新</button>
        </div>
        <PagedCollection :items="articles" :page-size="10" v-slot="{ items: paged13295 }"><button v-for="article in paged13295" :key="article.id" class="article-list-row" :class="{ active: selected?.id === article.id }" :disabled="busy || !!loadError" @click="selectArticle(article)">
          <img v-if="article.coverUrl" :src="article.coverUrl" :alt="article.title"><span v-else class="empty-cover">无封面</span>
          <span><b>{{ article.title || '未命名稿件' }}</b><small>{{ article.category || '未分类' }} · v{{ article.revision }}</small></span>
          <span><b>{{ statusLabel(article.status) }}</b><em v-if="article.hasUnpublishedChanges">有未发布修改</em></span>
          <time>{{ article.publishAt ? (article.status === 'scheduled' ? '计划公开 ' : '发布时间 ') + new Date(article.publishAt).toLocaleString() : '尚未设置发布时间' }}</time>
        </button></PagedCollection>
        <div v-if="!loadError && !articles.length" class="article-empty">{{ busy ? '正在加载…' : `暂无${copy.singular}稿件` }}</div>
      </aside>

      <main v-if="selected" class="article-editor">
        <fieldset :disabled="busy" class="editor-body">
          <header class="editor-head"><div><small>{{ selected.id ? selected.id : 'NEW DRAFT' }}</small><h3>{{ selected.title || `未命名${copy.singular}` }}</h3></div><span :data-status="selected.status || 'draft'">{{ statusLabel(selected.status) }}</span></header>
          <div class="editor-grid">
            <label class="wide">标题<input v-model="selected.title" maxlength="180"></label>
            <label>动态分类<select v-model="selected.categoryId" @change="categoryChanged"><option v-for="item in categories" :key="item.id" :value="item.id" :disabled="!item.active">{{ item.name }}{{ item.active ? '' : '（已停用）' }}</option></select></label>
            <label v-if="props.kind !== 'video'">链接标识<input v-model="selected.slug" maxlength="100" placeholder="留空自动生成"></label>
            <button type="button" @click="extra = 'schedule'">发布时间 · {{ selected.publishAt?.replace('T',' ') || '发布时立即公开' }}</button>
            <label v-if="props.kind === 'video'" class="wide">作者名（新视频发布必填）<input v-model="selected.videoAuthorName" maxlength="80" placeholder="视频作者或频道名"><small>最多 80 字符，不接受换行或控制字符；旧视频可保留为空。</small></label>
            <label v-if="props.kind !== 'video'" class="wide">{{ copy.summary }}<textarea v-model="selected.summary" rows="3" maxlength="600"></textarea></label>
            <p v-if="props.kind === 'news' && (bodyMediaLoading || bodyMediaError)" role="status">{{ bodyMediaLoading ? '正在读取正文素材…' : bodyMediaError }} <button v-if="bodyMediaError" type="button" @click="hydrateArticleMedia">重试</button></p><ArticleDocumentEditor v-if="props.kind === 'news' && !bodyMediaLoading && !bodyMediaError" v-model="selected.body" :media="media" @media-uploaded="inlineMediaUploaded" @notice="showNotice"/>
            <label v-else-if="props.kind === 'product'" class="wide">{{ copy.body }}<textarea v-model="selected.body" rows="12" maxlength="100000"></textarea></label>
            <label class="wide">{{ copy.link }}<input v-model="selected.link" maxlength="2000" :placeholder="props.kind === 'video' ? '必填：站内 /path 或 https://；前台整卡直接跳转' : '站内 /path 或 https://' "></label>
            <label v-if="props.kind !== 'video'" class="check"><input v-model="selected.pinned" type="checkbox"> 首页置顶</label>
            <label v-else class="check"><input v-model="selected.pinned" type="checkbox"> 置顶视频</label>
          </div>

          <section class="cover-manager">
            <header><div><b>{{ props.kind === 'product' ? '商品图' : '封面素材' }}</b><small>禁止粘贴图片地址；选择已上传素材或上传新原图。视频/商品发布时封面必填。</small></div><SiteMediaPicker v-model="selected.mediaAssetId" :kind="props.kind" :selected-media="media.find(item => item.id === selected?.mediaAssetId)" @selected="mediaUploaded"/></header>
            <MediaUploadField v-model="selected.mediaAssetId" :kind="props.kind" :preview-url="selectedPreview" :initial-alt="selected.title" @uploaded="mediaUploaded" @notice="showNotice"/>
          </section>

          <div class="editor-actions">
            <span v-if="dirty">有未保存修改</span>
            <button v-if="hasPermission('admin.content.draft')" :disabled="busy" @click="save">保存草稿</button>
            <button :class="{ active: preview }" @click="preview = !preview">{{ preview ? '关闭预览' : '预览' }}</button>
            <button v-if="selectedIsSaved && hasPermission('admin.content.publish')" class="publish" :disabled="busy || dirty" @click="mutate('publish')">发布 / 安排发布</button>
            <button v-if="selectedIsSaved && hasPermission('admin.content.publish') && (selected.status === 'published' || selected.status === 'scheduled')" class="withdraw" :disabled="busy || dirty" @click="mutate('withdraw')">停用</button>
            <button v-if="selectedIsSaved && hasPermission('admin.content.draft') && selected.status === 'archived'" :disabled="busy || dirty" @click="mutate('restore')">恢复草稿</button>
            <button v-else-if="selectedIsSaved && hasPermission('admin.content.draft')" class="archive" :disabled="busy || dirty" @click="mutate('archive')">归档</button>
          </div>
          <article v-if="preview" class="article-preview"><img v-if="selectedPreview" :src="selectedPreview" :alt="selected.title"><small>{{ selected.category }} · {{ selected.publishAt ? new Date(selected.publishAt).toLocaleString() : '发布时立即公开' }}</small><h2>{{ selected.title || '未填写标题' }}</h2><b v-if="props.kind === 'video' && selected.videoAuthorName" class="video-author">作者：{{ selected.videoAuthorName }}</b><p v-if="props.kind !== 'video'">{{ selected.summary }}</p><ArticleContentRenderer v-if="props.kind === 'news'" :body="selected.body" :media="media"/><div v-else-if="props.kind === 'product'">{{ selected.body }}</div><a v-if="selected.link" :href="selected.link">{{ props.kind === 'video' ? '点击视频卡片将直接跳转到此链接' : '相关链接' }}</a></article>
          <p v-if="notice" class="article-notice">{{ notice }}</p>
          <button v-if="selected.id" @click="loadRevisions(selected.id)">历史版本与恢复</button>
        </fieldset>
      </main>
    </div>
    <AdminDrawer v-if="extra === 'schedule' && selected" title="发布时间" @close="closeTools">
      <label class="extra">按当前设备时间安排公开
        <input v-model="selected.publishAt" type="datetime-local">
        <small>留空或过去时间会在正式发布时立即公开。未来时间到点自动公开。公开排序只使用置顶与此时间，若相同则按编号排序。修改后需保存草稿并确认发布。</small>
        <button @click="closeTools">返回草稿</button>
      </label>
    </AdminDrawer>
    <AdminDrawer v-if="extra === 'history' && selected?.id" title="历史版本与恢复" @close="closeTools">
      <div class="extra">
        <p>{{ selected.title }} · v{{ selected.revision }}</p>
        <span v-if="historyLoading" role="status">正在读取…</span>
        <p v-else-if="historyError" role="alert">{{ historyError }} <button @click="loadRevisions(selected.id)">重试</button></p>
        <p v-else-if="!revisions.length">暂无历史版本。</p>
        <p v-if="dirty">保存草稿后才可恢复历史版本。</p>
        <PagedCollection :items="revisions" v-slot="{ items }">
          <article v-for="revision in items" :key="revision.revision">
            <b>v{{ revision.revision }} · {{ revision.title }} · {{ revision.action }}</b>
            <p>{{ revision.actor }} · {{ new Date(revision.createdAt).toLocaleString() }}</p>
            <button v-if="hasPermission('admin.content.draft')" :disabled="dirty || busy" @click="restoreRevision(revision.revision)">恢复为草稿</button>
          </article>
        </PagedCollection>
      </div>
    </AdminDrawer>
    <AdminDrawer v-if="discard" title="放弃未保存的修改？" @close="decide(false)">
      <div class="extra"><p>草稿有未保存的修改，放弃后无法找回。</p>
        <button @click="decide(false)">继续编辑</button>
        <button @click="decide(true); resetSelection()">放弃修改</button>
      </div>
    </AdminDrawer>
  </section>
</template>

<style scoped>
.article-workbench{min-width:0;font-size:14px;line-height:1.55}.article-page-head{display:flex;align-items:flex-end;justify-content:space-between;gap:24px;margin-bottom:18px;padding:26px 28px;border:1px solid #35424a;background:#101821}.article-page-head small{color:#55c6cd;font:900 14px monospace;letter-spacing:.18em}.article-page-head h2{margin:7px 0;font-size:28px}.article-page-head p{margin:0;color:#9aa5a9;font-size:14px;line-height:1.65}.new-button,.article-filters button,.editor-actions button,.revision-list button,.modian-import-panel button{min-height:42px;padding:10px 15px;border:1px solid #4d5b63;background:#0a1117;color:#fff;font-size:14px;font-weight:900}.new-button{border-color:#d5b65e!important;color:#efd37b!important}.modian-import-panel{margin-bottom:18px;padding:20px;border:1px solid #3b5960;background:#0c171d}.modian-import-panel>header{display:flex;align-items:center;justify-content:space-between;gap:18px}.modian-import-panel>header div{display:grid;gap:5px}.modian-import-panel>header small{color:#9aa8ad}.modian-import-controls{display:flex;align-items:end;gap:10px;margin-top:16px}.modian-import-controls label{display:grid;min-width:240px;gap:6px;font-weight:900}.modian-import-controls select{min-height:42px;padding:8px;border:1px solid #48565e;background:#070d12;color:#fff}.modian-import-run{border-color:#2f785e!important;color:#7fe0b9!important}.modian-update-list{max-height:420px;margin-top:14px;overflow:auto;border:1px solid #344149}.modian-update-row{display:grid;grid-template-columns:auto minmax(0,1fr) auto auto;align-items:center;gap:12px;padding:12px;border-bottom:1px solid #2d3940}.modian-update-row>span{display:grid;min-width:0;gap:3px}.modian-update-row>span>b{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.modian-update-row small{color:#8e9ba0}.modian-update-row em{color:#ef8994;font-style:normal}.modian-update-row[data-state^="remote-changed"]{background:#221d0d}.modian-explicit{display:flex;align-items:center;gap:5px;color:#e2c36c;font-weight:900}.modian-explicit.danger{color:#ef8994}.modian-result-list{margin-top:12px}.modian-result-list p{display:flex;gap:8px;margin:5px 0;color:#b9c3c6}.modian-result-list small{color:#d8bd70}.article-layout{display:grid;grid-template-columns:minmax(320px,.72fr) minmax(620px,1.6fr);min-height:700px;border:1px solid #35424a;background:#0d151c}.article-list{border-right:1px solid #35424a}.article-filters{display:grid;grid-template-columns:1fr 1fr;gap:11px;padding:18px;border-bottom:1px solid #35424a}.article-filters input{grid-column:1/-1}.article-filters input,.article-filters select,.cover-manager select,.editor-grid input,.editor-grid select,.editor-grid textarea{box-sizing:border-box;width:100%;min-height:42px;padding:10px 12px;border:1px solid #48565e;background:#070d12;color:#fff;font-size:14px}.article-list-row{display:grid;width:100%;grid-template-columns:92px 1fr;gap:14px;padding:16px;border:0;border-bottom:1px solid #2d3940;background:transparent;color:#fff;font-size:14px;text-align:left}.article-list-row:hover,.article-list-row.active{background:#172229}.article-list-row.active{box-shadow:inset 3px 0 #d4b55d}.article-list-row>img{width:92px;height:69px;object-fit:cover}.article-list-row>span{display:flex;min-width:0;flex-direction:column;gap:6px}.article-list-row small,.article-list-row time{color:#8e9ba0;font-size:14px}.article-list-row b{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.article-list-row em{color:#e2c36c;font-size:14px;font-style:normal}.article-editor{min-width:0;padding:28px}.editor-head,.cover-manager>header{display:flex;align-items:center;justify-content:space-between;gap:18px;padding-bottom:16px;border-bottom:1px solid #344149}.editor-head small{color:#54c5cc;font:900 14px monospace}.editor-head h3{margin:7px 0;font-size:21px}.editor-head>span{padding:7px 11px;border:1px solid #59656c;color:#aeb6b9;font-size:14px;font-weight:900}.editor-head>span[data-status="published"]{border-color:#2f745a;color:#7edfb4}.editor-head>span[data-status="scheduled"]{border-color:#8a6b30;color:#e8cd7a}.editor-grid{display:grid;grid-template-columns:1fr 1fr;gap:18px;margin-top:22px}.editor-grid label{display:grid;align-content:start;gap:8px;color:#c2c9cb;font-size:14px;font-weight:900}.editor-grid label>small{color:#8f9ba0;font-size:14px;font-weight:500;line-height:1.55}.editor-grid .wide{grid-column:1/-1}.editor-grid textarea{resize:vertical;line-height:1.7}.editor-grid .check{display:flex;align-items:center;gap:8px}.editor-grid .check input{width:auto;min-height:auto}.cover-manager{margin-top:22px;padding:18px;border:1px solid #3a4850;background:#0a1117}.cover-manager>header{margin-bottom:16px}.cover-manager>header div{display:flex;flex-direction:column;gap:5px}.cover-manager>header b{font-size:15px}.cover-manager>header small{color:#939fa4;font-size:14px;line-height:1.5}.cover-manager>header select{width:min(430px,52%)}.editor-actions{display:flex;flex-wrap:wrap;gap:10px;margin-top:22px}.editor-actions .publish{border-color:#2f785e;background:#0d251c;color:#7fe0b9}.editor-actions .withdraw,.editor-actions .archive{border-color:#84424b;background:#291116;color:#ef8994}.article-preview{margin-top:22px;padding:clamp(24px,4vw,48px);border:1px solid #6d5b2c;background:#f1ecdc;color:#1d2426}.article-preview>img{width:100%;max-height:420px;object-fit:cover}.article-preview small{display:block;margin-top:15px;color:#9b2632;font-size:14px}.article-preview p{color:#62686a}.article-preview>div{white-space:pre-wrap;line-height:1.8}.article-preview>a{display:inline-block;margin-top:16px;color:#217c85}.video-author{display:block;margin:8px 0;color:#667174}.article-notice{padding:12px 14px;border-left:3px solid #d2b35f;background:#261e0c;color:#edd37b!important;font-size:14px}.revision-list{margin-top:22px}.revision-list summary{cursor:pointer;color:#d9bd69;font-size:14px;font-weight:900}.revision-list article{display:flex;align-items:center;justify-content:space-between;padding:12px;border-bottom:1px solid #303c43}.revision-list span{display:flex;flex-direction:column;gap:4px}.revision-list small{color:#8d999e;font-size:14px}.article-empty{padding:42px;color:#8c999f;font-size:14px;text-align:center}.editor-empty{display:grid;min-height:500px;place-items:center}@media(max-width:1180px){.article-layout{grid-template-columns:1fr}.article-list{max-height:420px;overflow:auto;border-right:0;border-bottom:1px solid #35424a}.modian-update-row{grid-template-columns:auto minmax(0,1fr)}}@media(max-width:700px){.article-page-head,.modian-import-panel>header,.modian-import-controls{align-items:stretch;flex-direction:column}.editor-grid{grid-template-columns:1fr}.editor-grid .wide{grid-column:auto}.cover-manager>header{align-items:stretch;flex-direction:column}.cover-manager>header select{width:100%}.article-editor{padding:16px}}
.article-workbench .article-layout{display:block;min-height:0}
.article-workbench .article-list{max-height:none;overflow:visible}
.article-workbench .article-page-head{padding:14px 18px;flex-wrap:wrap;gap:10px}
.article-workbench .article-page-head>div{flex:1 1 auto}
.article-workbench .article-page-head{padding:8px 12px;margin-bottom:0;align-items:center}
.article-workbench .article-page-head h2{font-size:17px;margin:0}
.article-workbench .article-page-head small{display:inline;font:inherit;font-size:13px;letter-spacing:normal;color:#aec6d9}
.article-workbench .article-filters{padding:10px 12px;gap:8px}
.article-workbench .article-filters input{grid-column:auto;min-width:0}
.article-workbench .article-list-row{padding-block:6px}
.article-workbench .article-list-row span{gap:2px;min-width:0}
.article-workbench .article-list-row span b{margin:0}
@media(max-width:760px){
  .article-workbench .article-page-head{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px}
  .article-workbench .article-page-head>div{grid-column:1/-1}
  .article-workbench .article-page-head button{width:auto;padding:7px 8px;font-size:13px}
  .article-workbench .article-list .article-filters{grid-template-columns:repeat(2,minmax(0,1fr))}
  .article-workbench .article-filters input,.article-workbench .article-filters button{grid-column:1/-1}
  .article-workbench .article-filters select{min-width:0}
}
.article-workbench .article-list-row{grid-template-columns:72px minmax(0,1.8fr) minmax(110px,1fr) minmax(160px,1fr);padding:9px 14px;align-items:center;overflow-wrap:anywhere}
.article-workbench .article-list-row img{width:72px;height:42px;object-fit:cover}
.empty-cover,.article-list-row time{color:#adbfcc;font-size:13px}
.extra,.extra article{display:grid;gap:10px;overflow-wrap:anywhere;min-width:0}
.extra article{padding:12px 0;border-top:1px solid #405664}
.extra :is(input,button),.article-workbench .article-page-head button,.article-editor button{max-width:100%;min-width:0;border-radius:6px;color:#e2eff8;background:#163149;padding:9px 12px;border:1px solid #4c6c80;font:inherit}
.extra button:disabled,.article-editor button:disabled{opacity:.55}
.editor-body{padding:0;border:0;margin:0;min-width:0}
.article-workbench .modian-import-panel{min-width:0;padding:8px}
.article-workbench .modian-import-controls,.article-workbench .modian-import-panel header{display:flex;flex-wrap:wrap;gap:8px}
.article-workbench .modian-update-row{grid-template-columns:24px minmax(0,1fr);overflow-wrap:anywhere}
@media(min-width:860px){.article-workbench .article-filters{grid-template-columns:minmax(0,2fr) 1fr 1fr auto}}
@media(max-width:760px){.article-workbench .article-list-row{grid-template-columns:52px minmax(0,1fr);gap:6px}.article-workbench .article-list-row img{width:52px;height:36px}.article-list-row span:last-of-type,.article-list-row time{grid-column:2}.article-workbench .article-filters{grid-template-columns:minmax(0,1fr)}}
</style>
