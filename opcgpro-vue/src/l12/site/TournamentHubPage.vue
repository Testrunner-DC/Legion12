<script setup lang="ts">
import './tournamentSilver.css'
import './tournamentSilver.mobile.css'
import { careerFinish } from './tournamentResults'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { authState, hasPermission, platformRequest, platformState, publicTournamentApi, tournamentApi, tournamentEligibilityApi, type TournamentEligibility, type TournamentCareer, type TournamentSummaryPage, type TournamentSummary, type PublicTournamentSummary } from '@/l12/platform'
import { tournamentFormatText, tournamentStatusText } from '@/l12/tournamentLabels'
import TournamentCreateWizard from './TournamentCreateWizard.vue'
import TournamentSummaryList from './TournamentSummaryList.vue'
import { tournamentHubSection, type TournamentHubSection as Section } from './tournamentHubNavigation'
import { createVisibleResourceRead } from '../visibleResourceRead'

const reporting = ref(false)
async function exportReport(days: number) {
  if (reporting.value || !hasPermission('tournaments.manage')) return
  const owner = platformState.token
  reporting.value = true
  try {
    const report = await platformRequest('/api/tournaments/participation-report?offsetDays=' + days, { cache: 'no-store' })
    if (disposed || !owner || owner !== platformState.token || !hasPermission('tournaments.manage')) return
    const link = document.createElement('a')
    const url = URL.createObjectURL(new Blob([JSON.stringify(report, null, 2)], { type: 'application/json' }))
    link.href = url
    link.download = 'tournament-' + (days ? 'previous' : 'recent') + '-30-days.json'
    link.click()
    window.setTimeout(() => URL.revokeObjectURL(url), 1000)
  } catch {
    if (!disposed && owner === platformState.token) notice.value = '无法导出赛事参与报表，请核对权限后重试。'
  } finally { reporting.value = false }
}
const route = useRoute(); const router = useRouter()
const section = ref<Section>(tournamentHubSection(route.query.section)); const search = ref(''); const format = ref(''); const timeRange = ref('')
const filtered = computed(() => Boolean(search.value || format.value || timeRange.value))
const loadFailed = ref(false)
function clearFilters() {
  search.value = ''
  format.value = ''
  timeRange.value = ''
  page.value = 1
}
const loading = ref(false); const notice = ref(''); const page = ref(1)
const emptyResult = () => ({ platformVersion: 0, items: [], page: 1, pageSize: 24, total: 0, totalPages: 0 })
const result = ref<Omit<TournamentSummaryPage, 'items'> & { items: Array<TournamentSummary | PublicTournamentSummary> }>(emptyResult())
const identity = computed(() => authState.verified && platformState.account && !platformState.account.mustChangePassword && !platformState.account.mustChangeUsername ? platformState.token : '')
const sectionOptions = computed(() => identity.value ? [['discover','发现赛事'],['mine','我的赛事'],['history','历史赛事'],['host','主办管理']] as const : [['discover','发现赛事'],['history','历史赛事']] as const)
const career = ref<TournamentCareer | null>(null)
const careerPage = ref(1)
let searchTimer: number | undefined
let generation = 0; let careerGeneration = 0; let disposed = false
const onResource = () => { visibleTournamentRead.request() }
const onVisibility = () => { visibleTournamentRead.request(); visibleCareerRead.wake() }

