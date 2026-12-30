<script setup lang="ts">
import { rankedText } from '../i18n/ranked'
import { ui } from '../i18n/language'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { l12State } from '@/l12/net'
import RankedIdentityBadge from '@/l12/RankedIdentityBadge.vue'
import RankedPenaltyHistory from './RankedPenaltyHistory.vue'
import { alternateArtApi, authState, canAccessAdmin, changePassword, changeUsername, login, logout, mfaCapability as loadMfaCapability, PlatformRequestError, platformState, playerApi, rankedApi, refreshCurrentAccount, register, sessionApi, usernameChangeApi, type AlternateArt, type MfaCapability, type PlatformSession, type PlayerStatLine, type PlayerStatistics, type PlayerStatisticsRange, type RankedOverview, type UsernameChangeStatus } from '@/l12/platform'
import RankedMasterTitleRulesModal from './RankedMasterTitleRulesModal.vue'
import { masterProfileUrl } from '@/l12/specialAssets'
import { masterBackdrop } from '@/l12/masterBackdrop'
import { battleScene } from '@/l12/battleScene'
import CardImage from '@/l12/CardImage.vue'
import { useSectionScroll } from './useSectionScroll'
import UiButton from './UiButton.vue'
import UiNotice from './UiNotice.vue'
import TournamentReputationPanel from './TournamentReputationPanel.vue'
import { optionalLocalStorage as localStorage, optionalSessionStorage as sessionStorage, BrowserLoginStorageError } from '@/l12/browserStorage'

const publicHistory = computed(() => platformState.account?.publicHistory ?? true)
const historySaving = ref(false)
const historyNotice = ref('')
let historyGeneration = 0
watch(() => `${platformState.account?.id ?? ''}:${platformState.token}`, () => {
  historyGeneration++; historySaving.value = false; historyNotice.value = ''
})
onBeforeUnmount(() => { historyGeneration++ })
async function saveHistoryPreference() {
  if (historySaving.value || !platformState.account) return
  const generation = historyGeneration
  historySaving.value = true; historyNotice.value = ''
  try {
    await playerApi.setHistoryPreference(!publicHistory.value)
    if (generation === historyGeneration) historyNotice.value = publicHistory.value ? '战绩已公开' : '战绩已设为不公开'
  } catch (error) {
    if (generation === historyGeneration) historyNotice.value = error instanceof Error ? error.message : '公开设置保存失败，请重试'
  } finally { if (generation === historyGeneration) historySaving.value = false }
}
const canUseSandbox = computed(() => authState.verified && !!platformState.token && !!platformState.account?.id
  && !platformState.account.disabled && !platformState.account.deleted
  && !platformState.account.mustChangePassword && !platformState.account.mustChangeUsername)
const notice = ref('')
const authNotice = ref('')
const authMode = ref<'login' | 'register'>('login')
const auth = reactive({ username: '', password: '', currentPassword: '', newPassword: '' })
const usernameChange = reactive({ username: '', currentPassword: '' })
const usernameChangeNotice = ref('')
const renameStatus = ref<UsernameChangeStatus | null>(null)
const renameForm = reactive({ username: '', currentPassword: '', reason: '' })
const renameNotice = ref('')
const authBusy = ref(false)
const route = useRoute()
const router = useRouter()
const tutorialPreview = computed(() => {
  const redirect = route.query.redirect
  if (typeof redirect !== 'string' || !/^\/battle\/tutorial(?:\?|$)/.test(redirect)) return null
  return { path: '/tutorial/preview', query: router.resolve(redirect).query }
})
const profileNavigation = [
  { id: 'overview', label: '排位与战绩' },
  { id: 'collection', label: '收藏与偏好' }, { id: 'security', label: '账号与安全' },
] as const
const statisticsRanges: Array<{ id: PlayerStatisticsRange; label: string }> = [
  { id: '7d', label: '近 7 天' }, { id: '30d', label: '近 30 天' }, { id: 'season', label: '本赛季' },
]
const section = computed(() => platformState.account?.mustChangePassword ? 'security'
  : route.query.section === 'performance' ? 'overview'
  : profileNavigation.find(item => item.id === route.query.section)?.id ?? 'overview')
const statisticsRange = computed<PlayerStatisticsRange>(() =>
  statisticsRanges.some(item => item.id === route.query.range) ? route.query.range as PlayerStatisticsRange : 'season')
const deckSearch = ref('')
const deckRankedOnly = ref(false)
const deckResults = computed(() => {
  const keyword = deckSearch.value.trim().toLowerCase()
  return (playerStatistics.value?.decks ?? [])
    .filter(row => !keyword || [row.name,row.masterName].some(text => text.toLowerCase().includes(keyword)))
    .map(row => ({ ...row, line: deckRankedOnly.value ? row.ranked : row.overall }))
    .filter(row => row.line.games > 0)
    .sort((a,b) => b.line.games - a.line.games)
})
// Only consult the public catalog when deck results are visible. Historical
// statistics must remain usable if catalog art is missing or unavailable.
const deckList = ref<HTMLElement>()
const scenes = ref(new Map<string, string>())
watch(deckList, (list, _, cleanup) => {
  if (!list || scenes.value.size || typeof IntersectionObserver === 'undefined') return
  const observer = new IntersectionObserver(([entry]) => {
    if (!entry?.isIntersecting) return
    observer.disconnect()
    void import('@/l12/decks').then(module => module.loadDeckCatalog()).then(cards => {
      scenes.value = new Map(cards.filter(card => card.cardType === 'master').map(card => [card.id, battleScene(card.faction)]))
    }).catch(() => { /* Keep the original banner and recorded name. */ })
  })
  observer.observe(list)
  cleanup(() => observer.disconnect())
})
const statisticsRangeLabel = computed(() => statisticsRanges.find(item => item.id === statisticsRange.value)?.label ?? '本赛季')
const visitedPerformance = ref(false)
const sectionLoading = ref(false)
const sectionError = ref('')
useSectionScroll(() => platformState.account?.id ?? 'guest', () => !sectionLoading.value)
function switchProfileSection(next: string) {
  void router.push({ path: '/me', query: { ...route.query, section: next } })
}
function switchStatisticsRange(next: PlayerStatisticsRange) {
  void router.push({ path: '/me', query: { ...route.query, section: 'overview', range: next } })
}
function showPenaltyHistory(event: Event) {
  if ((event.currentTarget as HTMLDetailsElement).open) visitedPerformance.value = true
}
const sessions = ref<PlatformSession[]>([])
const mfa = ref<MfaCapability | null>(null)
const ranked = ref<RankedOverview | null>(null)
const playerStatistics = ref<PlayerStatistics | null>(null)
const ownedAlternateArts = ref<AlternateArt[]>([])
const profileTitleVariant = (title: string) => ranked.value?.profile.masterTitles.includes(title) || title.startsWith('最强') ? 'master-title' as const : 'faction-title' as const
const historyTitleVariant = (title: string, masterTitles: string[]) => masterTitles.includes(title) || title.startsWith('最强') ? 'master-title' as const : 'faction-title' as const
const historyWinRate = (value?: number | null) => value == null ? '—' : `${value.toFixed(1)}%`
const selectedMasterTitle = ref('')
const masterTitleRulesOpen = ref(false)
const compactProfile = ref(false)
const profileSections = reactive({
  masterRecords: sessionStorage.getItem('l12-profile-master-records') === 'open',
  sessions: sessionStorage.getItem('l12-profile-sessions') === 'open',
})
const sessionsVisible = computed(() => !platformState.account?.mustChangePassword && profileSections.sessions)
const orderedSessions = computed(() => [...sessions.value].sort((a, b) => Number(b.current) - Number(a.current)))
const currentSession = computed(() => sessions.value.find(item => item.current))
const sessionTime = (value: string) => new Date(value).toLocaleString(undefined, { dateStyle: 'short', timeStyle: 'short' })
function updateProfileViewport() { compactProfile.value = window.matchMedia('(max-width:700px)').matches }
function rememberProfileSection(key: keyof typeof profileSections, event: Event) {
  if (key === 'masterRecords' && !compactProfile.value) return
  profileSections[key] = (event.currentTarget as HTMLDetailsElement).open
  if (!compactProfile.value) return
  sessionStorage.setItem(`l12-profile-${key === 'masterRecords' ? 'master-records' : 'sessions'}`, profileSections[key] ? 'open' : 'closed')
}

