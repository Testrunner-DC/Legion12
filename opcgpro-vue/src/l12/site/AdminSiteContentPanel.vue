<script setup lang="ts">
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import PagedCollection from './PagedCollection.vue'
import AdminDrawer from './AdminDrawer.vue'
import type { ContentPreviewItem } from '@/l12/platform'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { adminApi, hasPermission, type Article, type ContentBatch, type ContentEntry, type SiteCategory, type SiteContentKind, type SiteMedia, type SiteMediaKind } from '@/l12/platform'
import AdminArticlesPanel from './AdminArticlesPanel.vue'
import MediaUploadField from './MediaUploadField.vue'
import SiteMediaPicker from './SiteMediaPicker.vue'
import { loadSiteMediaReferences } from './siteMediaReferences'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import { useAdminRiskAction } from './useAdminRiskAction'
import { useActionGate } from '../useActionGate'
import { createHomeHeroSlide, createHomeNotice, defaultHomeComposition, defaultSiteLegal, homeCompositionKey, parseHomeComposition, parseSiteLegal, serializeHomeComposition, serializeSiteLegal, siteLegalKey, type HomeComposition, type HomeNotice, type SiteLegalContent } from './homeContent'

type SiteSection = 'media' | 'hero' | 'notices' | 'home-news' | 'home-product' | 'home-video' | 'news' | 'video' | 'product' | 'categories' | 'legal'
const emit = defineEmits<{ notice: [value: string] }>()
const section = ref<SiteSection>('media')
const composition = reactive<HomeComposition>(defaultHomeComposition())
const legal = reactive<SiteLegalContent>(defaultSiteLegal())
const ruleNotice = ref('')
const draftGeneration = ref(0)
watch([composition, legal, ruleNotice], () => { draftGeneration.value++ }, { deep: true, flush: 'sync' })
const contentEntries = reactive<Record<string, ContentEntry | undefined>>({})
const contentBatches = ref<ContentBatch[]>([])
const media = ref<SiteMedia[]>([])
const mediaKind = ref<SiteMediaKind>('hero')
const mediaSearch = ref('')
const mediaAppliedSearch = ref('')
const mediaPage = ref(1)
const mediaTotal = ref(0)
const mediaHasMore = ref(false)
const mediaPageBusy = ref(false)
const mediaError = ref('')
const mediaPageItems = ref<SiteMedia[]>([])
let mediaReadGeneration = 0
const categories = ref<SiteCategory[]>([])
const publishedNews = ref<Article[]>([])
const categoryKind = ref<SiteContentKind>('news')
const categoryMigration = reactive<Record<string, string>>({})
const newCategory = reactive({ name: '', slug: '', active: true })
const busy = ref(false)
const { pending: mutationBusy, run: runMutation } = useActionGate()
const canDraft = computed(() => hasPermission('admin.content.draft'))
const canPublish = computed(() => hasPermission('admin.content.publish'))
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction()

const sections: { id: SiteSection; label: string }[] = [
  { id: 'media', label: '素材库' }, { id: 'hero', label: '轮播图' }, { id: 'notices', label: '通知按钮' },
  { id: 'home-news', label: '资讯区外观' }, { id: 'news', label: '资讯稿件' },
  { id: 'home-product', label: '产品区外观' }, { id: 'product', label: '产品稿件' },
  { id: 'home-video', label: '视频区外观' }, { id: 'video', label: '视频稿件' },
  { id: 'categories', label: '分类管理' }, { id: 'legal', label: '页尾与法务' },
]
const mediaByKind = computed(() => mediaPageItems.value.filter(item => item.kind === mediaKind.value))
const categoriesByKind = computed(() => categories.value.filter(item => item.kind === categoryKind.value)
  .sort((left, right) => left.sortOrder - right.sortOrder))

const homeParts: SiteSection[] = ['hero', 'notices', 'home-news', 'home-product', 'home-video']
const articleParts: SiteSection[] = ['news', 'video', 'product']
const areas: { first: SiteSection; title: string; parts: SiteSection[] }[] = [
  { first: 'hero', title: '首页编排', parts: homeParts },
  { first: 'news', title: '稿件', parts: articleParts },
  { first: 'categories', title: '分类', parts: ['categories'] },
  { first: 'media', title: '素材库', parts: ['media'] },
  { first: 'legal', title: '页尾与法务', parts: ['legal'] },
]
const area = computed(() => areas.find(row => row.parts.includes(section.value))!)
const subnav = computed(() => sections.filter(row => area.value.parts.includes(row.id)))
const labels: Record<string, string> = { [homeCompositionKey]: '首页编排', [siteLegalKey]: '页尾与法务', 'rules.notice': '规则公告' }
const scopeKeys = computed(() => section.value === 'legal' ? [siteLegalKey, 'rules.notice']
  : homeParts.includes(section.value) ? [homeCompositionKey] : [])
const mediaNames: Record<SiteMediaKind, string> = {
  hero: '首页轮播', news: '资讯封面', article: '正文图片', video: '视频封面', product: '商品图', rule: '规则图片', 'card-art': '卡图',
}
const asset = ref<SiteMedia>()
const editing = ref<SiteCategory>()
const panel = ref<'history'|'preview'|'upload'|''>('')
const pendingHistory = ref(false)
const historyError = ref('')
const changes = ref<ContentPreviewItem[]>([])
const relevantBatches = computed(() => contentBatches.value.filter(batch =>
  batch.items.some(item => scopeKeys.value.includes(item.key))))