async function load() {
  const current = ++generation; const requestedIdentity = identity.value
  if (!requestedIdentity && section.value !== 'discover' && section.value !== 'history') { login(section.value); return }
  if (section.value === 'create') return
  loading.value = true; loadFailed.value = false; notice.value = ''
  try {
    const now = new Date(); const days = Number(timeRange.value)
    const query = { search: search.value.trim(), format: format.value, page: page.value, pageSize: 24, startFrom: days ? now.toISOString() : undefined, startTo: days ? new Date(now.getTime() + days * 86_400_000).toISOString() : undefined }
    const value = requestedIdentity ? await tournamentApi.summaries({ ...query, section: section.value }) : { platformVersion: 0, ...await publicTournamentApi.summaries({ ...query, section: section.value as 'discover' | 'history' }) }
    if (!disposed && current === generation && requestedIdentity === identity.value) result.value = value
  } catch (error) { if (!disposed && current === generation) { loadFailed.value = true; notice.value = error instanceof Error ? error.message : '赛事加载失败' } }
  finally { if (!disposed && current === generation) loading.value = false }
}
async function loadCareer() {
  const current = ++careerGeneration; const requestedIdentity = identity.value
  if (!requestedIdentity || section.value !== 'mine') return
  try { const value = await tournamentApi.career({ page: careerPage.value, pageSize: 12 }); if (!disposed && current === careerGeneration && requestedIdentity === identity.value) career.value = value }
  catch (error) { if (!disposed && current === careerGeneration) notice.value = error instanceof Error ? error.message : '赛事履历加载失败' }
}
function login(value: Section = section.value) { void router.push({ name: 'me', query: { redirect: router.resolve({ path: '/battle/tournaments', query: { ...route.query, section: value } }).fullPath } }) }
function invalidateTournamentRead() {
  ++generation; result.value = emptyResult(); loading.value = true
}
const visibleTournamentRead = createVisibleResourceRead({
  visible: () => document.visibilityState === 'visible', invalidate: invalidateTournamentRead, load,
})
const visibleCareerRead = createVisibleResourceRead({
  visible: () => document.visibilityState === 'visible',
  invalidate: () => { ++careerGeneration; career.value = null }, load: loadCareer,
})
function switchSection(value: Section) {
  if (!identity.value && value !== 'discover' && value !== 'history') { login(value); return }
  section.value = value; page.value = 1
  const { code: _code, ...query } = route.query
  void router.replace({ query: { ...query, section: value } })
}
function open(code: string) { void router.push(`/battle/tournaments/${encodeURIComponent(code)}`) }
watch(() => route.query.section, value => {
  const next = tournamentHubSection(value)
  if (section.value !== next) { section.value = next; page.value = 1 }
})
watch(section, value => { if (value === 'history') timeRange.value = '' })
watch([format, timeRange], () => { page.value = 1 })
watch([section, format, timeRange, page], () => { window.clearTimeout(searchTimer); visibleTournamentRead.request(); if (section.value === 'mine') visibleCareerRead.request() })
watch(identity, () => {
  loadFailed.value = false
  ++generation; ++careerGeneration; result.value = emptyResult(); career.value = null; notice.value = ''; loading.value = false
  if (!identity.value && section.value !== 'discover' && section.value !== 'history') { section.value = 'discover'; void router.replace({ query: { ...route.query, section: 'discover' } }) }
  visibleTournamentRead.request()
  visibleCareerRead.request()
}, { flush: 'sync' })
watch(() => JSON.stringify([platformState.account?.role, platformState.account?.permissionVersion, platformState.account?.permissions ?? []]),
  () => { visibleTournamentRead.request(); visibleCareerRead.request() }, { flush: 'sync' })
watch(careerPage, () => visibleCareerRead.request())
watch(search, () => {
  window.clearTimeout(searchTimer)
  searchTimer = window.setTimeout(() => {
    if (page.value === 1) visibleTournamentRead.request()
    else page.value = 1
  }, 250)
})
onMounted(async () => {
  window.addEventListener('l12-resource-tournaments', onResource); document.addEventListener('visibilitychange', onVisibility)
  if (typeof route.query.code === 'string' && route.query.code) { open(route.query.code); return }
  visibleTournamentRead.request()
  visibleCareerRead.request()
})
onBeforeUnmount(() => { visibleTournamentRead.dispose(); visibleCareerRead.dispose(); disposed = true; ++generation; ++careerGeneration; window.removeEventListener('l12-resource-tournaments', onResource); document.removeEventListener('visibilitychange', onVisibility); window.clearTimeout(searchTimer) })