const accountFormKey = ref(0)
let accountGeneration = 0
let sectionGeneration = 0
let pendingSection = Promise.resolve()
const loadedResources = new Set<string>()
const statisticsCache = new Map<PlayerStatisticsRange, PlayerStatistics>()
async function finishProfileReads(reads: Promise<PromiseSettledResult<unknown>[]>) {
  const results = await reads
  const failure = results.find(item => item.status === 'rejected')
  if (failure?.status === 'rejected') throw failure.reason
}
async function profileResource<T>(key: string, read: () => Promise<T>, apply: (value: T) => void) {
  if (loadedResources.has(key)) return
  const generation = accountGeneration
  const accountId = platformState.account?.id
  const value = await read()
  if (generation !== accountGeneration || accountId !== platformState.account?.id) return
  apply(value); loadedResources.add(key)
}
const loadRanked = () => profileResource('ranked', () => rankedApi.overview(), value => {
  ranked.value = value; selectedMasterTitle.value = value.profile.selectedMasterTitle || ''
})
async function loadStatistics(range = statisticsRange.value) {
  const cached = statisticsCache.get(range)
  if (cached) { playerStatistics.value = cached; return }
  await profileResource(`statistics:${range}`, () => playerApi.statistics(range), value => {
    statisticsCache.set(range, value)
    if (statisticsRange.value === range) playerStatistics.value = value
  })
}
async function loadRenameStatus() {
  if (!platformState.account || platformState.account.mustChangeUsername) { renameStatus.value = null; return }
  loadedResources.delete('rename')
  await profileResource('rename', () => usernameChangeApi.status(), value => { renameStatus.value = value })
}
async function loadAccountData() {
  const request = ++sectionGeneration
  const current = section.value
  // Serialize transitions so a rapid section switch cannot exceed the three-read budget.
  pendingSection = pendingSection.catch(() => {}).then(async () => {
    if (request !== sectionGeneration || !platformState.account || platformState.account.mustChangePassword || platformState.account.mustChangeUsername) return
    sectionLoading.value = true; sectionError.value = ''
    try {
      if (current === 'overview') { await finishProfileReads(Promise.allSettled([
        loadRanked(), loadStatistics(statisticsRange.value),
      ])) }
      else if (current === 'collection') await profileResource('arts', () => alternateArtApi.mine(), value => { ownedAlternateArts.value = value })
      else if (current === 'security') { await finishProfileReads(Promise.allSettled([
        profileResource('sessions', () => sessionApi.list(), value => { sessions.value = value }),
        profileResource('rename', () => usernameChangeApi.status(), value => { renameStatus.value = value }),
      ])); if (request === sectionGeneration) await profileResource('mfa', () => loadMfaCapability(), value => { mfa.value = value }) }
    } catch (error) { if (request === sectionGeneration) sectionError.value = error instanceof Error ? error.message : '资料加载失败，请重试' }
    finally { if (request === sectionGeneration) sectionLoading.value = false }
  })
  await pendingSection
}
function resetProfileAccountData() {
  authBusy.value = false
  Object.assign(auth, { username: '', password: '', currentPassword: '', newPassword: '' })
  Object.assign(usernameChange, { username: '', currentPassword: '' })
  Object.assign(renameForm, { username: '', currentPassword: '', reason: '' })
  notice.value = ''; authNotice.value = ''; renameNotice.value = ''; usernameChangeNotice.value = ''
  selectedMasterTitle.value = ''; masterTitleRulesOpen.value = false
  deckSearch.value = ''
  deckRankedOnly.value = false
  accountFormKey.value = ++accountGeneration
  sectionGeneration++; loadedResources.clear(); statisticsCache.clear(); visitedPerformance.value = false
  sessions.value = []; renameStatus.value = null; playerStatistics.value = null; ranked.value = null
  ownedAlternateArts.value = []; mfa.value = null; sectionError.value = ''; sectionLoading.value = false
}

async function saveRankedTitle() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; notice.value = ''
  try {
    const profile = await rankedApi.selectTitle(selectedMasterTitle.value || undefined)
    if (generation !== accountGeneration) return
    if (ranked.value) ranked.value = { ...ranked.value, profile }
    selectedMasterTitle.value = profile.selectedMasterTitle || ''
    notice.value = '对战称号已更新'
  } catch (error) { if (generation !== accountGeneration) return; notice.value = error instanceof Error ? error.message : '称号更新失败' }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
onMounted(() => { updateProfileViewport(); window.addEventListener('resize', updateProfileViewport) })
onBeforeUnmount(() => { accountGeneration++; sectionGeneration++; window.removeEventListener('resize', updateProfileViewport) })
watch([() => platformState.account?.id, () => platformState.token, () => authState.verified], () => {
  resetProfileAccountData()
  if (authState.verified && platformState.account) void loadAccountData()
}, { immediate: true, flush: 'sync' })
watch([section, statisticsRange], ([, range], [, previousRange]) => {
  if (range !== previousRange) playerStatistics.value = statisticsCache.get(range) ?? null
  void loadAccountData()
})
const authSubmitLabel = computed(() => authBusy.value
  ? (authMode.value === 'login' ? '登录中…' : '正在建立账号…')
  : (authMode.value === 'login' ? '登录' : '建立账号'))
function selectAuthMode(mode: 'login' | 'register') {
  if (authBusy.value) return
  authMode.value = mode
  authNotice.value = ''
}
function authenticationFailureMessage(error: unknown) {
  if (error instanceof BrowserLoginStorageError) return error.message
  if (error instanceof PlatformRequestError) {
    // 登录和注册端点不会以 403 表示凭据错误。此状态通常代表浏览器仍连接到已失效的站点节点。
    if (error.status === 403)
      return '当前连接的站点节点已失效，请彻底关闭浏览器中的所有十二军团页面，再重新打开网站后重试。'
    // 401 与 429 使用服务端统一文案，既保留限流提示，也不泄露账号是否存在。
    if (error.status === 401 || error.status === 429) return error.message
    return error.message || '账号请求未完成，请稍后重试'
  }
  return '暂时无法连接账号服务，请检查网络后重试'
}
async function submitAuth() {
  if (authBusy.value) return
  authBusy.value = true; notice.value = ''; authNotice.value = ''
  let authenticationCompleted = false
  try {
    if (authMode.value === 'login') await login(auth.username, auth.password)
    else await register(auth.username, auth.password)
    authenticationCompleted = Boolean(platformState.account)
    // Keep only the authenticated name for the mandatory rename/password flow.
    auth.username = platformState.account?.username ?? ''
    if (platformState.account?.mustChangeUsername) {
      notice.value = '当前用户名不符合规则，必须先修改用户名'
      auth.password = ''
      return
    }
    if (platformState.account?.mustChangePassword) {
      notice.value = '当前使用管理员临时密码登录，必须先在下方修改密码'
      auth.password = ''
      return
    }
    const redirect = typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/')
      && !route.query.redirect.startsWith('//')
      ? route.query.redirect : ''
    if (redirect) {
      await router.replace(redirect)
      return
    }
    const generation = accountGeneration
    await loadAccountData()
    if (generation !== accountGeneration) return
    notice.value = authMode.value === 'login' ? '登录成功' : '账号建立成功，六阵营预组会自动加入牌库'
    auth.password = ''
  } catch (error) {
    if (authenticationCompleted || platformState.account)
      notice.value = `账号已登录，但后续数据同步失败：${error instanceof Error ? error.message : '请稍后重试'}`
    else authNotice.value = authenticationFailureMessage(error)
  }
  finally { authBusy.value = false }
}
async function submitUsernameChange() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; usernameChangeNotice.value = ''
  try {
    const result = await changeUsername(usernameChange.currentPassword, usernameChange.username)
    if (generation !== accountGeneration) return
    usernameChange.currentPassword = ''; usernameChange.username = ''
    notice.value = result.message
    if (!platformState.account?.mustChangePassword) {
      await loadAccountData()
      if (generation !== accountGeneration) return
      const redirect = typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/')
        && !route.query.redirect.startsWith('//') ? route.query.redirect : ''
      if (redirect) await router.replace(redirect)
    }
  } catch (error) { if (generation !== accountGeneration) return; usernameChangeNotice.value = error instanceof Error ? error.message : '用户名修改失败' }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
async function useFreeRename() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; renameNotice.value = ''
  try {
    const result = await usernameChangeApi.useFreeRename(renameForm.currentPassword, renameForm.username)
    if (generation !== accountGeneration) return
    renameForm.username = ''; renameForm.currentPassword = ''
    await refreshCurrentAccount({ force: true })
    if (generation !== accountGeneration) return
    await loadRenameStatus()
    if (generation !== accountGeneration) return
    notice.value = result.message
  } catch (error) { if (generation !== accountGeneration) return; renameNotice.value = error instanceof Error ? error.message : '改名失败' }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
async function submitRenameRequest() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; renameNotice.value = ''
  try {
    const request = await usernameChangeApi.request(renameForm.username, renameForm.reason)
    if (generation !== accountGeneration) return
    renameForm.username = ''; renameForm.reason = ''
    renameStatus.value = { ...(renameStatus.value ?? { freeRenameAvailable: false, freeRenameUsed: 1 }), latestRequest: request }
    notice.value = '改名申请已提交，等待管理员审核'
  } catch (error) { if (generation !== accountGeneration) return; renameNotice.value = error instanceof Error ? error.message : '提交改名申请失败' }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
async function submitPassword() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; notice.value = ''
  try {
    const result = await changePassword(auth.currentPassword, auth.newPassword)
    if (generation !== accountGeneration) return
    notice.value = result.message; auth.currentPassword = ''; auth.newPassword = ''
    await loadAccountData()
  } catch (error) { if (generation !== accountGeneration) return; notice.value = error instanceof Error ? error.message : '修改失败' }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
