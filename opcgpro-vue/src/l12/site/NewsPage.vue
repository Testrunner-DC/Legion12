<script setup lang="ts">
import SiteLoading from './SiteLoading.vue'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { articleApi, siteContentApi, type Article, type ArticleSummary, type SiteCategory, type SiteContentKind } from '@/l12/platform'
import ArticleContentRenderer from './ArticleContentRenderer.vue'

const route = useRoute()
const router = useRouter()
const unavailableCovers = ref(new Set<string>())
function hasCover(entry: ArticleSummary | Article) {
  return !!entry.coverUrl && !unavailableCovers.value.has(entry.coverUrl)
}
function hideCover(event: Event) {
  const src = (event.target as HTMLImageElement).getAttribute('src')
  if (src) unavailableCovers.value.add(src)
}
const categories = ref<SiteCategory[]>([])
const entries = ref<ArticleSummary[]>([])
const countEntries = ref<ArticleSummary[]>([])
const selectedArticle = ref<Article | null>(null)
const loadError = ref('')
let categoriesKind: SiteContentKind | '' = ''
const category = ref('')
const search = ref('')
const loading = ref(true)
const kind = computed<SiteContentKind>(() => route.name === 'products' ? 'product' : route.name === 'videos' ? 'video' : 'news')
const selectedId = computed(() => String(route.params.articleId || route.hash.match(/^#article-(.+)$/)?.[1] || ''))
const showingNewsDetail = computed(() => kind.value === 'news' && Boolean(selectedId.value))
const pageCopy = computed(() => ({
  news: { eyebrow: 'NEWS', title: '资讯一览', search: '搜索资讯', all: '全部资讯', empty: '当前筛选下暂无资讯' },
  product: { eyebrow: 'PRODUCTS', title: '产品上新', search: '搜索产品', all: '全部产品', empty: '当前筛选下暂无产品' },
  video: { eyebrow: 'VIDEO', title: '最新视频', search: '搜索视频', all: '全部视频', empty: '当前筛选下暂无视频' },
}[kind.value]))
const visible = computed(() => entries.value.filter(item => !category.value || item.categoryId === category.value))
const categoryCounts = computed(() => Object.fromEntries(categories.value.map(item => [item.id, countEntries.value.filter(entry => entry.categoryId === item.id).length])))

const contentRoot = ref<HTMLElement | null>(null)
const retry = ref(0)
type NewsPosition = { articleId: string; search: string; category: string; offset: number }
// Keep only the list controls and visible row anchor on this browser history entry.
// A fresh visit to /news must not inherit a different tab's search.
function savedPosition(): NewsPosition | null {
  if (kind.value !== 'news' || selectedId.value || typeof window === 'undefined') return null
  const saved = window.history.state?.l12NewsPosition
  return saved && typeof saved.articleId === 'string' && typeof saved.search === 'string'
    && typeof saved.category === 'string' && Number.isFinite(saved.offset) ? saved : null
}
let restore = savedPosition()
if (restore) {
  category.value = restore.category
  search.value = restore.search
}
// Once the user edits the restored list, a reload must not resurrect the old filters.
watch([search, category], () => {
  if (kind.value !== 'news' || selectedId.value || typeof window === 'undefined') return
  restore = null
  const state = window.history.state
  if (state?.l12NewsPosition) {
    try { window.history.replaceState({ ...state, l12NewsPosition: null }, '') }
    catch { /* A restricted history must not prevent filtering. */ }
  }
}, { flush: 'sync' })
function plainClick(event: MouseEvent) {
  return event.button === 0 && !event.ctrlKey && !event.metaKey && !event.altKey && !event.shiftKey
}
function rememberRow(event: MouseEvent, articleId: string) {
  if (kind.value !== 'news' || !plainClick(event)) return
  const offset = (event.currentTarget as HTMLElement).getBoundingClientRect().top
  const position: NewsPosition = { articleId, category: category.value, search: search.value, offset }
  try { window.history.replaceState({ ...window.history.state, l12NewsPosition: position }, '') }
  catch { /* Browsers with limited history support must still open the article. */ }
}
function returnToList(event: MouseEvent) {
  if (plainClick(event) && window.history.state?.back === '/news') {
    event.preventDefault()
    window.history.back()
  }
}
function scrollHost() {
  return contentRoot.value?.closest<HTMLElement>('.site-content') ?? document.scrollingElement
}
function restoreRow(saved: NewsPosition) {
  const row = document.getElementById('article-' + saved.articleId)
  if (!row || !contentRoot.value?.contains(row)) return
  const host = scrollHost()
  if (host) host.scrollTop += row.getBoundingClientRect().top - saved.offset
  row.focus({ preventScroll: true })
}
onMounted(() => {
  if (contentRoot.value) scrollHost()?.scrollTo({ top: 0, behavior: 'instant' })
})
function shortCopy(article: ArticleSummary) {
  const text = article.summary?.trim() || article.bodyPreview?.trim() || ''
  return text === article.title.trim() ? '' : text
}
function dateLabel(article: ArticleSummary | Article) {
  const date = new Date(article.publishedAt || article.publishAt || article.createdAt)
  return Number.isFinite(date.getTime()) ? date.toLocaleDateString('zh-CN', { year: 'numeric', month: '2-digit', day: '2-digit' }) : ''
}
function selectCategory(id: string) {
  category.value = id
  if (kind.value === 'product' && (route.query?.category || id))
    void router.replace({ query: { ...route.query, category: id || undefined } })
}
function clearFilters() { selectCategory(''); search.value = '' }
watch(() => route.query?.category, id => {
  if (kind.value === 'product') category.value = typeof id === 'string' ? id : ''
}, { immediate: true })

watch(kind, () => { category.value = ''; search.value = ''; entries.value = []; countEntries.value = []; categories.value = []; categoriesKind = '' })
watch([kind, selectedId, search, retry], async ([value, id, query], _previous, onCleanup) => {
  let active = true
  let timer: ReturnType<typeof setTimeout> | undefined
  onCleanup(() => { active = false; if (timer) clearTimeout(timer) })
  loading.value = true; loadError.value = ''; selectedArticle.value = null
  const read = async () => {
    try {
      if (value === 'news' && id) {
        const detail = await articleApi.get(id)
        if (active) selectedArticle.value = detail
      } else {
        const [items, nextCategories] = await Promise.all([
          articleApi.summaries({ kind: value, limit: 200, search: query.trim() }),
          categoriesKind === value ? Promise.resolve(categories.value) : siteContentApi.categories(value),
        ])
        if (active) {
          entries.value = items; categories.value = nextCategories; categoriesKind = value
          if (!query.trim()) countEntries.value = items
          if (category.value && !nextCategories.some(c => c.id === category.value)) category.value = ''
          if (restore) {
            const saved = restore
            restore = null
            await nextTick()
            if (active && contentRoot.value) restoreRow(saved)
          }
        }
      }
    } catch (error) {
      if (active) { entries.value = []; loadError.value = error instanceof Error ? error.message : '内容读取失败，请稍后重试' }
    } finally { if (active) loading.value = false }
  }
  if (query.trim() && !(value === 'news' && id)) timer = setTimeout(() => { void read() }, 250)
  else await read()
}, { immediate: true })
</script>

<template>
  <div ref="contentRoot" class="news-page">
    <template v-if="showingNewsDetail">
      <header class="detail-page-head">
        <router-link class="back-to-list" to="/news" @click.capture="returnToList">← 返回资讯一览</router-link>
        <div>
          <h1>{{ selectedArticle?.title || (loading ? '正在读取资讯…' : '资讯暂不可用') }}</h1>
          <div v-if="selectedArticle" class="article-meta">
            <span>{{ selectedArticle.category }}</span><time>{{ dateLabel(selectedArticle) }}</time>
          </div>
        </div>
      </header>
      <main v-if="selectedArticle" class="news-detail">
        <img v-if="hasCover(selectedArticle)" @error="hideCover" class="detail-cover" :src="selectedArticle.coverUrl" decoding="async" fetchpriority="high" :alt="selectedArticle.title">
        <article><p v-if="selectedArticle.summary && selectedArticle.summary.trim() !== selectedArticle.title.trim() && !selectedArticle.body?.trimStart().startsWith(selectedArticle.summary.trim())" class="detail-summary">{{ selectedArticle.summary }}</p><ArticleContentRenderer class="detail-body" :body="selectedArticle.body" :media="selectedArticle.bodyMedia || []"/><footer v-if="selectedArticle.link"><a :href="selectedArticle.link" :target="selectedArticle.link.startsWith('http') ? '_blank' : undefined" rel="noopener">相关链接 →</a></footer></article>
      </main>
      <SiteLoading v-else-if="loading">正在读取正文…</SiteLoading>
      <main v-else class="missing-detail"><b>{{ loadError || '没有找到这篇已发布资讯' }}</b><button type="button" @click="retry++">重试</button></main>
    </template>
    <template v-else>
    <header><div><small>{{ pageCopy.eyebrow }}</small><h1>{{ pageCopy.title }}</h1></div><div class="content-page-actions"><router-link v-if="kind !== 'news'" to="/">← 返回主页</router-link><input v-model="search" type="search" :placeholder="pageCopy.search" :aria-label="pageCopy.search"></div></header>
    <nav v-horizontal-scroll-arrows="'内容分类'" class="category-tabs"><button :aria-pressed="!category" :class="{ active: !category }" @click="selectCategory('')">{{ pageCopy.all }}</button><button v-for="item in categories" :key="item.id" :aria-pressed="category === item.id" :class="{ active: category === item.id }" @click="selectCategory(item.id)">{{ item.name }}<span v-if="!search.trim()">{{ categoryCounts[item.id] || 0 }}</span></button></nav>
    <main class="news-list" :aria-busy="loading" :class="{ 'video-grid': kind === 'video', 'product-list': kind === 'product' }">
      <component :is="entry.link ? 'a' : 'article'" v-for="entry in kind === 'video' ? visible : []" :id="`article-${entry.id}`" :key="entry.id" class="video-card" :class="{ pinned: entry.pinned && visible[0] === entry }" :href="entry.link || undefined" :target="entry.link.startsWith('http') ? '_blank' : undefined" rel="noopener">
        <span class="video-cover"><img v-if="hasCover(entry)" @error="hideCover" :src="entry.coverUrl" :alt="entry.title" loading="lazy" decoding="async"><span v-else class="cover-fallback">暂无封面</span><i v-if="entry.link" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M7 4 20 12 7 20Z"/></svg></i></span>
        <span class="video-card-copy"><b>{{ entry.title }}<span v-if="entry.link?.startsWith('http')" class="video-external" aria-label="在新窗口播放"> ↗</span></b><span class="video-byline"><em v-if="entry.videoAuthorName">{{ entry.videoAuthorName }}</em><time>{{ dateLabel(entry) }}</time></span><small v-if="!entry.link">暂无播放链接</small></span>
      </component>
      <component :is="kind === 'news' ? 'router-link' : 'article'" v-for="entry in kind !== 'video' ? visible : []" :id="`article-${entry.id}`" :key="entry.id" :to="kind === 'news' ? `/news/${entry.id}` : undefined" class="list-entry" :class="{ pinned: entry.pinned && visible[0] === entry, 'without-cover': !hasCover(entry) }" @click.capture="rememberRow($event, entry.id)">
        <img v-if="hasCover(entry)" @error="hideCover" :src="entry.coverUrl" :alt="entry.title" loading="lazy" decoding="async">
        <div class="news-copy">
          <div class="entry-meta"><strong v-if="entry.pinned && visible[0] === entry">置顶</strong><span>{{ entry.category }}</span><time>{{ dateLabel(entry) }}</time></div>
          <h2>{{ entry.title }}</h2>
          <p v-if="shortCopy(entry)" class="summary">{{ shortCopy(entry) }}</p>
          <footer v-if="kind === 'product' && entry.link">
            <a :href="entry.link" :target="entry.link.startsWith('http') ? '_blank' : undefined" rel="noopener">{{ entry.link.startsWith('http') ? '前往产品页 ↗' : '查看产品 →' }}</a>
          </footer>
        </div>
      </component>
      <SiteLoading v-if="loading && !visible.length">正在读取已发布内容…</SiteLoading>
      <div v-else-if="!visible.length" class="empty" :class="{ 'load-failed': loadError }" role="status">
        <b>{{ loadError || pageCopy.empty }}</b>
        <button v-if="!loading && loadError" type="button" @click="retry++">重试</button>
        <button v-else-if="!loading && (search || category)" type="button" @click="clearFilters">清除筛选</button>
      </div>
    </main>
    </template>
  </div>
</template>

<style scoped>
.news-page{min-height:100%;padding:0 clamp(18px,4vw,64px) 56px;font-family:'Microsoft YaHei','微软雅黑',sans-serif}.news-page>header{display:flex;align-items:flex-end;justify-content:space-between;gap:20px;padding:34px 0 22px}.news-page>header small{color:#52c4cb;font:900 14px monospace;letter-spacing:.2em}.news-page h1{margin:6px 0;font-size:32px}.news-page>header p{margin:0;color:#7c898f;font-size:14px}.news-page>header input{width:min(320px,38vw);padding:11px;border:1px solid #35424a;background:#080e13;color:#fff}.category-tabs{display:flex;overflow-x:auto;border:1px solid #35424a;background:#0a1117}.category-tabs button{display:flex;align-items:center;justify-content:center;gap:7px;min-width:120px;padding:12px 16px;border:0;background:transparent;color:#7d898f;font-weight:900;white-space:nowrap}.category-tabs button.active{background:#243036;color:#f0d06f}.category-tabs span{display:grid;min-width:18px;height:18px;place-items:center;border-radius:9px;background:#18232a;color:#65cbd0;font-size:14px}.news-list{margin-top:14px;border:1px solid #35424a;background:#0f171f}.news-list article{display:grid;grid-template-columns:minmax(180px,300px) 1fr;min-height:230px;border-bottom:1px solid #35424a}.news-list article:last-child{border-bottom:0}.news-list article>img{width:100%;height:100%;max-height:320px;object-fit:cover}.news-copy{padding:26px}.news-list time{color:#d9b65f;font-size:14px;font-weight:900}.news-list h2{margin:8px 0;font-size:23px}.news-list p{color:#8c979c;font-size:14px;line-height:1.8;white-space:pre-wrap}.summary{display:-webkit-box;overflow:hidden;-webkit-box-orient:vertical;-webkit-line-clamp:3}.news-list details{margin-top:16px;color:#c9d0cd}.news-list summary{cursor:pointer;color:#56c4cb;font-size:14px;font-weight:900}.news-body{padding:12px;border-left:2px solid #4daeb5;background:#0a1116;color:#bcc4c1!important}.news-copy footer{display:flex;justify-content:space-between;margin-top:20px;color:#56c4cb;font-size:14px;font-weight:900}.news-copy footer a{color:#e1c36e;text-decoration:none}.pinned{box-shadow:inset 3px 0 #d6b85e}.empty{display:flex;min-height:320px;flex-direction:column;align-items:center;justify-content:center;color:#707d84;text-align:center}.empty b{color:#9aa3a7}.empty span{margin-top:6px;font-size:14px}@media(max-width:700px){.news-page{padding:0 12px 48px}.news-page>header{align-items:stretch;flex-direction:column}.news-page>header input{box-sizing:border-box;width:100%}.news-list article{grid-template-columns:1fr}.news-list article>img{max-height:210px}.news-copy{padding:20px}}
.content-page-actions{display:flex;align-items:center;gap:12px}.content-page-actions>a{padding:10px 14px;border:1px solid #d9bb69;color:#e3c779;font-size:14px;font-weight:900;text-decoration:none}@media(max-width:700px){.content-page-actions{align-items:stretch;flex-direction:column}.content-page-actions>a{text-align:center}}
.news-list:not(.video-grid):not(.product-list) article>img{align-self:start;width:100%;height:auto;max-width:100%;max-height:none;object-fit:contain;background:#080e13}.news-list.product-list article>img{aspect-ratio:4/3;object-fit:contain}.news-list.video-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(300px,100%),1fr));gap:22px;padding:22px;border:0;background:transparent}.video-card{display:flex!important;min-width:0;min-height:0!important;flex-direction:column;border:1px solid #35424a!important;background:#0f171f;color:#fff;text-decoration:none}.video-cover{position:relative;display:block;width:100%;aspect-ratio:16/9;overflow:hidden;background:#111c23}.video-cover img{width:100%;height:100%;object-fit:cover}.video-cover i{position:absolute;right:16px;bottom:14px;display:grid;width:42px;height:42px;place-items:center;border:1px solid #e0c26d;border-radius:50%;background:rgba(4,9,12,.75);color:#e0c26d;font-style:normal}.video-card-copy{display:flex;min-width:0;min-height:104px;flex-direction:column;gap:8px;padding:18px}.video-card-copy b{display:-webkit-box;overflow:hidden;overflow-wrap:anywhere;font-size:18px;line-height:1.45;-webkit-box-orient:vertical;-webkit-line-clamp:2}.video-card-copy em{overflow:hidden;color:#c4ccce;font-size:14px;font-style:normal;text-overflow:ellipsis;white-space:nowrap}@media(max-width:640px){.news-list.video-grid{grid-template-columns:1fr;padding:0}.video-card-copy{min-height:92px}}
.news-list .list-entry{display:grid;grid-template-columns:minmax(180px,300px) 1fr;min-height:230px;border-bottom:1px solid #35424a;color:inherit;text-decoration:none}.news-list .list-entry:last-of-type{border-bottom:0}.news-list:not(.product-list) .list-entry>img{align-self:start;width:100%;height:auto;max-width:100%;max-height:none;object-fit:contain;background:#080e13}.news-list.product-list .list-entry>img{aspect-ratio:4/3;object-fit:contain}.news-list a.list-entry:hover{background:#151f27}.news-copy footer>b{color:#e1c36e;font-size:14px}.detail-page-head{align-items:center!important}.back-to-list{padding:11px 16px;border:1px solid #d9bb69;color:#e3c779;font-size:14px;font-weight:900;text-decoration:none}.news-detail{width:min(1040px,100%);margin:8px auto 0;border:1px solid #35424a;background:#101820}.detail-cover{display:block;width:100%;height:auto;max-width:100%;max-height:none;object-fit:contain;background:#080e13}.news-detail>article{padding:clamp(28px,6vw,76px)}.news-detail>article>header{display:flex;justify-content:space-between;gap:20px;padding-bottom:18px;border-bottom:1px solid #35424a;color:#d9b65f;font-size:14px;font-weight:900}.detail-summary{margin:25px 0;padding:18px 20px;border-left:3px solid #58c7ce;background:#0b1218;color:#b9c2c4;font-size:15px;line-height:1.8}.detail-body{color:#d4d9d8}.news-detail>article>footer{margin-top:32px;padding-top:20px;border-top:1px solid #35424a;text-align:right}.news-detail>article>footer a{color:#e1c36e;font-weight:900;text-decoration:none}.missing-detail{display:grid;min-height:460px;place-items:center;align-content:center;gap:18px;border:1px solid #35424a;background:#101820}.missing-detail a{color:#e1c36e}@media(max-width:700px){.news-list .list-entry{grid-template-columns:1fr}.news-detail>article{padding:24px 18px}.news-detail>article>header{flex-direction:column}.detail-page-head{align-items:stretch!important}.back-to-list{text-align:center}}
@media(max-width:700px),(pointer:coarse){.news-copy footer a{display:inline-flex;min-height:38px;align-items:center;padding:0 8px}}
@media(max-width:520px){.news-page{padding:0 12px 42px}.news-page>header{gap:10px;padding:20px 0 14px}.news-page>header small{font-size:11px}.news-page h1{margin:4px 0;font-size:26px}.news-page>header p,.content-page-actions>a{font-size:12px}.news-page>header input{padding:10px;font-size:12px}.category-tabs button{min-width:98px;min-height:44px;padding:9px 11px;font-size:12px}.category-tabs span{min-width:16px;height:16px;font-size:10px}.news-list{margin-top:10px}.news-copy{padding:15px}.news-list time,.news-list p,.news-list summary,.news-copy footer,.empty span{font-size:12px}.news-list h2{margin:6px 0;font-size:19px}.news-list article,.news-list .list-entry{min-height:0}.detail-page-head{padding-bottom:12px!important}.back-to-list{padding:9px 12px;font-size:12px}.news-detail>article{padding:18px 14px}.detail-summary{margin:16px 0;padding:13px 14px;font-size:13px}.news-detail>article>header{font-size:12px}}

/* Shared public lists. Keep the artwork and the title on one reading line. */
.news-page {
  box-sizing: border-box;
  width: min(100%, 1430px);
  margin: auto;
  color: #edf1ee;
  --accent: #72d5d1;
  --gold: #e3c680;
  --line: #36505a9c;
}
.news-page > header small { color: var(--accent); font-family: inherit }
.news-page > header h1 { margin: 3px 0 0; font-size: clamp(26px,2.4vw,36px); line-height: 1.3; overflow-wrap: anywhere }
.news-page > header input { min-height: 44px; font: inherit; font-size: 16px; background: #09141bcc; border-color: #38505b }
.news-page .content-page-actions > a, .news-page .back-to-list {
  display: inline-flex; align-items: center; min-height: 44px; width: fit-content;
  padding: 0; color: var(--accent); font-size: 14px; border: 0; background: none;
}
.news-page .category-tabs {
  gap: 12px;
  background: transparent;
  border: 0;
  border-bottom: 1px solid var(--line);
}
.news-page .category-tabs button {
  min-width: max-content;
  min-height: 44px;
  padding: 0 12px;
  font: inherit;
  font-size: 14px;
  font-weight: 700;
  color: #afbdc3;
  border-bottom: 2px solid transparent;
}
.news-page .category-tabs button.active {
  color: #ecfffc;
  border-color: var(--accent);
  background: linear-gradient(0deg,#22525b88,transparent);
}
.news-page .category-tabs button span { background: transparent; color: var(--accent); font-variant-numeric: tabular-nums }
.news-page .news-list { border: 0; background: none; margin-top: 0 }
.news-page .news-list .list-entry {
  align-items: center;
  grid-template-columns: minmax(160px,23%) minmax(0,1fr);
  gap: clamp(18px,2.2vw,36px);
  padding: 20px 0;
  min-height: 0;
  box-shadow: none;
  border-color: var(--line);
}
.news-page .news-list .list-entry.pinned { grid-template-columns: minmax(220px,34%) minmax(0,1fr) }
.news-page .news-list.product-list .list-entry { grid-template-columns: minmax(200px,30%) minmax(0,1fr) }
.news-page .news-list .list-entry.without-cover { grid-template-columns: 1fr }
.news-page .news-list .news-copy { padding: 0; min-width: 0; overflow-wrap: anywhere }
.news-page .news-list .list-entry > img { aspect-ratio: auto 16/9; max-width: 100%; object-fit: contain }
.news-page .news-list.product-list .list-entry > img { height: auto; max-height: none; aspect-ratio: 4/3; object-fit: contain; background: #091116 }
.news-page .news-list h2 { margin: 7px 0 0; line-height: 1.4; font-size: clamp(17px,1.5vw,22px) }
.news-page .list-entry.pinned h2 { font-size: clamp(20px,1.9vw,28px) }
.news-page .news-list p.summary { margin: 7px 0 0; line-height: 1.65; color: #b4c3cb; font-size: 14px; -webkit-line-clamp: 2 }
.news-page .news-copy footer { margin: 6px 0 0 }
.news-page .news-copy footer a { display: inline-flex; min-height: 44px; align-items: center; padding: 0; color: var(--gold) }
.entry-meta,.article-meta,.video-byline { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 14px; color: var(--accent); font-size: 13px; font-weight: 600 }
.entry-meta strong { color: var(--gold) }
.news-page .news-list time,.article-meta time { color: #a4b5bd; font-size: 13px; font-weight: 500; font-variant-numeric: tabular-nums; white-space: nowrap }
.news-page .news-list.video-grid { gap: 20px; margin-top: 20px }
.news-page .video-grid .video-card { border: 0!important; background: transparent; box-shadow: none }
.news-page .video-card .video-card-copy { padding: 12px 0 14px; min-height: 0; gap: 5px; border-bottom: 1px solid var(--line) }
.news-page .video-card .video-byline { justify-content: space-between }
.news-page .video-card-copy em { color: var(--accent); font-size: 13px; max-width: 100% }
.news-page .video-cover i { border: 1px solid #dfc785aa; background: #09141ce6; width: 36px; height: 36px; right: 12px; bottom: 12px }
.video-cover svg { width: 19px; height: 19px; fill: var(--gold) }
.news-page .video-external { color: var(--gold); font-size: .86em }
.cover-fallback { display: grid; place-items: center; height: 100%; color: #a4b5bd }
.news-page .detail-page-head { display: grid; width: min(100%,900px); margin: auto; padding-block: 12px 22px; gap: 10px; grid-template-columns: minmax(0,1fr) }
.news-page .article-meta { margin-top: 10px }
.news-page .news-detail { width: min(100%,900px); border: 0; background: none; margin-top: 0 }
.news-page .news-detail > article { max-width: 44em; margin: 0 auto; padding: 24px 0; font-size: clamp(16px,1.22vw,18px); line-height: 1.9; overflow-wrap: anywhere }
.news-page .news-detail .detail-summary { margin: 0 0 20px; padding: 0 0 14px; border: 0; border-bottom: 1px solid var(--line); background: transparent; color: #abbec6 }
.news-page .news-detail .detail-body { font-size: inherit; line-height: inherit; font-weight: 400 }
.news-page :is(.empty,.missing-detail) button { min-height: 44px; color: var(--accent); border: 0; background: transparent; cursor: pointer }
.news-page :is(a,input,button):focus-visible { outline: 2px solid #f9de97; outline-offset: -2px }
@media (hover:hover) {
  .news-page .news-list a.list-entry:hover { background: linear-gradient(90deg,#16364255,transparent) }
  .news-page a:is(.video-card,.list-entry):hover :is(b,h2) { color: var(--gold) }
  .news-page a.video-card:hover i { background: #203641; border-color: var(--gold) }
}
@media (prefers-reduced-motion:no-preference) {
  .news-page :is(h2,.video-card-copy b,.category-tabs button,.video-cover i) { transition: color .16s, border-color .16s, background-color .16s }
}
@media (max-width: 700px) {
  .news-page > header:not(.detail-page-head) { display: grid; grid-template-columns: minmax(0,1fr) auto; gap: 10px 8px; align-items: center; padding: 16px 0 8px }
  .news-page .content-page-actions { display: contents }
  .news-page .content-page-actions input { width: 100%; grid-column: 1/-1; box-sizing: border-box }
  .news-page .category-tabs { gap: 4px }
  .news-page .category-tabs button { padding: 0 9px; font-size: 13px }
  .news-page .news-list .list-entry { grid-template-columns: 30% minmax(0,1fr); gap: 12px; padding: 16px 0 }
  .news-page .news-list .list-entry:is(.pinned,.without-cover), .news-page .news-list.product-list .list-entry { grid-template-columns: minmax(0,1fr) }
  .news-page .news-list .list-entry:not(.pinned) > img { align-self: center }
  .news-page .news-list h2 { font-size: 16px; margin-top: 4px }
  .news-page .list-entry.pinned h2,.news-page .product-list h2 { font-size: 19px }
  .news-page .news-list p.summary { font-size: 13px; margin-top: 4px }
  .news-page .news-list time,.news-page .entry-meta { font-size: 12px; gap: 4px 8px }
  .news-page .news-list.product-list .news-copy { position: relative }
  .news-page .news-list.product-list footer { margin: 0 }
  .news-page .news-list.video-grid { grid-template-columns: 1fr; margin-top: 16px }
  .news-page .detail-page-head { padding: 6px 0 16px; gap: 6px }
  .news-page .news-detail > article { padding: 18px 0 }
}

</style>