// 赛事资质（用户 2026-11-26）：创建赛事需要资质；普通账号在赛事中心自助申请，管理员审核或直接授予。
const eligibility = ref<TournamentEligibility | null>(null)
const eligibilityReason = ref('')
const eligibilityBusy = ref(false)
// 用户 2026-11-27：申请改成弹框内填写，不再长期占一栏；已获得后只在创建赛事按钮左侧标一行。
const eligibilityDialogOpen = ref(false)
// Focus returns to the trigger on close.  Captured at the call sites instead of a
// top-level watch: this page's contract harness executes the script with its own context.
let eligibilityOpener: HTMLElement | null = null
function rememberEligibilityOpener() {
  if (typeof document === 'undefined') return
  eligibilityOpener = (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
}
function openEligibilityDialog() {
  if (!identity.value || eligibility.value?.status === 'pending') return
  eligibilityReason.value = ''
  rememberEligibilityOpener()
  eligibilityDialogOpen.value = true
}
function closeEligibilityDialog() {
  eligibilityDialogOpen.value = false
  const opener = eligibilityOpener
  eligibilityOpener = null
  if (typeof document === 'undefined' || !opener) return
  requestAnimationFrame(() => { if (opener.isConnected && opener.getClientRects().length) opener.focus() })
}
function handleEligibilityKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') closeEligibilityDialog()
}
async function refreshEligibility() {
  if (!identity.value) { eligibility.value = null; return }
  try { eligibility.value = await tournamentEligibilityApi.self() } catch { eligibility.value = null }
}
async function submitEligibility() {
  if (eligibilityBusy.value) return
  eligibilityBusy.value = true
  try {
    eligibility.value = await tournamentEligibilityApi.apply(eligibilityReason.value.trim())
    eligibilityReason.value = ''
    eligibilityDialogOpen.value = false
  } catch (error) { eligibility.value = eligibility.value; console.warn('eligibility apply failed', error) }
  finally { eligibilityBusy.value = false }
}
function openCreateOrEligibility() {
  if (!identity.value) { switchSection('create'); return }
  if (eligibility.value?.effective) { switchSection('create'); return }
  openEligibilityDialog()
}
onMounted(() => { void refreshEligibility() })
</script>