async function signOut() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; notice.value = ''
  try { await logout(); if (!platformState.account && !platformState.token) notice.value = '当前设备已退出，服务器会话已撤销' }
  catch (error) { if (generation === accountGeneration || (!platformState.account && !platformState.token)) notice.value = error instanceof BrowserLoginStorageError ? error.message
    : `本机已退出；服务器会话撤销失败：${error instanceof Error ? error.message : '未知错误'}` }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
async function revokeSession(session: PlatformSession) {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; notice.value = ''
  try {
    await sessionApi.revoke(session.id)
    if (generation !== accountGeneration) return
    if (session.current) {
      await logout({ revokeServer: false })
      if (!platformState.account && !platformState.token) notice.value = '当前设备已退出，服务器会话已撤销'
      return
    }
    sessions.value = sessions.value.filter(item => item.id !== session.id)
    notice.value = '指定设备会话已撤销'
  } catch (error) { if (generation !== accountGeneration) return; notice.value = error instanceof Error ? error.message : '撤销失败' }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
async function revokeOtherSessions() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; notice.value = ''
  try {
    await sessionApi.revokeOthers()
    if (generation !== accountGeneration) return
    sessions.value = sessions.value.filter(item => item.current)
    notice.value = '其他设备会话已全部撤销'
  } catch (error) { if (generation !== accountGeneration) return; notice.value = error instanceof Error ? error.message : '撤销失败' }
  finally { if (generation === accountGeneration) authBusy.value = false }
}
async function revokeAllSessions() {
  if (authBusy.value) return
  const generation = accountGeneration
  authBusy.value = true; notice.value = ''
  let message = '全部设备会话已撤销'
  try { await sessionApi.revokeAll() }
  catch (error) { message = error instanceof Error ? error.message : '撤销失败' }
  if (generation !== accountGeneration) return
  try { await logout({ revokeServer: false }) }
  catch (error) { message = error instanceof Error ? error.message : '无法清除浏览器登录记录' }
  if (!platformState.account && !platformState.token) notice.value = message
  if (generation === accountGeneration) { sessions.value = []; authBusy.value = false }
}
const wins = computed(() => playerStatistics.value?.overall.wins ?? 0)
const losses = computed(() => playerStatistics.value?.overall.losses ?? 0)
const overallGames = computed(() => playerStatistics.value?.overall.games ?? 0)
function winRate(line?: PlayerStatLine) { return line && line.games ? `${(line.wins * 100 / line.games).toFixed(1)}%` : '0.0%' }
function sideWinRate(winsValue: number, games: number) { return games ? `${(winsValue * 100 / games).toFixed(1)}%` : '—' }
const rankedWinRate = computed(() => {
  const profile = ranked.value?.profile
  return profile && profile.wins + profile.losses ? `${(profile.wins * 100 / (profile.wins + profile.losses)).toFixed(1)}%` : '0.0%'
})
</script>