const articleDirty = ref(false)
const leaveTo = ref<SiteSection>()
function navigate(to: SiteSection) {
  if (section.value === to || mutationBusy.value || busy.value) return
  if (articleDirty.value) { leaveTo.value = to; return }
  section.value = to
}
function leaveArticle() {
  articleDirty.value = false
  if (leaveTo.value) section.value = leaveTo.value
  leaveTo.value = undefined
}
let historyRequest = 0
const historyDetails = ref<Record<string, 'loading' | 'error' | ContentBatch>>({})
async function showBatch(batch: ContentBatch, event: Event) {
  if (!(event.currentTarget as HTMLDetailsElement).open) return
  const details = historyDetails.value
  const id = batch.id
  if (details[id] && details[id] !== 'error') return
  details[id] = 'loading'
  try {
    const rows = await adminApi.contentBatches({ batchId: id })
    details[id] = rows.find(row => row.id === id) ?? 'error'
  } catch {
    details[id] = 'error'
  }
}
function batchItems(batch: ContentBatch) {
  return batch.items.map(item => ({ ...item, detail: batchDetail(batch.id, item.key) }))
}
function batchDetail(id: string, key: string) {
  const detail = historyDetails.value[id]
  return typeof detail === 'object' ? detail.items.find(item => item.key === key) : undefined
}
function dismiss() {
  historyRequest++
  panel.value = ''
  changes.value = []
  contentBatches.value = []
  historyDetails.value = {}
  asset.value = editing.value = undefined
  pendingHistory.value = false
}
watch(section, dismiss)
watch(draftGeneration, () => { if (panel.value === 'preview') dismiss() })
async function history() {
  const id = ++historyRequest
  historyDetails.value = {}
  panel.value = 'history'
  historyError.value = ''
  pendingHistory.value = true
  try {
    const result = await adminApi.contentBatches({ summaryOnly: true })
    if (id === historyRequest) contentBatches.value = result
  } catch (error) {
    if (id === historyRequest) historyError.value = error instanceof Error ? error.message : '批次读取失败'
  } finally { if (id === historyRequest) pendingHistory.value = false }
}
const ownKinds = computed(() => categoriesByKind.value.filter(row => row.id !== editing.value?.id && row.active))
function editCategory(item: SiteCategory) {
  categoryMigration[item.id] = ''
  editing.value = { ...item }
}
const categoryDirty = computed(() => !!editing.value && JSON.stringify(editing.value) !==
  JSON.stringify(categories.value.find(row => row.id === editing.value?.id)))
function changedKeys(before: string, after: string) {
  if (before === after) return '无变化'
  try {
    const a = JSON.parse(before || '{}'), b = JSON.parse(after || '{}')
    const fields = new Set([...Object.keys(a), ...Object.keys(b)])
    const names: Record<string, string> = { heroSlides: '轮播', notices: '通知', news: '资讯区', product: '产品区', video: '视频区' }
    const diff = [...fields].filter(k => JSON.stringify(a[k]) !== JSON.stringify(b[k]))
    return diff.map(k => names[k] || k).join('、') || '格式变化'
  } catch { return '正文变化' }
}
function contentText(value: string) {
  try { return JSON.stringify(JSON.parse(value), null, 2) } catch { return value || '（空）' }
}

function showNotice(message: string) { emit('notice', message) }
function move<T>(items: T[], index: number, direction: -1 | 1) {
  const target = index + direction
  if (target < 0 || target >= items.length) return
  const [item] = items.splice(index, 1)
  if (item !== undefined) items.splice(target, 0, item)
}
function addSlide() { composition.heroSlides.push(createHomeHeroSlide()) }
function removeSlide(index: number) { composition.heroSlides.splice(index, 1) }
function longestHeroLine(value: string) {
  return Math.max(0, ...value.replace(/\r\n?/g, '\n').split('\n').map(line => Array.from(line).length))
}
function heroLineTooLong(value: string, recommended: number) { return longestHeroLine(value) > recommended }
function heroLineHint(value: string, recommended: number, multiline = false) {
  const current = longestHeroLine(value)
  return `${multiline ? '可按回车手动分行；' : ''}移动端建议每行不超过 ${recommended} 个全角字符；当前最长 ${current}。前台不会自动换行。`
}
function addNotice() { composition.notices.push(createHomeNotice()) }
function removeNotice(index: number) { composition.notices.splice(index, 1) }
function syncNoticeLabel(item: HomeNotice) {
  const article = publishedNews.value.find(row => item.href === `/news/${row.id}` || item.href === `/news#article-${row.id}`)
  if (article && !item.label.trim()) item.label = article.title
}
function mediaUrl(id?: string, variant: 'desktopUrl' | 'thumbnailUrl' = 'thumbnailUrl') {
  return media.value.find(item => item.id === id)?.[variant] || ''
}
function mediaUploaded(item: SiteMedia, targetSlide?: number) {
  media.value = [item, ...media.value.filter(row => row.id !== item.id)]
  if (targetSlide !== undefined && composition.heroSlides[targetSlide]) composition.heroSlides[targetSlide].mediaAssetId = item.id
  if (section.value === 'media' && item.kind === mediaKind.value) void loadMediaPage(1)
}

async function loadMediaPage(page = 1) {
  const attempt = ++mediaReadGeneration
  mediaPageBusy.value = true; mediaError.value = ''
  try {
    const result = await adminApi.searchSiteMedia({ kind: mediaKind.value, search: mediaAppliedSearch.value, page, pageSize: 24 })
    if (attempt !== mediaReadGeneration) return
    mediaPageItems.value = result.items; mediaPage.value = result.page; mediaTotal.value = result.total; mediaHasMore.value = result.hasMore
    const pinned = new Set(composition.heroSlides.map(slide => slide.mediaAssetId))
    media.value = [...new Map([...media.value.filter(item => pinned.has(item.id)), ...result.items].map(item => [item.id, item])).values()]
  } catch (error) { if (attempt === mediaReadGeneration) mediaError.value = error instanceof Error ? error.message : '素材读取失败' }
  finally { if (attempt === mediaReadGeneration) mediaPageBusy.value = false }
}
function searchMedia() { mediaAppliedSearch.value = mediaSearch.value.trim(); void loadMediaPage(1) }
watch(mediaKind, () => { mediaSearch.value = ''; mediaAppliedSearch.value = ''; void loadMediaPage(1) })
onBeforeUnmount(() => { mediaReadGeneration++; historyRequest++ })