<template>
  <main class="hub-page" data-events :data-section="section">
    <header class="page-head">
      <div><small>{{ section === 'create' ? 'CREATE TOURNAMENT' : 'TOURNAMENTS' }}</small><h1>{{ section === 'create' ? '创建赛事' : '赛事中心' }}</h1></div>
      <div class="page-head-actions">
        <b v-if="identity && eligibility?.effective" class="eligibility-badge">已获得赛事资质</b>
        <b v-else-if="identity && eligibility?.status === 'pending'" class="eligibility-badge pending">赛事资质待审核</b>
        <b v-else-if="identity && eligibility?.status === 'rejected'" class="eligibility-badge rejected">资质申请已驳回</b>
        <details v-if="identity && hasPermission('tournaments.manage')">
          <summary>参赛报表</summary>
          <p>按首轮实际开始的 UTC 日期汇总，仅导出脱敏统计。缺少记录或分母时比率为空。</p>
          <button :disabled="reporting" @click="exportReport(0)">最近 30 个完整日</button>
          <button :disabled="reporting" @click="exportReport(30)">前 30 日（含复参）</button>
        </details>
        <button class="primary create-button" type="button" @click="openCreateOrEligibility">{{ !identity ? '登录举办赛事' : (eligibility?.effective ? '创建赛事' : (eligibility?.status === 'pending' ? '等待资质审核' : '申请赛事资格')) }}</button>
      </div>
    </header>
    <nav class="section-tabs" :class="{ 'public-tabs': !identity }" aria-label="赛事分类"><button v-for="item in sectionOptions" :key="item[0]" :class="{active: section === item[0]}" :aria-current="section === item[0] ? 'page' : undefined" @click="switchSection(item[0])">{{ item[1] }}</button></nav>
    <section v-if="section === 'create' && identity" class="panel create-panel"><TournamentCreateWizard @created="value => open(value.code)" /></section>
    <template v-else>
      <template v-if="section === 'mine' && career">
        <section v-horizontal-scroll-arrows="'赛事生涯概览'" class="career" aria-label="赛事生涯概览"><article><small>参赛</small><b>{{ career.participated }}</b><span>累计赛事</span></article><article><small>主办</small><b>{{ career.organized }}</b><span>运营赛事</span></article><article><small>执裁</small><b>{{ career.refereed }}</b><span>裁判记录</span></article><article><small>总战绩</small><b>{{ career.wins }}胜 {{ career.losses }}负 {{ career.draws }}平</b><span>已完成对局</span></article></section>
        <section class="career-history panel"><header><div><small>CAREER</small><h2>个人赛事履历</h2></div><span>共 {{ career.total }} 条</span></header><button v-for="item in career.items" :key="item.tournamentId" type="button" @click="open(item.code)"><span class="career-name"><b>{{ item.name }}</b><small v-if="item.organized">主办</small><small v-else-if="item.refereed">裁判</small><small v-else>参赛者</small></span><span><small>状态与赛制</small>{{ tournamentStatusText(item.status) }} · {{ tournamentFormatText(item.format) }}</span><span><small>个人战绩</small>{{ item.wins }}胜 {{ item.losses }}负 {{ item.draws }}平<span v-if="item.finish" class="career-finish">{{ careerFinish(item.finish) }}</span><span v-else-if="item.finalRank && item.format !== 'single'"> · {{ item.format === 'swiss-cut' ? '瑞士' : '最终' }}第 {{ item.finalRank }} 名</span></span><b class="career-open" aria-hidden="true">→</b></button><footer v-if="career.totalPages > 1" class="pager"><button :disabled="careerPage <= 1" @click="careerPage--">上一页</button><span>第 {{ careerPage }} / {{ career.totalPages }} 页</span><button :disabled="careerPage >= career.totalPages" @click="careerPage++">下一页</button></footer></section>
      </template>
      <section class="event-filters" aria-label="筛选赛事">
        <div class="toolbar" :class="{ historical: section === 'history' }">
          <label class="search-field"><span>搜索</span><input v-model="search" type="search" placeholder="搜索赛事名称、代码或主办者"></label>
          <label><span>赛制</span><select v-model="format">
            <option value="">全部赛制</option><option value="single">单败淘汰</option><option value="swiss">瑞士轮</option><option value="swiss-cut">瑞士轮 + Cut</option>
          </select></label>
          <label v-if="section !== 'history'"><span>时间</span><select v-model="timeRange">
            <option value="">全部时间</option><option value="7">未来 7 天</option><option value="30">未来 30 天</option>
          </select></label>
          <div class="filter-meta">
            <span role="status">{{ loading ? '加载中' : loadFailed ? '加载失败' : '共 ' + result.total + ' 场' }}</span>
            <button v-if="filtered" type="button" @click="clearFilters">清除筛选</button>
          </div>
        </div>
      </section>
      <p v-if="notice" class="notice" role="status" aria-live="polite">{{ notice }}</p>
      <button v-if="loadFailed" type="button" class="retry" @click="visibleTournamentRead.request()">重新加载赛事</button>
      <TournamentSummaryList v-else :items="result.items" :loading="loading" @open="open">
        <template #empty>
          <strong>{{ filtered ? '没有符合条件的赛事' : section === 'history' ? '暂无历史赛事' : section === 'mine' ? '暂无参与中的赛事' : section === 'host' ? '暂无主办的赛事' : '暂无开放的赛事' }}</strong>
          <button v-if="!filtered && section !== 'history'" type="button" @click="switchSection('history')">查看历史赛事</button>
          <button v-else-if="!filtered" type="button" @click="switchSection('discover')">发现赛事</button>
          <span v-else>请更换关键词或清除筛选。</span>
        </template>
      </TournamentSummaryList>
      <footer v-if="!loadFailed && result.totalPages > 1" class="pager"><button :disabled="page <= 1" @click="page--">上一页</button><span>第 {{ page }} / {{ result.totalPages }} 页</span><button :disabled="page >= result.totalPages" @click="page++">下一页</button></footer>
    </template>
    <Teleport to="body">
      <div v-if="eligibilityDialogOpen" class="eligibility-overlay" @click.self="closeEligibilityDialog" @keydown="handleEligibilityKeydown">
        <section class="eligibility-dialog" role="dialog" aria-modal="true" aria-label="申请赛事资质">
          <header><h2>申请赛事资质</h2><button type="button" aria-label="关闭" @click="closeEligibilityDialog">×</button></header>
          <p>创建赛事需要赛事资质。请说明办赛计划（赛制、场次与预计人数），管理员审核通过后即可创建赛事。</p>
          <textarea v-model="eligibilityReason" maxlength="500" aria-label="申请原因" placeholder="申请原因（不少于 10 字，例如赛制、场次与预计人数）"></textarea>
          <footer><button type="button" @click="closeEligibilityDialog">取消</button><button class="primary" type="button" :disabled="eligibilityBusy || eligibilityReason.trim().length < 10" @click="submitEligibility">提交申请</button></footer>
        </section>
      </div>
    </Teleport>
  </main>