<template>
  <div class="profile-page ui-state-scope" :data-guest="!platformState.account" :data-security="platformState.account && section === 'security' ? '' : undefined" :data-records="platformState.account && section !== 'security' ? section : undefined">
    <header v-if="platformState.account"><small>PROFILE</small><h1>我的</h1></header>
    <nav v-if="platformState.account" class="profile-section-nav" aria-label="个人中心分区"><UiButton v-for="item in profileNavigation" :key="item.id" :selected="section === item.id" :aria-current="section === item.id ? 'page' : undefined" @click="switchProfileSection(item.id)">{{ item.label }}</UiButton></nav>
    <p v-if="sectionLoading" role="status" class="l12-waiting">正在加载当前分区…</p>
    <UiNotice v-if="sectionError" kind="error">{{ sectionError }}<template #action><UiButton @click="loadAccountData">重试</UiButton></template></UiNotice>
    <section v-if="platformState.account" class="identity">
      <div v-if="section === 'security'" class="security-crest"><img src="/favicon.png" alt="十二军团"/></div>
      <div v-else class="avatar">{{ (platformState.account?.username || ui('游客')).slice(0,1) }}</div>
      <div class="identity-copy"><small>当前玩家</small><h2>{{ platformState.account?.username || ui('游客') }}</h2><span>{{ platformState.account.role === 'admin' ? '管理员' : '玩家' }} · {{ l12State.status === 'online' ? '服务器在线' : '尚未连接对战服务' }}</span></div>
      <div v-if="ranked || playerStatistics" class="record-chip"><b>{{ ranked?.profile.placed ? rankedText(ranked.profile.tier) : overallGames }}</b><span>{{ ranked?.profile.placed ? rankedText(`七曜值 ${ranked.profile.sevenValue.toLocaleString()}`) : [ui(statisticsRangeLabel), ui('对局')].join(' ') }}</span></div>
      <div class="player-actions">
        <router-link class="profile-action library" to="/decks">我的牌库 →</router-link>
        <nav v-if="canUseSandbox || canAccessAdmin" class="identity-actions" aria-label="管理与测试">
          <router-link v-if="canUseSandbox" class="profile-action sandbox-button" to="/sandbox">▧ 测试沙盒</router-link>
          <router-link v-if="canAccessAdmin" class="profile-action admin-button" to="/admin">⚙ 管理后台</router-link>
        </nav>
      </div>
    </section>
    <UiNotice v-if="notice" class="notice" role="status" aria-live="polite" aria-atomic="true">{{ notice }}</UiNotice>
    <div v-if="platformState.account && section === 'overview'" class="ranked-season-panel">
    <section v-if="ranked" class="rank-overview"><header><div><small>RANKED PROFILE</small><h2>本赛季排位</h2></div><div class="rank-links"><router-link to="/battle/rankings">查看排行榜 →</router-link></div></header><div class="rank-body"><article><span>派系</span><b>{{ rankedText(ranked.profile.faction || '尚未选择') }}</b></article><article><span>段位</span><RankedIdentityBadge variant="tier" :faction="ranked.profile.faction" :label="ranked.profile.rankLabel"/></article><article><span>七曜值</span><b>{{ ranked.profile.sevenValue.toLocaleString() }}</b></article><article><span>排位胜率</span><b>{{ rankedWinRate }}</b></article></div><div v-if="ranked.profile.titles.length" class="profile-titles"><RankedIdentityBadge v-for="title in ranked.profile.titles" :key="title" :variant="profileTitleVariant(title)" :faction="ranked.profile.faction" :label="title"/></div><p v-else>达到称号条件后会在这里展示派系与最强主宰称号。</p><section class="title-manager"><div class="title-manager-heading"><b>最强称号管理</b><button type="button" @click="masterTitleRulesOpen = true">最强称号规则</button></div><span class="title-manager-description">对战中依次显示全服名次、段位、已获得的派系段位称号和1个已选择的最强主宰称号；没有的称号不会显示。</span><div v-if="ranked.profile.masterTitles.length" class="title-manager-controls"><select v-model="selectedMasterTitle"><option v-for="title in ranked.profile.masterTitles" :key="title" :value="title">{{ rankedText(title) }}</option></select><button :disabled="authBusy || selectedMasterTitle === (ranked.profile.selectedMasterTitle || '')" @click="saveRankedTitle">保存称号</button></div><em v-else>近 30 日尚未获得最强主宰称号</em></section></section>
    <section class="statistics-range-panel">
      <div><small>PERFORMANCE RANGE</small><h2>总体战绩 · {{ statisticsRangeLabel }}</h2><p>近 7 天与近 30 天跨赛季统计；本赛季只统计当前赛季。</p></div>
      <nav aria-label="战绩时间范围"><button v-for="item in statisticsRanges" :key="item.id" type="button" :aria-pressed="statisticsRange === item.id" @click="switchStatisticsRange(item.id)">{{ item.label }}</button></nav>
    </section>
    <section v-if="playerStatistics" class="stats season-stats" :aria-label="`${statisticsRangeLabel}总体战绩`"><article><span>总场次</span><b>{{ overallGames }}</b></article><article><span>胜 / 负 / 平</span><b>{{ wins }} / {{ losses }} / {{ playerStatistics.overall.draws }}</b></article><article><span>总胜率</span><b>{{ winRate(playerStatistics.overall) }}</b></article><article><span>排位场次</span><b>{{ playerStatistics.ranked.games }}</b></article></section>
    <section v-if="ranked" class="season-history">
      <header><div><small>SEASON HISTORY</small><h2>赛季历史</h2></div><span>只记录已正式结束的赛季</span></header>
      <div v-if="ranked.history.length" class="season-history-list">
        <div class="season-history-head" aria-hidden="true"><span>赛季名称</span><span>段位</span><span>派系</span><span>总名次</span><span>七曜值</span><span>胜率</span><span>胜负</span><span>称号</span></div>
        <article v-for="item in ranked.history" :key="`${item.seasonId}-${item.archivedAt}`">
          <span data-label="赛季名称">{{ item.seasonName || ui('历史赛季') }}<small v-if="item.seasonMonth">{{ item.seasonMonth }}</small></span>
          <span data-label="段位"><RankedIdentityBadge variant="tier" :faction="item.faction" :label="item.rankLabel || (item.placed === null || item.placed === undefined ? '历史版本未记录' : item.placed ? item.tier : `定级 ${item.placementPlayed}/${item.placementRequired ?? '—'}`)"/></span>
          <span data-label="派系">{{ rankedText(item.faction) }}</span><span data-label="总名次">{{ item.overallRank ? rankedText(`第 ${item.overallRank} 名`) : '—' }}</span>
          <span data-label="七曜值">{{ item.sevenValue.toLocaleString() }}</span><span data-label="胜率">{{ historyWinRate(item.winRate) }}</span><span data-label="胜负">{{ item.wins }}胜 {{ item.losses }}负</span>
          <span data-label="称号" class="season-history-titles"><RankedIdentityBadge v-for="title in item.titles" :key="title" :variant="historyTitleVariant(title, item.masterTitles)" :faction="item.faction" :label="title"/><span v-if="!item.titles.length">—</span></span>
        </article>
      </div>
      <UiNotice v-else kind="empty">赛季正式结束后，最终段位、名次、七曜值、胜率和称号会保存在这里。</UiNotice>
    </section>
    <TournamentReputationPanel v-if="canUseSandbox" />
    </div>
    <section v-if="platformState.account && section === 'overview' && playerStatistics" class="performance-panel"><header><div><small>PLAYER PERFORMANCE</small><h2>战绩详情 · {{ statisticsRangeLabel }}</h2></div><span>你的对局表现</span></header><div class="side-stats"><article><span>先手</span><b>{{ playerStatistics.overall.firstGames }} 场 · {{ sideWinRate(playerStatistics.overall.firstWins, playerStatistics.overall.firstGames) }}</b></article><article><span>后手</span><b>{{ playerStatistics.overall.secondGames }} 场 · {{ sideWinRate(playerStatistics.overall.secondWins, playerStatistics.overall.secondGames) }}</b></article><article><span>排位胜率</span><b>{{ winRate(playerStatistics.ranked) }}</b></article><article><span>最近统计</span><b>{{ playerStatistics.updatedAt ? new Date(playerStatistics.updatedAt).toLocaleDateString() : ui('暂无') }}</b></article></div><details class="master-records" :open="!compactProfile || profileSections.masterRecords" @toggle="rememberProfileSection('masterRecords', $event)"><summary><b>主宰战绩</b><span>按主宰查看胜负与先后手表现 · 展开 / 收起</span></summary><div class="master-records-head"><span>主宰</span><span>总体战绩</span><span>排位表现</span><span>先后手胜率</span></div><article v-for="master in playerStatistics.masters" :key="master.masterId"><div class="master-record"><img loading="lazy" decoding="async" :src="masterProfileUrl(master.masterId)" :alt="`${master.masterName}头像`"><span><b>{{ master.masterName }}</b><small>{{ master.masterId }}</small></span></div><span>整体 {{ master.overall.wins }}胜 {{ master.overall.losses }}负 {{ master.overall.draws }}平 · <b>{{ winRate(master.overall) }}</b></span><span>排位 {{ master.ranked.games }} 场 · <b>{{ winRate(master.ranked) }}</b></span><span>先手 {{ sideWinRate(master.overall.firstWins, master.overall.firstGames) }} / 后手 {{ sideWinRate(master.overall.secondWins, master.overall.secondGames) }}</span></article><p v-if="!playerStatistics.masters.length">完成对局后，这里会按主宰展示战绩。</p></details>
      <details class="deck-performance" open>
        <summary>我的牌库胜率 · {{ statisticsRangeLabel }}</summary>
        <p>按对局时的牌库名和主宰归组，同名同主宰的不同版本合并统计，改名后分开。仅统计可确认账号归属的对局，胜率按胜场除以总场次计算。</p>
        <div class="deck-results-tools">
          <input v-model="deckSearch" type="search" placeholder="搜索牌库或主宰" aria-label="搜索牌库或主宰"/>
          <label><input v-model="deckRankedOnly" type="checkbox"/> 仅排位</label>
        </div>
        <div ref="deckList" class="deck-results-list">
          <div v-for="row in deckResults" :key="JSON.stringify([row.name,row.masterId])" class="deck-result"
            :style="{ '--figure': masterBackdrop(row.masterId), '--area': scenes.get(row.masterId) || 'none' }">
            <div><b>{{ row.name }}</b><small>{{ row.masterName }} · {{ row.line.games }} 场</small></div>
            <strong>{{ winRate(row.line) }}</strong>
            <div><span>{{ row.line.wins }} 胜 {{ row.line.losses }} 负 {{ row.line.draws }} 平</span>
              <small>先手 {{ sideWinRate(row.line.firstWins,row.line.firstGames) }} · 后手 {{ sideWinRate(row.line.secondWins,row.line.secondGames) }}</small></div>
          </div>
          <p v-if="!deckResults.length">当前范围内暂无匹配的牌库战绩。</p>
        </div>
      </details>
    </section>
    <section v-if="!platformState.account" class="account-entry" :class="{ registering: authMode === 'register' }">
      <div class="account-poster">
        <div class="account-crest"><img src="/favicon.png" alt=""/><div>十二军团<small>TWELVE LEGIONS</small></div></div>
        <div class="account-insignia"><span aria-hidden="true">✦</span>{{ authMode === 'register' ? '奥林匹斯　/　阿尔忒弥斯' : '天廷　/　杨戬' }}</div>
      </div>
      <div class="account-access">
        <div class="entry-fields">
          <div><small>ACCOUNT &amp; SECURITY</small><h1>账号与安全</h1></div>
          <div class="auth-tabs">
            <UiButton :disabled="authBusy" :selected="authMode === 'login'" :class="{ active: authMode === 'login' }" @click="selectAuthMode('login')">登录</UiButton>
            <UiButton :disabled="authBusy" :selected="authMode === 'register'" :class="{ active: authMode === 'register' }" @click="selectAuthMode('register')">注册</UiButton>
          </div>
          <form class="account-form auth-form" :aria-busy="authBusy" @submit.prevent="submitAuth">
            <label>用户名<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3a5 5 0 1 1 0 10 5 5 0 0 1 0-10M3 21c.5-9 17.5-9 18 0"/></svg><input v-model="auth.username" :placeholder="authMode === 'register' ? '2–11 个可见字符' : '请输入用户名'" autocomplete="username" required :disabled="authBusy"/></span></label>
            <label>密码<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10h16v11H4zM7 10V7a5 5 0 0110 0v3M12 14v3"/></svg><input v-model="auth.password" type="password" placeholder="请输入密码" maxlength="128" :autocomplete="authMode === 'login' ? 'current-password' : 'new-password'" required :disabled="authBusy"/></span></label>
            <template v-if="authMode === 'register'">
              <small class="form-support">用户名长度为 2–11 个可见字符，不得包含冒充官方、辱骂、色情、违法交易或广告导流内容。</small>
            </template>
            <UiButton class="primary auth-submit" tone="primary" type="submit" :busy="authBusy" :disabled="authBusy || !auth.username.trim() || !auth.password">{{ authSubmitLabel }}<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m8 5 7 7-7 7"/></svg></UiButton>
            <router-link v-if="tutorialPreview && !authBusy" class="preview-return" replace :to="tutorialPreview">取消登录，返回教学预览</router-link>
            <UiNotice v-if="authNotice" class="auth-notice" kind="error" role="alert" aria-live="assertive" aria-atomic="true">{{ authNotice }}</UiNotice>
          </form>
          <div class="entry-finish" aria-hidden="true"></div>
        </div>
      </div>
    </section>
    <details v-else-if="section === 'security'" class="security-hub" open>
      <summary title="展开 / 收起" class="security-heading"><span class="security-symbol"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="m12 2 9 4v5q0 7-9 11-9-4-9-11V6zM8 12l3 3 5-6"/></svg></span><span><small>ACCOUNT &amp; SECURITY</small><b>账号与安全</b></span></summary>
      <nav v-if="!platformState.account.mustChangePassword" class="security-nav" aria-label="账号与安全分区">
        <button type="button" :aria-pressed="!sessionsVisible" @click="profileSections.sessions = false">密码与改名</button>
        <button type="button" :aria-pressed="sessionsVisible" @click="profileSections.sessions = true">设备与会话</button>
      </nav>
      <p v-if="platformState.account.mustChangePassword" class="password-required">管理员已重置此账号密码，必须修改密码。完成下方操作前，请勿继续使用临时密码。</p>
      <div v-show="!sessionsVisible" class="security-pair">
        <section class="security-card">
          <header class="security-heading"><span class="security-symbol"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10h16v11H4zM7 10V7a5 5 0 0110 0v3M12 14v3"/></svg></span><div><small>PASSWORD</small><h3>修改密码</h3></div></header>
          <div class="security-fields">
            <label>当前密码<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M16 3a5 5 0 1 1 0 10 5 5 0 0 1 0-10m-4 8-9 9 2 2 2-2 2 1 1-2-1-2 6-5"/></svg><input v-model="auth.currentPassword" placeholder="请输入当前密码" type="password" autocomplete="current-password"/></span></label>
            <label>新密码<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10h16v11H4zM7 10V7a5 5 0 0110 0v3M12 14v3"/></svg><input v-model="auth.newPassword" placeholder="请输入新密码" type="password" minlength="8" maxlength="128" autocomplete="new-password"/></span></label>
          </div>
          <div class="security-actions">
            <button class="account-confirm" :disabled="authBusy" @click="submitPassword">修改密码</button>
            <button class="warn" :disabled="authBusy" @click="signOut"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M10 4H3v16h7M9 12h12m-5 5 5-5-5-5"/></svg>退出当前设备</button>
          </div>
        </section>
        <section v-if="renameStatus" class="security-card">
          <header class="security-heading">
            <span class="security-symbol"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 8v12h12v-4M9 16l1-4L20 2l3 3-10 10-4 1zm8-11 3 3M3 4h8"/></svg></span>
            <div><small>USERNAME</small><h3>改名</h3></div>
            <span class="security-tag">{{ renameStatus.freeRenameAvailable ? '可自助改名 1 次' : '需管理员审核' }}</span>
          </header>
          <template v-if="renameStatus.freeRenameAvailable">
            <div class="security-fields">
              <label>新用户名<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3a5 5 0 1 1 0 10 5 5 0 0 1 0-10M3 21c.5-9 17.5-9 18 0"/></svg><input v-model.trim="renameForm.username" maxlength="11" autocomplete="username" placeholder="2–11 个可见字符"/></span></label>
              <label>当前密码<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10h16v11H4zM7 10V7a5 5 0 0110 0v3M12 14v3"/></svg><input v-model="renameForm.currentPassword" type="password" placeholder="请输入当前密码" autocomplete="current-password"/></span></label>
            </div>
            <div class="security-actions">
              <button :disabled="authBusy || !renameForm.username || !renameForm.currentPassword" @click="useFreeRename">确认改名</button>
              <p>确认后立即生效。</p>
            </div>
          </template>
          <template v-else>
            <div v-if="renameStatus.latestRequest" class="security-request" :class="renameStatus.latestRequest.status">
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18M12 6v6l4 2"/></svg>
              <div>
                <b>{{ renameStatus.latestRequest.status === 'pending' ? '申请审核中' : renameStatus.latestRequest.status === 'approved' ? '最近申请已通过' : '最近申请未通过' }}</b>
                <p>{{ renameStatus.latestRequest.currentUsername }} → {{ renameStatus.latestRequest.requestedUsername }}</p>
                <p v-if="renameStatus.latestRequest.status === 'pending'">提交于 {{ new Date(renameStatus.latestRequest.createdAt).toLocaleString() }}。管理员处理后会在此显示结果。</p>
                <p v-else-if="renameStatus.latestRequest.reviewNote">管理员说明：{{ renameStatus.latestRequest.reviewNote }}</p>
              </div>
            </div>
            <template v-if="renameStatus.latestRequest?.status !== 'pending'">
              <p>自助改名机会已使用，后续改名需要填写原因并由管理员审核。</p>
              <label>申请的新用户名<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3a5 5 0 1 1 0 10 5 5 0 0 1 0-10M3 21c.5-9 17.5-9 18 0"/></svg><input v-model.trim="renameForm.username" maxlength="11" autocomplete="username" placeholder="2–11 个可见字符"/></span></label>
              <label>申请原因<textarea v-model.trim="renameForm.reason" rows="3" maxlength="400" placeholder="请说明需要再次改名的原因（4–400 字）"></textarea></label>
              <button :disabled="authBusy || !renameForm.username || renameForm.reason.trim().length < 4" @click="submitRenameRequest">提交审核申请</button>
            </template>
          </template>
          <p v-if="renameNotice" class="rename-notice" role="alert">{{ renameNotice }}</p>
        </section>
      </div>
      <section v-if="mfa?.enrollmentEnabled" class="mfa-boundary"><b>MFA 已启用</b><span>可使用已登记的验证器保护账号。</span></section>
      <details v-if="!platformState.account.mustChangePassword" class="session-manager" :open="sessionsVisible" @toggle="rememberProfileSection('sessions', $event)">
        <summary>
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 4h20v13H2zM9 21h6m-3-4v4"/></svg>当前设备
          <span>{{ currentSession?.id }}{{ currentSession ? '　·　' : '' }}{{ sessions.length }} 个会话</span>
          <b>查看设备 <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m8 5 7 7-7 7"/></svg></b>
        </summary>
        <section class="security-card">
          <header class="security-heading">
            <span class="security-symbol"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 4h20v13H2zM9 21h6m-3-4v4"/></svg></span>
            <div><small>SESSIONS</small><h3>登录设备与会话</h3></div>
            <div class="security-actions">
              <button class="warn" :disabled="authBusy || sessions.length <= 1" @click="revokeOtherSessions">退出其他设备</button>
              <button class="warn" :disabled="authBusy || !sessions.length" @click="revokeAllSessions">退出全部设备</button>
            </div>
          </header>
          <p>撤销后对应设备的令牌立即失效。</p>
          <article v-for="session in orderedSessions" :key="session.id" class="session-row" :class="{ current: session.current }">
            <template v-if="session.current"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="m12 2 9 4v5q0 7-9 11-9-4-9-11V6zM8 12l3 3 5-6"/></svg></template>
            <template v-else><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2 4h20v13H2zM9 21h6m-3-4v4"/></svg></template>
            <div class="session-id"><b>{{ session.current ? '当前设备' : '其他设备' }}</b><span>{{ session.id }}</span></div>
            <div class="session-clock">
              <span>登录　{{ sessionTime(session.createdAt) }}</span>
              <span>到期　{{ sessionTime(session.expiresAt) }}</span>
            </div>
            <span class="session-proof"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M16 3a5 5 0 1 1 0 10 5 5 0 0 1 0-10m-4 8-9 9 2 2 2-2 2 1 1-2-1-2 6-5"/></svg>{{ session.authStrength === 'password' ? ui('密码登录') : session.authStrength }}</span>
            <button class="warn" :disabled="authBusy" @click="revokeSession(session)">{{ session.current ? '退出' : '撤销' }}</button>
          </article>
          <p v-if="!sessions.length" class="session-empty">暂无可显示的活动会话</p>
        </section>
      </details>
    </details>
    <div v-if="platformState.account && section === 'collection'" class="profile-grid"><section class="panel public-settings"><header><div><small>PRIVACY</small><h2>公开设置</h2></div><span>账号偏好</span></header><div class="switch-row"><div><b>公开我的战绩</b><span>{{ publicHistory ? '好友可查看你的战绩和最近对局。' : '好友无法查看你的战绩和最近对局。' }}</span></div><button role="switch" aria-label="向好友公开战绩" :aria-checked="publicHistory" :class="{ on: publicHistory }" :disabled="historySaving" @click="saveHistoryPreference">{{ historySaving ? '保存中…' : publicHistory ? '已公开' : '不公开' }}</button></div><p v-if="historyNotice" role="status">{{ historyNotice }}</p></section><section class="panel alternate-art-collection"><header><div><small>COLLECTION</small><h2>我的异画</h2></div><span>{{ ownedAlternateArts.length }} 项使用权</span></header><div v-if="ownedAlternateArts.length" class="alternate-art-grid"><article v-for="art in ownedAlternateArts" :key="art.id"><CardImage v-if="art.builtIn" :card-id="art.cardImageId" :alt="art.displayName" intent="thumb"/><img loading="lazy" decoding="async" v-else :src="art.thumbnailUrl || art.imageUrl" :alt="art.displayName"><div><b>{{ art.displayName }} · {{ art.artCode }}</b><span>对应原画：{{ art.baseCardName || art.baseCardId }}</span><small>获得时间：{{ art.grantedAt ? new Date(art.grantedAt).toLocaleString() : ui('历史权益') }}</small></div></article></div><p v-else class="alternate-art-empty">{{ platformState.account ? '尚未获得异画使用权。' : '登录后查看已获得的异画使用权。' }}</p></section></div>
    <details v-if="platformState.account && section === 'overview'" :key="accountFormKey" class="penalty-history-shell" @toggle="showPenaltyHistory">
      <summary>
        <span class="penalty-expand">判罚历史与申诉 · 展开查看</span>
        <span class="penalty-collapse">收起判罚历史与申诉</span>
      </summary>
      <RankedPenaltyHistory v-if="visitedPerformance" />
    </details>
    <RankedMasterTitleRulesModal v-model="masterTitleRulesOpen"/>
    <div v-if="platformState.account?.mustChangeUsername" class="username-change-gate" role="dialog" aria-modal="true" aria-labelledby="username-change-title">
      <form class="username-change-card" @submit.prevent="submitUsernameChange">
        <small>ACCOUNT ACTION REQUIRED</small>
        <h2 id="username-change-title">请修改用户名</h2>
        <p>当前用户名包含不允许的内容或超出长度上限，违禁部分已隐藏。完成修改前不能使用对战及其他账号功能。</p>
        <b>当前显示：{{ platformState.account.username }}</b>
        <label>新用户名<input v-model="usernameChange.username" autocomplete="username" autofocus required/><span>2–11 个可见字符</span></label>
        <label>当前密码<input v-model="usernameChange.currentPassword" type="password" autocomplete="current-password" required/></label>
        <p v-if="usernameChangeNotice" class="username-change-error" role="alert">{{ usernameChangeNotice }}</p>
        <div><button class="logout" type="button" :disabled="authBusy" @click="signOut">退出账号</button><button class="primary" type="submit" :disabled="authBusy || !usernameChange.username.trim() || !usernameChange.currentPassword">{{ authBusy ? '正在修改…' : '确认修改' }}</button></div>
      </form>
    </div>
  </div>