const readPending = ref(false)
const readFailure = ref('')
const readReady = ref(false)
async function load() {
  if (readPending.value) return
  busy.value = true
  readFailure.value = ''
  readPending.value = true
  try {
    const [home, footer, rules] = await Promise.all([
      adminApi.getContent(homeCompositionKey), adminApi.getContent(siteLegalKey), adminApi.getContent('rules.notice'),
    ])
    const nextCategories = await adminApi.siteCategories()
    const nextPublishedNews = await adminApi.articles({ status: 'published', kind: 'news' })
    contentEntries[homeCompositionKey] = home; contentEntries[siteLegalKey] = footer; contentEntries['rules.notice'] = rules
    Object.assign(composition, parseHomeComposition(home.draftValue))
    Object.assign(legal, parseSiteLegal(footer.draftValue))
    ruleNotice.value = rules.draftValue
    categories.value = nextCategories; publishedNews.value = nextPublishedNews
    await loadMediaPage(1)
    // Preserve previews of already-bound old slides without downloading the library.
    const missing = composition.heroSlides.map(slide => slide.mediaAssetId)
      .filter(id => id && !media.value.some(item => item.id === id))
    media.value.push(...await loadSiteMediaReferences(missing))
    readReady.value = true
  } catch (error) { readFailure.value = error instanceof Error ? error.message : '请重试' }
  finally { readPending.value = false; busy.value = false }
}
async function saveHome(show = true) {
  if (!canDraft.value) { showNotice('当前账号没有保存内容草稿的权限'); return false }
  const result = await runMutation('site-content:home', async () => {
    try {
      const entry = await adminApi.saveContentDraft(homeCompositionKey, serializeHomeComposition(composition), contentEntries[homeCompositionKey]?.version)
      contentEntries[homeCompositionKey] = entry
      if (show) showNotice('首页编排草稿已保存，线上首页未改变')
      return true
    } catch (error) { showNotice(error instanceof Error ? error.message : '首页编排保存失败'); return false }
  }, 350)
  return result ?? false
}
async function saveLegal(show = true) {
  if (!canDraft.value) { showNotice('当前账号没有保存内容草稿的权限'); return false }
  const result = await runMutation('site-content:legal', async () => {
    try {
      const entries = await adminApi.saveContentDraftBatch([
        { key: siteLegalKey, value: serializeSiteLegal(legal), expectedVersion: contentEntries[siteLegalKey]?.version },
        { key: 'rules.notice', value: ruleNotice.value, expectedVersion: contentEntries['rules.notice']?.version },
      ])
      entries.forEach(entry => { contentEntries[entry.key] = entry })
      if (show) showNotice('页尾、法务与规则公告草稿已保存')
      return true
    } catch (error) { showNotice(error instanceof Error ? error.message : '页尾与法务保存失败'); return false }
  }, 350)
  return result ?? false
}
async function preview(keys: string[], saver: (show?: boolean) => Promise<boolean>) {
  if (!canDraft.value) { showNotice('当前账号没有预览内容变更的权限'); return }
  await runMutation('site-content:preview', async () => {
    const generation = draftGeneration.value
    if (!(await saver(false))) return
    try {
      const result = await adminApi.previewContent(keys)
      if (generation !== draftGeneration.value || !canDraft.value) return
      if (keys.length !== result.items.length || keys.some(key => !result.items.some(item => item.key === key)))
        throw new Error('预览与提交范围不一致，请刷新后核对')
      changes.value = result.items
      panel.value = 'preview'
      showNotice(`发布预览完成，${result.items.filter(item => item.wouldChange).length} 项将更新`)
    } catch (error) { showNotice(error instanceof Error ? error.message : '发布预览失败') }
  }, 350)
}
async function performPublish(keys: string[], saver: (show?: boolean) => Promise<boolean>) {
  const generation = draftGeneration.value
  await runMutation('site-content:publish', async () => {
    if (!(await saver(false))) return
    if (generation !== draftGeneration.value || !canPublish.value || !riskAction.value)
      throw new Error('草稿已保存，操作条件已变化，未发布')
    try {
      const result = await adminApi.publishContent(keys)
      if ('commandId' in result) { showNotice('发布请求已受理，请在操作记录中核对结果 · ' + result.commandId); return }
      if (!result.applied) throw new Error('本次发布未生效，请核对操作记录')
      showNotice('对应范围已发布')
    } catch (error) { showNotice(error instanceof Error ? error.message : '内容发布失败'); throw error }
  }, 500)
}
function publish(keys: string[], saver: (show?: boolean) => Promise<boolean>) {
  if (!canPublish.value) return
  requestRiskAction({
    review: { id: keys.join('、') }, allowed: () => canPublish.value && canDraft.value,
    inputs: () => [section.value, draftGeneration.value, ...keys.map(key => contentEntries[key]?.version)],
    title: '确认正式发布站点内容', target: keys.map(key => labels[key] || key).join('、'), impact: '将保存并提交整个范围。首页包含轮播、通知和各区外观，法务包含页尾及规则公告。', confirmLabel: '正式发布', severity: 'danger', run: () => performPublish(keys, saver) })
}
async function performRollback(batch: ContentBatch) {
  try {
    const result = await adminApi.rollbackContent(batch.id)
    if ('commandId' in result) { showNotice('回滚请求已受理 · ' + result.commandId); return }
    if (!result.applied) throw new Error('本次回滚未生效，请核对操作记录')
    showNotice('内容已回滚，请刷新确认线上版本')
    await history()
  } catch (error) { showNotice(error instanceof Error ? error.message : '回滚失败'); throw error }
}
function rollback(batch: ContentBatch) {
  if (!hasPermission('admin.content.rollback')) return
  requestRiskAction({
    review: { id: batch.id }, allowed: () => hasPermission('admin.content.rollback'),
    inputs: () => [batch.id, batch.status, contentBatches.value],
    title: '确认回滚发布批次', target: batch.id, impact: `将恢复该批次涉及的 ${batch.items.map(item => labels[item.key] || item.key).join('、')} 全部历史内容，并生成新的审计记录。`, confirmLabel: '执行回滚', severity: 'danger', run: () => performRollback(batch) })
}
async function performDeleteMedia(item: SiteMedia) {
  try { await adminApi.deleteSiteMedia(item.id); dismiss(); media.value = media.value.filter(row => row.id !== item.id); await loadMediaPage(mediaPageItems.value.length === 1 ? Math.max(1, mediaPage.value - 1) : mediaPage.value); showNotice('素材记录已软删除') }
  catch (error) { showNotice(error instanceof Error ? error.message : '素材删除失败'); throw error }
}
function deleteMedia(item: SiteMedia) {
  if (!canDraft.value || item.referenceCount !== 0 || asset.value?.id !== item.id || mediaError.value || mediaPageBusy.value) return
  requestRiskAction({
    review: { id: item.id }, allowed: () => canDraft.value && item.referenceCount === 0 && asset.value?.id === item.id && !mediaPageBusy.value && !mediaError.value,
    inputs: () => [item.id, mediaPage.value, mediaPageItems.value],
    title: '确认软删除素材组', target: item.altText || item.contentHash.slice(0, 12), impact: '素材记录将从可选素材库中移除；内容寻址文件保留用于恢复。', confirmLabel: '软删除素材', severity: 'danger', run: () => performDeleteMedia(item) })
}
async function createCategory() {
  if (!canDraft.value) return
  if (!newCategory.name.trim()) return
  await runMutation(`site-category:create:${categoryKind.value}`, async () => {
    try {
      const saved = await adminApi.saveSiteCategory({ kind: categoryKind.value, name: newCategory.name, slug: newCategory.slug, sortOrder: categoriesByKind.value.length, active: true })
      categories.value.push(saved); newCategory.name = ''; newCategory.slug = ''; showNotice('分类已新增并写入审计')
    } catch (error) { showNotice(error instanceof Error ? error.message : '分类新增失败') }
  }, 350)
}
async function saveCategory(item: SiteCategory) {
  if (!canDraft.value) return
  await runMutation(`site-category:save:${item.id}`, async () => {
    try {
      const saved = await adminApi.saveSiteCategory(item)
      categories.value = categories.value.map(row => row.id === saved.id ? saved : row)
      dismiss()
      showNotice('分类已保存')
    } catch (error) { showNotice(error instanceof Error ? error.message : '分类保存失败') }
  }, 350)
}
async function reorderCategory(index: number, direction: -1 | 1) {
  if (!canDraft.value) return
  await runMutation(`site-category:order:${categoryKind.value}`, async () => {
    const rows = [...categoriesByKind.value]
    move(rows, index, direction)
    try {
      const reordered = await adminApi.reorderSiteCategories(categoryKind.value, rows.map(item => item.id))
      categories.value = [...categories.value.filter(item => item.kind !== categoryKind.value), ...reordered]
    } catch (error) { showNotice(error instanceof Error ? error.message : '分类排序失败') }
  }, 350)
}
async function performDeleteCategory(item: SiteCategory, target?: string) {
  try {
    await adminApi.deleteSiteCategory(item.id, target)
    categories.value = categories.value.filter(row => row.id !== item.id)
    dismiss()
    const destination = categories.value.find(row => row.id === target)
    if (destination) destination.itemCount += item.itemCount
    showNotice(item.itemCount ? '分类引用已原子迁移并删除' : '空分类已删除')
  } catch (error) { showNotice(error instanceof Error ? error.message : '分类删除失败'); throw error }
}
function deleteCategory(item: SiteCategory) {
  if (!canDraft.value) return
  const target = categoryMigration[item.id] || undefined
  if (categoryDirty.value || editing.value?.id !== item.id || (item.itemCount > 0 && !ownKinds.value.some(row => row.id === target))) return
  requestRiskAction({
    review: { id: target ? item.id + ' → ' + target : item.id }, allowed: () => canDraft.value && !categoryDirty.value && editing.value?.id === item.id,
    inputs: () => [item.id, item.itemCount, categoryMigration[item.id], categories.value],
    title: '确认删除内容分类', target: item.name, impact: item.itemCount ? `${item.itemCount} 个内容快照会先迁移到「${ownKinds.value.find(row => row.id === target)?.name}」，再删除此分类。` : '空分类会被永久删除。', confirmLabel: '删除分类', severity: 'danger', run: () => performDeleteCategory(item, target) })
}