</template>

<style scoped>
.career-finish{display:block;margin-top:4px;font-weight:600;white-space:normal;line-height:1.5}
.hub-page{box-sizing:border-box;max-width:1320px;margin:0 auto;padding:30px clamp(18px,3vw,42px) 64px;display:grid;gap:18px;font-family:'Microsoft YaHei','微软雅黑',sans-serif;color:var(--l12-ui-text)}.page-head{display:flex;align-items:flex-end;justify-content:space-between;gap:24px;padding-bottom:18px;border-bottom:1px solid var(--l12-ui-line)}.page-head h1{margin:5px 0;font-size:clamp(28px,3vw,38px);line-height:1.15}.page-head p{max-width:680px;margin:0;color:var(--l12-ui-text-muted);font-size:14px}.page-head small,.filter-heading small,.career-history header small{color:var(--l12-ui-info);font:900 12px ui-monospace,monospace;letter-spacing:.16em}.hub-page button{min-height:40px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text-soft);font:800 14px inherit;cursor:pointer}.hub-page button:disabled{cursor:not-allowed;opacity:.45}.create-button{min-width:126px;padding:0 20px}.section-tabs{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:5px;padding:5px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-md);background:rgba(7,13,18,.86)}.section-tabs button{border-color:transparent;background:transparent}.section-tabs button:hover{background:var(--l12-ui-panel-raised);color:var(--l12-ui-text)}.section-tabs .active{border-color:var(--l12-ui-accent-line);background:#302713;color:#f2d779}.panel{padding:18px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-md);background:linear-gradient(145deg,var(--l12-ui-panel-raised),var(--l12-ui-panel));box-shadow:var(--l12-ui-shadow-panel)}.create-panel{padding:clamp(16px,3vw,28px)}.career{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:8px}.career article{display:grid;min-height:94px;gap:4px;padding:14px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-sm);background:linear-gradient(145deg,var(--l12-ui-panel-raised),var(--l12-ui-panel))}.career small,.career span{color:var(--l12-ui-text-muted);font-size:12px}.career b{color:var(--l12-ui-accent);font-size:23px}.career article:last-child b{font-size:18px}.career-history{display:grid;gap:8px}.career-history>header,.filter-heading{display:flex;align-items:flex-end;justify-content:space-between;gap:14px;margin-bottom:4px}.career-history h2,.filter-heading h2{margin:3px 0 0;font-size:18px}.career-history>header>span,.filter-heading>b{color:var(--l12-ui-text-muted);font-size:13px}.career-history>button{display:grid;grid-template-columns:minmax(180px,1.1fr) minmax(150px,.75fr) minmax(170px,.8fr) 30px;gap:14px;align-items:center;padding:12px 14px;text-align:left}.career-history>button:hover{border-color:var(--l12-ui-accent-line);background:var(--l12-ui-panel-raised)}.career-history>button>span{display:grid;gap:3px;overflow-wrap:anywhere;color:var(--l12-ui-text-soft);font-weight:700}.career-history button small{color:var(--l12-ui-text-muted);font-size:11px;font-weight:700}.career-name{grid-template-columns:1fr auto!important;align-items:center}.career-name small{padding:3px 6px;border:1px solid #32767a;border-radius:999px;color:#87dce0!important}.career-open{color:var(--l12-ui-accent);font-size:19px}.toolbar{display:grid;grid-template-columns:minmax(240px,1fr) minmax(160px,.35fr) minmax(160px,.35fr);gap:10px}.toolbar label{display:grid;gap:6px}.toolbar label>span{color:var(--l12-ui-text-muted);font-size:12px;font-weight:800}.toolbar input,.toolbar select{width:100%;min-height:42px;padding:9px 11px}.notice{margin:0;padding:12px 14px;border-left:3px solid var(--l12-ui-danger);background:#261218;color:#efb1b7}.pager{display:flex;justify-content:center;align-items:center;gap:12px}.pager button{min-width:92px}.pager span{color:var(--l12-ui-text-muted);font-size:13px}
@media(max-width:900px){.career{grid-template-columns:1fr 1fr}.career-history>button{grid-template-columns:1fr 1fr}.career-open{display:none}}
@media(max-width:700px){.hub-page{padding:18px 10px calc(42px + env(safe-area-inset-bottom));gap:12px}.page-head{align-items:flex-start;flex-direction:column;padding-bottom:14px}.page-head h1{font-size:28px}.create-button{width:100%;min-height:44px}.section-tabs{grid-template-columns:1fr 1fr}.section-tabs button,.hub-page button{min-height:44px}.toolbar input{min-height:48px}.toolbar select{height:48px;min-height:48px!important}.panel{padding:14px;box-shadow:none}.career{display:flex;gap:7px;overflow-x:auto;scroll-snap-type:x proximity}.career article{min-width:122px;min-height:82px;scroll-snap-align:start}.career-history>header,.filter-heading{align-items:flex-start}.career-history>button{grid-template-columns:1fr;padding:12px}.career-history>button>span{min-width:0}.career-name{grid-template-columns:1fr auto!important}.toolbar{grid-template-columns:1fr 1fr}.search-field{grid-column:1/-1}.pager{justify-content:space-between}.pager button{min-width:88px}}
@media(max-width:390px){.toolbar{grid-template-columns:1fr}.search-field{grid-column:auto}.career-history>header>span{display:none}}
</style>

<style scoped>
.page-head-actions{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
.eligibility-badge{padding:6px 10px;border:1px solid var(--l12-ui-accent-line);border-radius:var(--l12-ui-radius-sm);background:#302713;color:#f2d779;font:800 13px 'Microsoft YaHei','微软雅黑',sans-serif;white-space:nowrap}
.eligibility-badge.pending{border-color:var(--l12-ui-line-strong);background:var(--l12-ui-panel-raised);color:var(--l12-ui-text-soft)}
.eligibility-badge.rejected{border-color:#7a3b32;background:#33201d;color:#f0b3a8}
.eligibility-overlay{position:fixed;inset:0;z-index:1200;display:flex;align-items:center;justify-content:center;padding:20px;background:rgba(4,7,12,.72)}
.eligibility-dialog{box-sizing:border-box;width:min(560px,100%);display:grid;gap:14px;padding:20px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-md);background:linear-gradient(145deg,var(--l12-ui-panel-raised),var(--l12-ui-panel));box-shadow:var(--l12-ui-shadow-panel);font-family:'Microsoft YaHei','微软雅黑',sans-serif;color:var(--l12-ui-text)}
.eligibility-dialog header{display:flex;align-items:center;justify-content:space-between;gap:12px}
.eligibility-dialog h2{margin:0;font-size:20px}
.eligibility-dialog p{margin:0;font-size:14px;color:var(--l12-ui-text-muted)}
.eligibility-dialog textarea{min-height:120px;padding:10px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text);font:inherit;resize:vertical}
.eligibility-dialog footer{display:flex;justify-content:flex-end;gap:10px}
.eligibility-dialog button{min-height:40px;padding:0 16px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text-soft);font:800 14px inherit;cursor:pointer}
.eligibility-dialog button.primary{border-color:var(--l12-ui-accent-line);background:#302713;color:#f2d779}
.eligibility-dialog button:disabled{cursor:not-allowed;opacity:.45}
@media(max-width:700px){.page-head-actions{width:100%}.eligibility-badge{order:2}}
</style>
<style scoped>
.hub-page { gap: 14px; grid-template-columns: minmax(0,1fr) }
.hub-page .page-head { padding-bottom: 0; border: none; align-items: center; gap: 12px }
.page-head .eligibility-badge { padding: 0; border: none; background: none }
.hub-page .event-filters { min-width: 0 }
.hub-page .section-tabs {
  display: flex; gap: 0; border: 0; border-radius: 0;
  border-bottom: 1px solid var(--l12-ui-line); background: transparent; padding: 0;
}
.hub-page .section-tabs button { min-height: 44px; min-width: 0; flex: 0 1 155px; border: none; border-radius: 0; font-size: 15px }
.hub-page .section-tabs button.active {
  background: linear-gradient(transparent,#5febe81a);
  color: #f7fbf9; box-shadow: inset 0 -2px #59d6d5;
}
.toolbar { grid-template-columns: minmax(0,1fr) minmax(150px,21%) minmax(135px,18%) auto; align-items: center }
.toolbar.historical { grid-template-columns: minmax(0,1fr) minmax(150px,24%) auto }
.toolbar label { position: relative; min-width: 0 }
.toolbar label > span { position:absolute; width:1px; height:1px; overflow:hidden; clip-path:inset(50%) }
.toolbar :is(input,select) { box-sizing: border-box; min-width: 0; font-size: 14px }
.filter-meta { display: flex; gap: 12px; align-items: center; color: #a7babe; font-size: 13px; font-variant-numeric: tabular-nums }
.hub-page .filter-meta button,.hub-page .empty button,.hub-page .retry { min-height:44px; padding:0 4px; border:none; background:transparent; color:var(--l12-ui-info); font-size:14px }
.hub-page .retry { justify-self: start }
.hub-page .career-history { background: #0d1a22a8; border-inline: none; box-shadow: none }
@media(max-width:700px) {
  .hub-page { padding: 14px 12px 42px; gap: 10px }
  .hub-page .page-head { flex-flow: row wrap; gap: 5px 10px }
  .page-head h1 { font-size: 25px }
  .page-head small { font-size: 10px; letter-spacing: .12em }
  .page-head-actions { width: auto; flex: 1 0 auto; flex-wrap: wrap; justify-content: flex-end; gap: 4px 10px }
  .page-head-actions .create-button { width: auto; padding-inline: 11px; min-width: 0; font-size: 14px }
  .page-head-actions .eligibility-badge { font-size: 12px; order: 0 }
  .hub-page .section-tabs button { flex: 1 1 0; padding-inline: 0; font-size: clamp(13px,3.6vw,15px) }
  .toolbar,.toolbar.historical { grid-template-columns: repeat(2,minmax(0,1fr)); gap: 7px 8px }
  .toolbar .search-field { grid-column: 1/-1 }
  .toolbar input { font-size: 16px }
  .toolbar select { padding-inline: 8px; font-size: 14px }
  .filter-meta { grid-column: 1/-1; justify-content: space-between; min-height: 44px }
  .historical .filter-meta { grid-column: auto; justify-content: flex-end; flex-wrap:wrap; gap: 2px 6px }
}
</style>