</template>

<style scoped>
.preview-return{display:inline-flex;align-items:center;min-height:44px;color:#efcf8d;grid-column:1/-1}
.deck-performance{margin-top:16px;min-width:0}
.deck-performance summary{font-weight:700;cursor:pointer;padding:10px 0}
.deck-performance p,.deck-result small{display:block;color:#a7babc;font-size:13px;line-height:1.6}
.deck-results-tools,.deck-result{display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:10px}
.deck-results-tools input[type=search]{max-width:100%;padding:8px;background:#101e23;color:#eff7fa;border:1px solid #39565f}
.deck-results-list{max-height:380px;overflow:auto}
.deck-result{padding:14px 2px;border-bottom:1px solid #36515a;overflow-wrap:anywhere}
.deck-result>div:first-child{flex:1;min-width:110px}.deck-result strong{color:#80d8ca;font-size:20px;min-width:90px}
.deck-result>div:last-child{min-width:min(100%,200px)}
.profile-section-nav{position:sticky;top:0;z-index:5;display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:6px;padding:8px 0;background:#0b1219}.profile-section-nav button{min-width:0;min-height:44px;padding:8px;border:1px solid #43525a;background:#0d161c;color:#dce2df;font:inherit}.profile-section-nav button[aria-current=page]{border-color:#d6b563;background:#2b2414;color:#f0d478}.profile-section-nav button:focus-visible{outline:2px solid #54c5cc;outline-offset:2px}@media(max-width:520px){.profile-section-nav button{font-size:12px;padding:6px 2px}}
.identity-copy{min-width:0;overflow-wrap:anywhere}
.identity-actions{grid-column:4;display:grid;grid-auto-flow:column;grid-auto-columns:minmax(0,1fr);gap:8px;min-width:0}
.profile-action{display:flex;box-sizing:border-box;min-height:44px;align-items:center;justify-content:center;padding:10px 14px;border:1px solid #e1c16c;font-size:14px;font-weight:900;text-align:center;text-decoration:none;white-space:nowrap}
.admin-button{background:#e1c16c;color:#101214}
.sandbox-button{border-color:#54888e;background:#10282d;color:#9ee5e8}
.profile-action:hover{filter:brightness(1.12)}
.profile-action:focus-visible{outline:2px solid #54c5cc;outline-offset:3px}
@media(max-width:1100px){.profile-page .identity{grid-template-columns:72px minmax(0,1fr) auto}.identity-actions{grid-column:2/-1;justify-self:end}}
@media(max-width:700px){.profile-page .identity{grid-template-columns:60px minmax(0,1fr)}.identity-actions{grid-column:1/-1;grid-auto-flow:row;grid-template-columns:repeat(2,minmax(0,1fr));justify-self:stretch}.profile-action:only-child{grid-column:1/-1}}
@media(max-width:520px){.profile-page .identity{grid-template-columns:52px minmax(0,1fr)}}
@media(max-width:360px){.identity-actions{grid-template-columns:minmax(0,1fr)}}
.statistics-range-panel{display:flex;align-items:end;justify-content:space-between;gap:18px;margin-top:12px;padding:16px;border:1px solid #35424a;background:#101821}.statistics-range-panel small{color:#52c3ca;font-weight:900;letter-spacing:.12em}.statistics-range-panel h2{margin:3px 0;font-size:20px}.statistics-range-panel p{margin:0;color:#819095;font-size:13px}.statistics-range-panel nav{display:flex;flex-wrap:wrap;gap:8px}.statistics-range-panel button{min-height:44px;padding:9px 14px;border:1px solid #536068;background:#0b1218;color:#aab4b8;font:inherit;font-weight:900}.statistics-range-panel button[aria-pressed=true]{border-color:#e1c16c;background:#2b2414;color:#f0d478}.statistics-range-panel button:focus-visible{outline:2px solid #54c5cc;outline-offset:2px}

.profile-page{min-height:100%;padding:30px clamp(18px,3vw,46px) 56px;font-family:'Microsoft YaHei','微软雅黑',sans-serif}.profile-page>header small{color:#52c3ca;font:900 14px monospace;letter-spacing:.18em}.profile-page>header h1{margin:5px 0;font-size:30px}.profile-page>header p{margin:0;color:#77858b;font-size:14px}.identity{display:grid;grid-template-columns:72px minmax(0,1fr) auto auto;align-items:center;gap:18px;margin-top:22px;padding:22px;border:1px solid rgba(226,191,105,.35);background:linear-gradient(120deg,#111a24,#251318)}.avatar{display:grid;width:64px;height:64px;place-items:center;border:1px solid #e1c16c;border-radius:50%;background:#172831;color:#e4c674;font-size:25px;font-weight:900}.identity small,.identity h2,.identity span{display:block}.identity small{color:#78858b;font-size:14px}.identity h2{margin:5px 0;font-size:22px}.identity span{color:#8a969b;font-size:14px}.record-chip{padding:14px;border-left:1px solid #48545b}.record-chip b,.record-chip span{display:block}.record-chip b{font-size:21px;color:#e2c372}.rank-overview{margin-top:12px;padding:20px;border:1px solid #6330a0;background:linear-gradient(135deg,#151027,#20113a)}.rank-overview>header{display:flex;align-items:flex-end;justify-content:space-between;border-bottom:1px solid #503078;padding-bottom:12px}.rank-overview h2{margin:4px 0 0}.rank-overview header small{color:#9b6ce0;font:900 14px monospace;letter-spacing:.16em}.rank-overview a{color:#cba6ff;font-size:14px;font-weight:900;text-decoration:none}.rank-body{display:grid;grid-template-columns:repeat(4,1fr);gap:8px;margin-top:12px}.rank-body article{padding:13px;border:1px solid #4d3470;background:#100c1c}.rank-body span,.rank-body b{display:block}.rank-body span{color:#8f80a2;font-size:14px}.rank-body b{margin-top:5px;color:#eadbff;font-size:16px}.profile-titles{display:flex;flex-wrap:wrap;gap:8px;margin-top:12px}.profile-titles span{padding:6px 10px;border:1px solid #e4ad3f;border-radius:4px;background:linear-gradient(135deg,#a56b13,#3e2204);color:#fff1a8;font-size:14px;font-weight:900;box-shadow:0 0 12px #d98d2f55}.rank-overview>p{margin:12px 0 0;color:#8c7d9d;font-size:14px}.stats{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:12px 0}.stats article{padding:16px;border:1px solid #35424a;background:#101821}.stats span,.stats b{display:block}.stats span{color:#748188;font-size:14px}.stats b{margin-top:5px;font-size:21px}.stats article:last-child{border-color:#7d2530;background:#241318}.stats article:last-child b{color:#e4c06d}.profile-grid{display:grid;grid-template-columns:minmax(250px,.65fr) minmax(0,1.35fr);align-items:start;gap:12px}.panel{padding:20px;border:1px solid #35424a;background:#101821}.panel>header{display:flex;align-items:center;justify-content:space-between;padding-bottom:13px;border-bottom:1px solid #35424a}.panel h2{margin:0;font-size:18px}.panel header span{color:#69767d;font-size:14px}.panel label{display:block;margin:18px 0;color:#aab2b5;font-size:14px;font-weight:900}.panel input{display:block;width:100%;margin-top:8px;padding:11px;border:1px solid #4b5860;background:#080e13;color:#fff}.public-settings{padding:16px}.public-settings .switch-row{align-items:flex-start;flex-direction:column;gap:12px;padding-bottom:0;border-bottom:0}.public-settings .switch-row button{width:100%}.switch-row{display:flex;align-items:center;justify-content:space-between;gap:20px;padding:14px 0;border-top:1px solid rgba(235,230,216,.08);border-bottom:1px solid rgba(235,230,216,.08)}.switch-row b,.switch-row span{display:block}.switch-row span{max-width:430px;margin-top:4px;color:#748087;font-size:14px;line-height:1.6}.switch-row button{min-width:100px;padding:9px;border:1px solid #536068;background:#0b1218;color:#90999e;font-weight:900}.switch-row button.on{border-color:#58c398;color:#7ae0b5}.primary{display:block;margin:16px 0 0 auto;padding:10px 18px;border:1px solid #e1c16c;background:#e1c16c;color:#080b0d;font-weight:900}.alternate-art-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:9px;margin-top:12px}.alternate-art-grid article{display:grid;grid-template-columns:52px minmax(0,1fr);align-items:center;gap:10px;padding:9px;border:1px solid #35424a;background:#0a1117}.alternate-art-grid img,.alternate-art-grid :deep(.l12-card-image){width:52px;height:72px;object-fit:cover}.alternate-art-grid article>div{display:grid;min-width:0;gap:4px}.alternate-art-grid b,.alternate-art-grid span,.alternate-art-grid small{display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.alternate-art-grid b{color:#f0d479;font-size:14px}.alternate-art-grid span,.alternate-art-grid small{color:#819095;font-size:12px}.alternate-art-empty{margin:16px 0 0;color:#7b888e;font-size:13px}.notice{position:fixed;right:24px;bottom:24px;z-index:90;max-width:min(520px,calc(100vw - 32px));margin:0;padding:12px 14px;border:1px solid #765f28;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584;font-size:14px;box-shadow:0 12px 32px #000a}
@media(max-width:700px){.profile-page{padding:20px 12px 48px}.identity{grid-template-columns:60px minmax(0,1fr)}.record-chip{grid-column:1/-1;border-left:0;border-top:1px solid #48545b}.identity-actions{grid-column:1/-1}.statistics-range-panel{align-items:stretch;flex-direction:column}.statistics-range-panel nav{display:grid;grid-template-columns:repeat(3,minmax(0,1fr))}.statistics-range-panel button{padding:8px 4px}.rank-body,.stats{grid-template-columns:1fr 1fr}.profile-grid{grid-template-columns:1fr}.switch-row{align-items:flex-start;flex-direction:column}.switch-row button{width:100%}}
@media(max-width:520px){.alternate-art-grid{grid-template-columns:1fr}.alternate-art-collection{padding:14px}}
.account-form{--l12-form-control-height:var(--target)}
.account-form label{display:grid;grid-template-rows:auto var(--l12-form-control-height,44px);gap:8px}
.account-form label input{box-sizing:border-box;height:var(--l12-form-control-height,44px);margin:0}
.account-form .primary{height:var(--l12-form-control-height,44px);margin:0}
.form-support,.auth-form .auth-notice{grid-column:1/-1}
@media(max-width:560px){.account-form{grid-template-columns:1fr}}
.logout{padding:10px 16px;border:1px solid #7e3c45;background:#2b1116;color:#eab5bb;font-weight:900}.admin-link{align-self:center;color:#e1c16c;font-size:14px;font-weight:900;text-decoration:none}
.mfa-boundary{grid-column:1/-1;display:flex;flex-direction:column;gap:5px;margin-top:14px;padding:11px;border-left:3px solid #8a6b32;background:#20190d}.mfa-boundary span,.mfa-boundary small{color:#859197;font-size:14px}.mfa-boundary small{line-height:1.6}
.password-required{padding:10px;border-left:3px solid #d96b72;background:#281217;color:#f0a4aa!important}
.title-manager{display:grid;grid-template-columns:minmax(0,1fr) minmax(260px,auto);align-items:center;gap:10px;margin-top:14px;padding:14px;border:1px solid #6a4a91;background:#100b1c}.title-manager-heading{display:flex;grid-column:1/-1;align-items:center;justify-content:space-between;gap:10px}.title-manager-heading button{flex:0 0 auto;margin-left:auto}.title-manager b,.title-manager span{display:block}.title-manager-description{color:#9a8aaa;font-size:14px;line-height:1.6}.title-manager-controls{display:grid;grid-template-columns:minmax(180px,260px) auto;gap:10px;justify-self:end}.title-manager select,.title-manager button{padding:10px;border:1px solid #8062a8;background:#090611;color:#eee2ff;font-weight:900}.title-manager button{border-color:#d5af55;background:#33260c;color:#f1d67d}.title-manager button:disabled{opacity:.45}.title-manager em{justify-self:end;color:#8c7d9d;font-size:14px;font-style:normal}@media(max-width:700px){.title-manager{grid-template-columns:1fr}.title-manager-heading{grid-column:1;flex-wrap:wrap}.title-manager-controls{width:100%;grid-template-columns:minmax(0,1fr) auto;justify-self:stretch}.title-manager em{justify-self:start}}@media(max-width:420px){.title-manager-heading button{width:100%;margin-left:0}.title-manager-controls{grid-template-columns:1fr}.title-manager-controls button{width:100%}}
.rank-links{display:flex;align-items:center;gap:9px}.rank-links button{padding:8px 11px;border:1px solid #a9873f;background:#261d0e;color:#f0d477;font-size:14px;font-weight:900}
.performance-panel{margin:0 0 12px;padding:18px;border:1px solid #36525a;background:linear-gradient(135deg,#101a23,#0a1016)}.performance-panel>header,.master-records>header{display:flex;align-items:flex-end;justify-content:space-between;gap:12px}.performance-panel h2{margin:4px 0 0}.performance-panel>header small{color:#55c6cd;font-size:12px;font-weight:900;letter-spacing:.12em}.performance-panel>header span,.master-records>header span{color:#77868b;font-size:12px}.side-stats{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:8px;margin-top:12px}.side-stats article{padding:11px;border:1px solid #304047;background:linear-gradient(135deg,#101a23,#091116)}.side-stats span,.side-stats b{display:block}.side-stats span{color:#7f8e93;font-size:12px}.side-stats b{margin-top:4px;color:#efd375;font-size:14px}.master-records{margin-top:14px;padding-top:13px;border-top:1px solid #304047}.master-records-head,.master-records article{display:grid;grid-template-columns:minmax(180px,1.1fr) repeat(3,minmax(145px,1fr));align-items:center;gap:10px;padding:8px 12px}.master-records-head{margin-top:10px;color:#697980;font-size:11px;font-weight:900}.master-records article{min-height:58px;margin-top:0;border-top:1px solid rgba(235,230,216,.09);background:#0a1217}.master-records article:hover{background:#111c26}.master-record{display:flex!important;align-items:center;gap:9px}.master-record img{box-sizing:border-box;width:42px;height:42px;flex:0 0 42px;border:1px solid #66747b;background:#080d11;object-fit:cover}.master-record>span{display:grid;gap:2px}.master-records article small,.master-records article>span{color:#8d999d;font-size:12px}.master-records article>span>b{color:#f0c86a}.master-records>p{color:#7f8c91;font-size:12px}@media(max-width:820px){.side-stats{grid-template-columns:1fr 1fr}.master-records-head{display:none}.master-records article{grid-template-columns:1fr 1fr;margin-top:7px;border:1px solid #293940}.master-record{grid-column:1/-1}}@media(max-width:520px){.performance-panel{padding:13px}.performance-panel>header{align-items:flex-start;flex-direction:column}.master-records article{grid-template-columns:1fr}.master-record{grid-column:auto}.master-record img{width:36px;height:36px;flex-basis:36px}}
.username-change-gate{position:fixed;z-index:1000;inset:0;display:grid;place-items:center;padding:18px;background:#020609e8;backdrop-filter:blur(8px)}.username-change-card{width:min(520px,100%);padding:26px;border:1px solid #9f7d36;background:#0d151b;color:#edf0ed;box-shadow:0 24px 80px #000}.username-change-card>small{color:#54c5cc;font-weight:900;letter-spacing:.14em}.username-change-card h2{margin:8px 0 10px;font-size:24px}.username-change-card>p{color:#99a5a8;line-height:1.7}.username-change-card>b{display:block;padding:10px 12px;border-left:3px solid #d7b75d;background:#211b0f;color:#f0d77f}.username-change-card label{display:block;margin-top:16px;font-weight:900}.username-change-card input{display:block;width:100%;box-sizing:border-box;margin-top:7px;padding:12px;border:1px solid #53626a;background:#070d11;color:#fff}.username-change-card label span{display:block;margin-top:5px;color:#77878c;font-size:13px;font-weight:500}.username-change-card>div{display:flex;justify-content:flex-end;gap:10px;margin-top:18px}.username-change-card .primary{margin:0}.username-change-error{padding:9px 11px;border-left:3px solid #d96b72;background:#281217;color:#f0a4aa!important}
@media(max-width:700px){.rank-overview>header{align-items:flex-start;flex-direction:column;gap:10px}.rank-links{width:100%;justify-content:space-between}}
@media(max-width:520px){.profile-page{padding:16px 12px 42px}.profile-page>header small{font-size:11px}.profile-page>header h1{margin:3px 0;font-size:25px}.profile-page>header p{font-size:12px}.identity{grid-template-columns:52px minmax(0,1fr);gap:12px;margin-top:14px;padding:14px}.avatar{width:48px;height:48px;font-size:20px}.identity small,.identity span{font-size:12px}.identity h2{margin:3px 0;font-size:19px}.record-chip{padding:10px}.record-chip b,.stats b{font-size:18px}.stats{gap:8px;margin:9px 0}.stats article{padding:12px}.stats span{font-size:12px}.panel{padding:15px}.panel h2{font-size:16px}.panel header span,.panel label,.switch-row span,.links span{font-size:12px}.panel label{margin:14px 0}.links a{padding:12px 2px}}
.rename-notice{padding:9px 11px;border-left:3px solid #d96b72;background:#281217;color:#f0a4aa!important}
.profile-quick-actions{display:none}.master-records>summary{list-style:none;cursor:pointer}.master-records>summary::-webkit-details-marker{display:none}.master-records>summary{display:flex;align-items:flex-end;justify-content:space-between;gap:12px}
@media(max-width:700px){
  .profile-quick-actions{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:6px;margin-top:9px}.profile-quick-actions button,.profile-quick-actions a{display:grid;min-height:var(--l12-site-hit,44px);place-items:center;padding:7px;border:1px solid #43525a;background:#0d161c;color:#dce2df;font-size:12px;font-weight:900;text-align:center;text-decoration:none}.profile-quick-actions button.on{border-color:#58c398;color:#7ae0b5}
.performance-panel{padding:12px}.performance-panel>header{align-items:flex-start}.side-stats{grid-template-columns:repeat(2,minmax(0,1fr))}
  .master-records>summary{min-height:44px;align-items:center}.master-records>summary span{max-width:58%;text-align:right}.master-records:not([open])> :not(summary){display:none}
  .switch-row button,.rank-links button,.title-manager button,.title-manager select{min-height:var(--l12-site-hit,44px)}
}
.season-history{min-width:0;margin:12px 0;padding:20px;border:1px solid #35424a;background:#101821;overflow-x:hidden}.season-history>header{display:flex;align-items:flex-end;justify-content:space-between;gap:12px;padding-bottom:12px;border-bottom:1px solid #35424a}.season-history>header small{color:#52c3ca;font:900 14px monospace;letter-spacing:.16em}.season-history>header h2{margin:4px 0 0}.season-history>header>span,.season-history>p{color:#7e8b91;font-size:14px}.season-history-list{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;margin-top:12px}.season-history-list>article{min-width:0;padding:14px;border:1px solid #4d3470;background:#100c1c}.season-history-list>article>header{display:flex;align-items:flex-start;justify-content:space-between;gap:10px}.season-history-list>article>header div{min-width:0}.season-history-list>article>header b,.season-history-list>article>header span{display:block;overflow-wrap:anywhere}.season-history-list>article>header>div>b{color:#eadbff}.season-history-list>article>header>div>span{margin-top:4px;color:#756b7e;font-size:12px}.season-history-facts{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:7px;margin-top:12px}.season-history-facts>span{min-width:0;padding:8px;border:1px solid #37284a;color:#8f80a2;font-size:12px;overflow-wrap:anywhere}.season-history-facts b{display:block;margin-top:3px;color:#ece5f4;font-size:14px}
.season-history-list{display:block;min-width:0}.season-history-head,.season-history-list>article{display:grid;grid-template-columns:minmax(128px,1.35fr) minmax(94px,1fr) minmax(54px,.6fr) minmax(72px,.8fr) minmax(74px,.8fr) minmax(64px,.7fr) minmax(78px,.8fr) minmax(180px,2fr);align-items:center;gap:8px}.season-history-head{padding:9px 12px;color:#8f80a2;font-size:12px;font-weight:900}.season-history-list>article{margin-top:6px;padding:10px 12px}.season-history-list>article>span{min-width:0;overflow-wrap:anywhere;font-size:13px}.season-history-list>article>span:first-child{font-weight:900}.season-history-list>article small{display:block;margin-top:3px;color:#a696b8;font-size:12px;font-weight:500}.season-history-titles{display:flex;flex-wrap:wrap;align-items:center;gap:4px}.season-history-titles :deep(.ranked-identity-badge){max-width:100%}
@media(max-width:1050px){.season-history-head{display:none}.season-history-list>article{grid-template-columns:repeat(4,minmax(0,1fr));gap:12px}.season-history-list>article>span[data-label]::before{content:attr(data-caption);display:block;margin-bottom:5px;color:#8f80a2;font-size:11px;font-weight:900}.season-history-list>article>span[data-label="称号"]{grid-column:1/-1}}
@media(max-width:700px){.season-history{padding:14px}.season-history>header{align-items:flex-start;flex-direction:column}.season-history-list>article{grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;padding:12px}.season-history-titles{align-content:start}}
.ranked-season-panel{min-width:0;margin-top:12px;border:1px solid #6330a0;background:#101821;overflow:hidden}
.ranked-season-panel>.rank-overview{min-width:0;margin:0;border:0;border-bottom:1px solid #503078}
.ranked-season-panel>.statistics-range-panel{min-width:0;margin:0;border:0;border-bottom:1px solid #35424a;background:#101821}
.ranked-season-panel .rank-body{grid-template-columns:repeat(4,minmax(0,1fr))}
.ranked-season-panel .rank-body article{min-width:0;overflow-wrap:anywhere}
.ranked-season-panel>.season-stats{min-width:0;margin:0;padding:14px 20px;border-bottom:1px solid #35424a;background:#101821;grid-template-columns:repeat(4,minmax(0,1fr))}
.ranked-season-panel>.season-history{min-width:0;margin:0;border:0;background:#101821}
@media(max-width:700px){.ranked-season-panel>.rank-overview{padding:14px}.ranked-season-panel>.season-stats{grid-template-columns:repeat(2,minmax(0,1fr));padding:14px}.ranked-season-panel>.season-history{padding:14px}}
.penalty-history-shell{min-width:0;margin:12px 0;border:1px solid #4f5e65;background:#111b24}.penalty-history-shell>summary{min-height:44px;padding:12px 18px;cursor:pointer;color:#d8bc69;font-weight:900}.penalty-history-shell>.penalty-history{margin:0;border:0;border-top:1px solid #4f5e65}

.profile-page .profile-section-nav{gap:0;border-bottom:1px solid #8db8c12c}
.profile-page .profile-section-nav button{color:#b3c6cc;background:none;border:0;box-shadow:none}
.profile-page .profile-section-nav button[aria-current=page]{background:linear-gradient(transparent,#358b983b);color:white;box-shadow:inset 0 -2px #68d1d6}
.profile-page .identity,.profile-page .rank-overview,.profile-page .public-settings,.profile-page .alternate-art-collection,.profile-page .reputation-panel{background:linear-gradient(120deg,#192e39db,#0e1b24d9);border:0;border-top:1px solid #8ac4ce38}
.profile-page .identity{margin:12px 0;gap:14px}
.identity .identity-copy,.identity h2{min-width:0;overflow-wrap:anywhere}
.profile-page .player-actions{grid-column:4;min-width:0;display:flex;align-items:center;gap:6px;flex-wrap:wrap}
.profile-page .player-actions .identity-actions{display:contents}
.profile-page .player-actions .profile-action{min-width:0;width:auto;padding:8px 12px;flex:auto;text-align:center;color:#9ccbd1;background:none;border:0}
.profile-page .player-actions .library{color:#e8ce92;background:#d7b46510}
.profile-page .rank-body{gap:0;background:#07131b65}
.profile-page .rank-body article{background:none;border:0;padding:12px}
.profile-page .rank-body b{font-variant-numeric:tabular-nums}
.profile-page .rank-overview>header small{color:#81cbce}
.profile-page .title-manager{border:0;border-top:1px solid #95cbd327;background:transparent}
.profile-page .switch-row{align-items:center;gap:12px}
.profile-page .switch-row button{flex:none;min-width:90px;width:auto;min-height:44px}
@media(max-width:700px){
 .profile-page .identity{display:grid;grid-template-columns:auto minmax(0,1fr) auto;padding:12px;gap:10px}
 .profile-page .identity .record-chip{grid-column:auto;width:auto;padding:0;border:0;display:grid;gap:4px;text-align:right}
 .profile-page .identity .player-actions{grid-column:1/-1;flex-direction:row;min-width:0;width:100%}
 .profile-page .rank-body{grid-template-columns:repeat(2,minmax(0,1fr))}
 .profile-page .switch-row{display:flex;flex-direction:row}
 .profile-page .identity .record-chip b{font-size:16px}
 .profile-page .identity .record-chip span{font-size:12px}
}
.profile-page .ranked-season-panel{border:0;background:transparent}
.profile-page .ranked-season-panel .rank-overview,.profile-page .rank-overview>header{border-color:#97b4c02b}
.profile-page .rank-overview .rank-links a{color:#88d6d5}
.profile-page .rank-body b{color:#ece8da}
.profile-page .rank-overview :is(p,.title-manager-description,.rank-body span){color:#adc1ca}
.profile-page .reputation-panel{margin-block:12px}
@media(max-width:360px){.profile-page .identity .record-chip{grid-column:2/-1;display:flex;gap:10px;text-align:left}}
@media(min-width:701px) and (max-width:1100px){.profile-page .identity .player-actions{grid-column:2/-1;justify-self:end}}
</style>
<style scoped src="./profileRecords.css"></style>
<style scoped src="./accountEntry.css"></style>
<style scoped src="./accountSecurity.css"></style>
<style src="./rankedHistory.css"></style>
<style src="./rankedHistory.mobile.css"></style>