onMounted(load)
</script>

<template>
  <section class="site-content-admin">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header class="site-content-head"><h2>站点内容</h2><button :disabled="busy || mutationBusy || articleDirty" @click="load">{{ busy ? '读取中…' : readFailure ? '重试' : '刷新全部' }}</button></header>
    <p v-if="readPending" role="status" data-read-state="loading">正在读取站点内容…</p>
    <p v-else-if="readFailure" role="alert" data-read-state="error">站点内容读取失败 · {{ readFailure }}<span v-if="readReady">以下内容未完整刷新，请核对后再操作。</span></p>
    <template v-if="readReady">
    <nav v-horizontal-scroll-arrows="'站点内容模块'" class="site-content-nav" aria-label="站点内容模块">
      <button v-for="item in areas" :key="item.first" :disabled="busy || mutationBusy" :aria-pressed="area.first === item.first" :class="{active: area.first === item.first}" @click="navigate(item.first)">{{ item.title }}</button>
    </nav>
    <nav v-if="subnav.length > 1" class="content-parts" aria-label="当前模块">
      <button v-for="item in subnav" :key="item.id" :disabled="busy || mutationBusy" :aria-pressed="section === item.id" @click="navigate(item.id)">{{ item.label }}</button>
    </nav>
    <div v-if="scopeKeys.length" class="content-parts">
      <span>同批提交范围 · {{ section === 'legal' ? '页尾与法务、规则公告' : '轮播、通知、资讯区、产品区及视频区外观' }}</span>
      <button @click="history">发布与回滚批次</button>
    </div>

    <section v-if="section === 'media'" class="content-panel media-library">
      <header><div><h3>素材库</h3><p>原图仅归档；公开端只提供内容哈希 URL 的桌面、移动 WebP 与缩略图，删除前检查全部草稿和历史引用。</p></div><select v-model="mediaKind"><option value="hero">首页轮播</option><option value="news">资讯封面</option><option value="article">资讯正文图片</option><option value="video">视频封面 16:9</option><option value="product">商品图片</option><option value="rule">规则图片</option><option value="card-art">卡图素材</option></select></header>
      <button v-if="canDraft" @click="panel = 'upload'">上传素材</button>
      <form class="media-search" @submit.prevent="searchMedia"><input v-model="mediaSearch" maxlength="160" aria-label="搜索素材库" placeholder="搜索说明、素材编号或哈希"><button :disabled="mediaPageBusy">搜索</button></form><p v-if="mediaError" role="alert">{{ mediaError }} <button @click="loadMediaPage(mediaPage)">重试</button></p><p v-if="mediaPageBusy" role="status">正在读取…</p><div class="media-grid" :aria-busy="mediaPageBusy"><article v-for="item in mediaByKind" :key="item.id" :data-kind="item.kind"><img :src="item.thumbnailUrl" :alt="item.thumbnailAltText || item.altText"><div><b>{{ item.altText || '未填写替代文字' }}</b><small>{{ mediaNames[item.kind] }} · {{ item.desktopWidth }} × {{ item.desktopHeight }} · {{ item.originalFormat }}</small>
        <small>{{ item.referenceCount == null ? '引用未知' : item.referenceCount + ' 处引用' }}</small>
        <button :disabled="mediaPageBusy || !!mediaError" @click="asset = item">查看版本与引用</button></div></article><p v-if="!mediaByKind.length && !mediaPageBusy && !mediaError" class="empty">此类型尚无上传素材。</p></div><nav class="media-pagination" aria-label="素材分页"><button :disabled="mediaPageBusy || Boolean(mediaError) || mediaPage <= 1" @click="loadMediaPage(mediaPage - 1)">上一页</button><span>第 {{ mediaPage }} 页 · 共 {{ mediaTotal }} 项</span><button :disabled="mediaPageBusy || Boolean(mediaError) || !mediaHasMore" @click="loadMediaPage(mediaPage + 1)">下一页</button></nav>
    </section>

    <section v-else-if="section === 'hero'" class="content-panel home-compose">
      <header><div><h3>首页轮播图</h3><p>每张轮播分别维护图片、可选文本与整图点击链接；启用项发布前必须绑定后台上传素材。</p></div><div class="panel-actions"><button v-if="canDraft" :disabled="mutationBusy" @click="addSlide">＋ 轮播</button><button v-if="canDraft" :disabled="mutationBusy" @click="saveHome()">保存草稿</button><button v-if="canDraft" :disabled="mutationBusy" @click="preview([homeCompositionKey], saveHome)">预览</button><button v-if="canPublish && canDraft" :disabled="mutationBusy" class="publish" @click="publish([homeCompositionKey], saveHome)">直接发布</button></div></header>
      <h4>轮播主视觉 <em :data-status="contentEntries[homeCompositionKey]?.status">{{ contentEntries[homeCompositionKey]?.status === 'draft' ? '有未发布草稿' : '已发布' }}</em></h4>
      <article v-for="(slide, index) in composition.heroSlides" :key="slide.id" class="compose-row hero-compose-row">
        <div class="compose-order"><button @click="move(composition.heroSlides, index, -1)">↑</button><b>{{ index + 1 }}</b><button @click="move(composition.heroSlides, index, 1)">↓</button></div>
        <div class="compose-fields">
          <label>第一行：系列/编号（可空）<input v-model="slide.eyebrow" maxlength="80"><small class="line-length-hint" :class="{ warning: heroLineTooLong(slide.eyebrow, 18) }">{{ heroLineHint(slide.eyebrow, 18) }}</small></label>
          <label>第二行：主标题（可空）<input v-model="slide.title" maxlength="180"><small class="line-length-hint" :class="{ warning: heroLineTooLong(slide.title, 10) }">{{ heroLineHint(slide.title, 10) }}</small></label>
          <label class="wide">第三行：副标题/说明（可空）<textarea v-model="slide.summary" rows="3" maxlength="600"></textarea><small class="line-length-hint" :class="{ warning: heroLineTooLong(slide.summary, 20) }">{{ heroLineHint(slide.summary, 20, true) }}</small></label>
          <label class="wide">第四行：日期/发布信息（可空）<input v-model="slide.footer" maxlength="180"><small class="line-length-hint" :class="{ warning: heroLineTooLong(slide.footer, 12) }">{{ heroLineHint(slide.footer, 12) }}</small></label>
          <span class="scroll-hint wide">原样预览保留手动换行，超长行可横向滚动</span><div v-horizontal-scroll-arrows="'轮播文案预览'" class="hero-copy-preview wide" tabindex="0" aria-label="轮播文案手动换行预览"><small v-if="slide.eyebrow">{{ slide.eyebrow }}</small><b v-if="slide.title">{{ slide.title }}</b><p v-if="slide.summary">{{ slide.summary }}</p><strong v-if="slide.footer">{{ slide.footer }}</strong><i v-if="!slide.eyebrow && !slide.title && !slide.summary && !slide.footer">未填写轮播文案</i></div>
          <label class="wide">整张轮播图点击链接（可空）<input v-model="slide.href" placeholder="留空不跳转；可填 /news 或 https://"></label><label class="check"><input v-model="slide.enabled" type="checkbox"> 启用</label>
        </div>
        <div class="compose-media"><SiteMediaPicker v-model="slide.mediaAssetId" kind="hero" :selected-media="media.find(item => item.id === slide.mediaAssetId)" @selected="mediaUploaded($event, index)"/><MediaUploadField v-model="slide.mediaAssetId" kind="hero" :preview-url="mediaUrl(slide.mediaAssetId)" :initial-alt="slide.title" @uploaded="mediaUploaded($event, index)" @notice="showNotice"/><button class="danger" @click="removeSlide(index)">删除轮播</button></div>
      </article><p v-if="!composition.heroSlides.length" class="empty">暂无轮播；公开首页只显示无文案的基础主视觉，添加并上传图片后再发布。</p>
    </section>

    <section v-else-if="section === 'notices'" class="content-panel home-compose">
      <header><div><h3>首页通知按钮</h3><p>通知按钮数量、内容、链接、颜色、排序和启停均独立维护。</p></div><div class="panel-actions"><button v-if="canDraft" :disabled="mutationBusy" @click="addNotice">＋ 通知按钮</button><button v-if="canDraft" :disabled="mutationBusy" @click="saveHome()">保存草稿</button><button v-if="canDraft" :disabled="mutationBusy" @click="preview([homeCompositionKey], saveHome)">预览</button><button v-if="canPublish && canDraft" :disabled="mutationBusy" class="publish" @click="publish([homeCompositionKey], saveHome)">直接发布</button></div></header>
      <article v-for="(item, index) in composition.notices" :key="item.id" class="notice-compose-row"><b>{{ index + 1 }}</b><input v-model="item.label" maxlength="80" placeholder="通知显示文字"><select v-model="item.href" @change="syncNoticeLabel(item)"><option value="">选择一篇已发布资讯</option><option v-for="article in publishedNews" :key="article.id" :value="`/news/${article.id}`">{{ article.title }}</option></select><select v-model="item.tone"><option value="light">浅色</option><option value="dark">深色</option><option value="accent">强调</option></select><label><input v-model="item.enabled" type="checkbox">启用</label><button @click="move(composition.notices, index, -1)">↑</button><button @click="move(composition.notices, index, 1)">↓</button><button class="danger" @click="removeNotice(index)">删除</button></article>
      <p v-if="!composition.notices.length" class="empty">暂无通知按钮；点击“＋ 通知按钮”新增。</p>
    </section>

    <section v-else-if="section === 'home-news'" class="content-panel home-compose">
      <header><div><h3>资讯区外观</h3><p>只控制主页资讯区标题与说明；已发布资讯在“资讯稿件”独立维护。</p></div><div class="panel-actions"><button v-if="canDraft" @click="saveHome()">保存草稿</button><button v-if="canDraft" @click="preview([homeCompositionKey], saveHome)">预览</button><button v-if="canPublish && canDraft" class="publish" @click="publish([homeCompositionKey], saveHome)">直接发布</button></div></header>
      <div class="section-copy-grid"><label>英文标题<input v-model="composition.newsEyebrow"></label><label>中文标题<input v-model="composition.newsTitle"></label></div>
    </section>

    <section v-else-if="section === 'home-product'" class="content-panel home-compose">
      <header><div><h3>产品上新区外观</h3><p>只控制主页产品上新区标题与说明；已发布产品在“产品稿件”独立维护。</p></div><div class="panel-actions"><button v-if="canDraft" @click="saveHome()">保存草稿</button><button v-if="canDraft" @click="preview([homeCompositionKey], saveHome)">预览</button><button v-if="canPublish && canDraft" class="publish" @click="publish([homeCompositionKey], saveHome)">直接发布</button></div></header>
      <div class="section-copy-grid"><label>英文标题<input v-model="composition.productEyebrow"></label><label>中文标题<input v-model="composition.productTitle"></label></div>
    </section>

    <section v-else-if="section === 'home-video'" class="content-panel home-compose">
      <header><div><h3>最新视频区外观</h3><p>只控制主页视频区标题与说明；已发布视频在“视频稿件”独立维护。</p></div><div class="panel-actions"><button v-if="canDraft" @click="saveHome()">保存草稿</button><button v-if="canDraft" @click="preview([homeCompositionKey], saveHome)">预览</button><button v-if="canPublish && canDraft" class="publish" @click="publish([homeCompositionKey], saveHome)">直接发布</button></div></header>
      <div class="section-copy-grid"><label>英文标题<input v-model="composition.videoEyebrow"></label><label>中文标题<input v-model="composition.videoTitle"></label></div>
    </section>

    <AdminArticlesPanel v-else-if="section === 'news'" kind="news" @dirty="articleDirty = $event" @notice="showNotice"/>
    <AdminArticlesPanel v-else-if="section === 'video'" kind="video" @dirty="articleDirty = $event" @notice="showNotice"/>
    <AdminArticlesPanel v-else-if="section === 'product'" kind="product" @dirty="articleDirty = $event" @notice="showNotice"/>
    <section v-else-if="section === 'categories'" class="content-panel category-manager">
      <header><div><h3>分类管理</h3><p>分类完全由后台维护；非空分类删除时必须选择同类型启用分类迁移，否则服务端拒绝。</p></div><select v-model="categoryKind" :disabled="mutationBusy"><option value="news">资讯分类</option><option value="video">视频分类</option><option value="product">商品分类</option></select></header>
      <div v-if="canDraft" class="new-category"><input v-model="newCategory.name" placeholder="新分类名称"><input v-model="newCategory.slug" placeholder="URL 标识（可留空）"><button @click="createCategory">新增分类</button></div>
      <article v-for="(item, index) in categoriesByKind" :key="item.id" class="category-row">
        <strong>{{ item.name }}<small> · {{ item.slug }}</small></strong>
        <span>{{ item.active ? '启用' : '停用' }}</span><small>{{ item.itemCount }} 个内容快照</small>
        <div v-if="canDraft" class="panel-actions">
          <button :aria-label="'上移' + item.name" :disabled="!index || mutationBusy" @click="reorderCategory(index, -1)">↑</button>
          <button :aria-label="'下移' + item.name" :disabled="index === categoriesByKind.length - 1 || mutationBusy" @click="reorderCategory(index, 1)">↓</button>
          <button :disabled="mutationBusy" @click="editCategory(item)">管理</button>
        </div>
      </article>
    </section>

    <section v-else class="content-panel legal-editor">
      <header><div><h3>页尾与法务</h3><p>版权、商标、备案与联系信息独立于首页结构；与规则页公告同批预览并直接发布。</p></div><div class="panel-actions"><button v-if="canDraft" :disabled="mutationBusy" @click="saveLegal()">保存草稿</button><button v-if="canDraft" :disabled="mutationBusy" @click="preview([siteLegalKey, 'rules.notice'], saveLegal)">预览</button><button v-if="canPublish && canDraft" :disabled="mutationBusy" class="publish" @click="publish([siteLegalKey, 'rules.notice'], saveLegal)">直接发布</button></div></header>
      <label>版权行<input v-model="legal.copyright" maxlength="300"></label><label>商标与权利声明<textarea v-model="legal.trademark" rows="5" maxlength="1200"></textarea></label><label>备案 / 登记信息<input v-model="legal.registration" maxlength="200"></label><label>联系标签<input v-model="legal.contactLabel" maxlength="100"></label><label>联系链接<input v-model="legal.contactHref" maxlength="2000" placeholder="mailto: 不允许；使用站内页或 https://"></label><label>规则页公告<textarea v-model="ruleNotice" rows="5"></textarea></label>

    </section>
    <AdminDrawer v-if="leaveTo" title="稿件尚未保存" @close="leaveTo = undefined">
      <p>切换模块会丢弃未保存的稿件修改。</p>
      <div class="panel-actions"><button @click="leaveTo = undefined">继续编辑</button><button @click="leaveArticle">放弃修改并切换</button></div>
    </AdminDrawer>
    <AdminDrawer v-if="panel === 'upload'" title="上传素材" @close="dismiss">
      <MediaUploadField v-if="canDraft" :kind="mediaKind" @uploaded="mediaUploaded($event); dismiss()" @notice="showNotice"/>
    </AdminDrawer>
    <AdminDrawer v-if="asset" title="素材版本与引用" @close="dismiss">
      <div class="site-inspector">
        <img :src="asset.thumbnailUrl" :alt="asset.thumbnailAltText || asset.altText">
        <b>{{ asset.altText || '未填写替代文字' }} · {{ mediaNames[asset.kind] }}</b>
        <span>引用 {{ asset.referenceCount }} · {{ asset.originalFormat }} · 原图 {{ Math.ceil(asset.originalBytes/1024) }} KiB · 交付 {{ Math.ceil(asset.deliveryBytes/1024) }} KiB</span>
        <span>桌面 {{ asset.desktopWidth }} × {{ asset.desktopHeight }} · {{ asset.desktopAltText }}</span>
        <span>移动 {{ asset.mobileWidth }} × {{ asset.mobileHeight }} · {{ asset.mobileAltText }}</span>
        <span>缩略 {{ asset.thumbnailWidth }} × {{ asset.thumbnailHeight }} · {{ asset.thumbnailAltText }}</span>
        <span v-if="asset.independentVariants">独立三版本，按素材组统一保护和软删除。</span>
        <span v-else>焦点 {{ Math.round(asset.focalX * 100) }}% / {{ Math.round(asset.focalY * 100) }}%</span>
        <details><summary>编号与文件哈希</summary>{{ asset.id }} · {{ asset.contentHash }}</details>
        <button v-if="canDraft" :disabled="asset.referenceCount !== 0 || mediaPageBusy || !!mediaError" @click="deleteMedia(asset)">{{ asset.referenceCount ? '被引用，禁止删除' : '软删除素材组' }}</button>
      </div>
    </AdminDrawer>
    <AdminDrawer v-if="editing" title="编辑分类" :dirty="categoryDirty" :busy="mutationBusy" @close="dismiss">
      <div class="site-inspector">
        <label>名称<input v-model="editing.name" maxlength="40"></label>
        <label>链接标识<input v-model="editing.slug" maxlength="80"></label>
        <label><input v-model="editing.active" type="checkbox"> 启用</label>
        <button :disabled="mutationBusy || !canDraft || !editing.name.trim()" @click="saveCategory(editing)">保存分类</button>
        <details><summary>迁移与删除 · {{ editing.itemCount }} 个内容快照</summary>
          <p v-if="categoryDirty">请先保存或放弃编辑再处理迁移。</p>
          <label v-if="editing.itemCount">同类已启用的目标分类
            <select v-model="categoryMigration[editing.id]"><option value="">请选择</option><option v-for="target in ownKinds" :key="target.id" :value="target.id">{{ target.name }}</option></select>
          </label>
          <button :disabled="!canDraft || mutationBusy || categoryDirty || (editing.itemCount > 0 && !categoryMigration[editing.id])" @click="deleteCategory(editing)">{{ editing.itemCount ? '迁移后删除' : '删除空分类' }}</button>
        </details>
      </div>
    </AdminDrawer>
    <AdminDrawer v-if="panel === 'preview'" title="发布范围与差异" @close="dismiss">
      <div class="site-inspector">
        <p>已保存草稿。下列项目将同批提交，当前线上内容未变。</p>
        <article v-for="item in changes" :key="item.key">
          <strong>{{ labels[item.key] || item.key }} · v{{ item.entryVersion }} · {{ item.wouldChange ? '有更新' : '无变化' }}</strong>
          <p>{{ changedKeys(item.publishedValue, item.draftValue) }}</p>
          <details><summary>线上与草稿原文</summary><b>线上</b><pre>{{ contentText(item.publishedValue) }}</pre><b>草稿</b><pre>{{ contentText(item.draftValue) }}</pre></details>
        </article>
      </div>
    </AdminDrawer>
    <AdminDrawer v-if="panel === 'history'" title="发布与回滚批次" @close="dismiss">
      <div class="site-inspector">
        <p v-if="pendingHistory" role="status">正在读取…</p>
        <p v-else-if="historyError" role="alert">{{ historyError }} <button @click="history">重试</button></p>
        <p v-else-if="!relevantBatches.length">该范围暂无发布批次。</p>
        <PagedCollection v-else :items="relevantBatches" v-slot="{ items }">
          <article v-for="batch in items" :key="batch.id">
            <b>{{ batch.action === 'rollback' ? '回滚' : '发布' }} · {{ batch.actorName }} · {{ new Date(batch.createdAt).toLocaleString() }}</b>
            <p>{{ batch.id }} · {{ batch.status }}</p>
            <details v-for="item in batchItems(batch)" :key="item.key" @toggle="showBatch(batch, $event)">
              <summary>{{ labels[item.key] || item.key }} · 查看变更</summary>
              <p>原版本 {{ item.previousVersionId || '—' }} → {{ item.publishedVersionId }}</p>
              <p v-if="historyDetails[batch.id] === 'error'" role="alert">读取失败，请收起后重试</p>
              <p v-else-if="!historyDetails[batch.id] || historyDetails[batch.id] === 'loading'" role="status">正在读取变更…</p>
              <template v-else-if="item.detail">
                <p>{{ changedKeys(item.detail.previousValue, item.detail.publishedValue) }}</p>
                <b>此前</b><pre>{{ contentText(item.detail.previousValue) }}</pre><b>此后</b><pre>{{ contentText(item.detail.publishedValue) }}</pre>
              </template>
              <p v-else role="alert">找不到该版本的内容</p>
            </details>
            <button v-if="batch.action === 'publish' && batch.status === 'published' && hasPermission('admin.content.rollback')" @click="rollback(batch)">回滚整个批次</button>
          </article>
        </PagedCollection>
      </div>
    </AdminDrawer>
    </template>
  </section>
</template>

<style scoped>
.content-parts,.site-inspector{display:flex;align-items:center;flex-wrap:wrap;gap:10px;margin:10px 0;color:#c8d9e2}
.site-inspector{display:grid;grid-template-columns:minmax(0,1fr);overflow-wrap:anywhere}
.site-inspector img{width:100%;max-height:240px;object-fit:contain}
.site-inspector :is(article,details){border-top:1px solid #395063;padding:12px 0}
.site-inspector summary{cursor:pointer;color:#9ad8ed}
.site-inspector pre{max-height:35vh;overflow:auto;white-space:pre-wrap;overflow-wrap:anywhere;background:#0f1921;padding:10px;font:inherit}
.content-parts button,.site-inspector :is(input,button,select){padding:9px 12px;font:inherit;border-radius:6px;color:#d8eafa;background:#102535;border:1px solid #466073;min-width:0;max-width:100%}
.site-inspector label{display:block}
.site-inspector label :is(select,input:not([type=checkbox])){display:block;width:100%;margin-top:6px;box-sizing:border-box}
.content-parts [aria-pressed=true]{border-color:#84dcde;color:#9ce7e5;background:#173d49}
.category-manager .category-row{display:flex;gap:14px;flex-wrap:wrap;overflow-wrap:anywhere}
.category-manager .category-row strong{flex:1 1 12em}
.site-content-admin .site-content-head{padding:4px 0;align-items:center;gap:8px;flex-direction:row;background:none;border:0}
.site-content-admin .site-content-head h2{font-size:18px;margin:0}
.site-content-admin .site-content-head button{min-height:36px;padding:6px 12px}
.site-content-admin .site-content-nav{margin:6px 0;grid-template-columns:repeat(5,minmax(0,1fr))}
.site-content-admin .site-content-nav button{min-height:40px;padding:7px}
@media(max-width:580px){.site-content-admin .site-content-nav{grid-template-columns:repeat(3,minmax(0,1fr))}}

.site-content-admin{min-width:0;font-size:14px;line-height:1.55}
.site-content-head,.content-panel>header{display:flex;align-items:center;justify-content:space-between;gap:24px;padding:24px 26px;border:1px solid #35424a;background:#101821}
.site-content-head small{color:#55c6cd;font:900 14px monospace;letter-spacing:.18em}.site-content-head h2,.content-panel h3{margin:6px 0}.site-content-head p,.content-panel header p{margin:4px 0;color:#98a4a9;font-size:14px;line-height:1.6}
.site-content-head button,.content-panel button,.content-panel input,.content-panel textarea,.content-panel select{box-sizing:border-box;min-height:42px;padding:10px 12px;border:1px solid #4a5860;background:#070d12;color:#fff;font-size:14px}
.site-content-nav{display:flex;overflow-x:auto;margin:16px 0;border:1px solid #35424a;background:#0a1117}.site-content-nav button{flex:1 0 135px;min-height:46px;padding:12px 15px;border:0;border-right:1px solid #2d3940;background:transparent;color:#a0aaae;font-size:14px;font-weight:900}.site-content-nav button.active{background:#2a2311;color:#efd170;box-shadow:inset 0 -3px #d3b256}
.content-panel{padding:22px;border:1px solid #35424a;background:#0e161d}.content-panel>header{margin:-22px -22px 22px;border-width:0 0 1px}.panel-actions{display:flex;flex-wrap:wrap;justify-content:flex-end;gap:10px}.panel-actions .publish{border-color:#2f785e;background:#0d251c;color:#7fe0b9}
.media-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(300px,100%),1fr));gap:16px;margin-top:20px}.media-grid article{min-width:0;overflow:hidden;border:1px solid #35434a;background:#091016}.media-grid img{width:100%;aspect-ratio:16/9;object-fit:cover}.media-grid article[data-kind="product"] img{aspect-ratio:4/3}.media-grid article[data-kind="hero"] img{aspect-ratio:600/351}.media-grid article[data-kind="article"] img{aspect-ratio:8/5}.media-grid article>div{display:flex;min-width:0;flex-direction:column;gap:8px;padding:15px}.media-grid code{overflow:hidden;color:#d6ba66;font-size:14px;text-overflow:ellipsis}.media-grid small{color:#98a3a8;font-size:14px}.media-grid button,.danger{border-color:#81434c!important;background:#281117!important;color:#eea6ae!important}.media-grid button:disabled,.category-row button:disabled{opacity:.45}
.home-compose h4{margin:28px 0 12px;padding-bottom:10px;border-bottom:1px solid #344149;font-size:17px}.home-compose h4 em{float:right;color:#7fd3ae;font-size:14px;font-style:normal}
.compose-row{display:grid;grid-template-columns:54px minmax(360px,.9fr) minmax(480px,1.1fr);gap:18px;margin-top:16px;padding:18px;border:1px solid #35434a;background:#091016}.compose-order{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:8px}.compose-fields,.section-copy-grid{display:grid;grid-template-columns:1fr 1fr;gap:14px}.compose-fields label,.section-copy-grid label,.legal-editor>label{display:grid;gap:7px;color:#c0c8ca;font-size:14px;font-weight:900}.compose-fields .wide{grid-column:1/-1}.compose-fields .check{display:flex;align-items:center;gap:8px}.compose-fields .check input{width:auto;min-height:auto}.compose-media{display:grid;gap:13px}.compose-media>.danger{justify-self:end}
.line-length-hint{color:#8f9da3;font-size:14px;font-weight:500;line-height:1.55}.line-length-hint.warning{color:#f0bb72}.scroll-hint{color:#d8bc69;font-size:12px}.hero-copy-preview{min-width:0;max-width:100%;overflow-x:auto;overscroll-behavior-inline:contain;scrollbar-gutter:stable;padding:16px;border-left:3px solid #d2b257;background:#0d151b;color:#f2f3ef}.hero-copy-preview:focus-visible{outline:2px solid #64c8ce;outline-offset:2px}.hero-copy-preview>*{display:block;width:max-content;max-width:none;margin:0 0 8px;white-space:pre;overflow-wrap:normal;word-break:normal}.hero-copy-preview>small{color:#d8bc69;font-size:14px}.hero-copy-preview>b{font-size:24px;line-height:1.2}.hero-copy-preview>p{color:#bdc6c7;font-size:14px;line-height:1.6}.hero-copy-preview>strong{font-size:15px}.hero-copy-preview>i{color:#7f8c91;font-size:14px;font-style:normal}
.notice-compose-row{display:grid;grid-template-columns:34px 1fr 1fr 110px 80px repeat(3,58px);gap:10px;align-items:center;margin-top:12px}.notice-compose-row label{display:flex;align-items:center;gap:6px;font-size:14px}.notice-compose-row label input{width:auto;min-height:auto}.section-copy-grid{grid-template-columns:repeat(3,1fr)}.section-copy-grid input,.section-copy-grid textarea,.compose-fields input,.compose-fields textarea,.compose-media select,.notice-compose-row input,.notice-compose-row select,.category-manager input,.category-manager select,.legal-editor input,.legal-editor textarea{width:100%}
.new-category{display:grid;grid-template-columns:1fr 1fr auto;gap:12px}.category-row{display:grid;grid-template-columns:1fr 1fr 100px 120px 56px 56px 74px minmax(180px,1fr) 72px;gap:10px;align-items:center;margin-top:12px;padding:12px;border-bottom:1px solid #303c43}.category-row label{font-size:14px}.category-row label input{width:auto;min-height:auto}.category-row small{color:#98a3a8;font-size:14px}.legal-editor>label{margin-top:18px}.batch-history{margin-top:26px}.batch-history summary{color:#d8bc69;cursor:pointer;font-size:14px;font-weight:900}.batch-history article{display:flex;align-items:center;justify-content:space-between;padding:13px;border-bottom:1px solid #303c43}.batch-history article span{display:flex;flex-direction:column;gap:4px}.batch-history small{color:#98a3a8;font-size:14px}.empty{grid-column:1/-1;padding:38px;color:#8d999e;font-size:14px;text-align:center}
@media(max-width:1300px){.media-grid{grid-template-columns:1fr 1fr}.compose-row{grid-template-columns:54px 1fr}.compose-media{grid-column:2}.category-row{grid-template-columns:1fr 1fr 90px 110px repeat(3,56px)}.category-row select,.category-row .danger{grid-column:auto / span 3}.notice-compose-row{grid-template-columns:34px 1fr 1fr 100px}.notice-compose-row button{grid-row:2}}
.site-content-nav{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,120px),1fr));overflow:visible}.site-content-nav button{min-width:0;white-space:normal}@media(max-width:760px){.site-content-head,.content-panel>header{align-items:flex-start;flex-direction:column}.media-grid{grid-template-columns:1fr}.compose-row{grid-template-columns:1fr}.compose-order{flex-direction:row}.compose-media{grid-column:auto}.compose-fields,.section-copy-grid{grid-template-columns:1fr}.compose-fields .wide{grid-column:auto}.notice-compose-row,.new-category,.category-row{grid-template-columns:1fr}.notice-compose-row button,.category-row select,.category-row .danger{grid-column:auto;grid-row:auto}.panel-actions{justify-content:flex-start}}
.media-search,.media-pagination{display:flex;align-items:center;gap:10px;flex-wrap:wrap;margin:14px 0}.media-search input{min-width:0;flex:1;min-height:40px;background:#050a0e;color:#fff;border:1px solid #46545d;padding:8px 10px;font:inherit}.media-pagination{justify-content:space-between}
</style>
