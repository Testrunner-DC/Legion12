<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { usesSiteUiStates } from './siteUiStateScope'
import { useRoute, useRouter } from 'vue-router'
import { cancelMatchmaking, inviteFriend, l12State, setSpectateTarget, spectateRoom, tournamentNoticeTokenMatches } from '@/l12/net'
import { authState, alternateArtApi, friendApi, login, platformState, register, telemetryApi, type AlternateArtGrantNotification, type PlatformFriend, type PlatformPresence } from '@/l12/platform'
import SiteIcon from './SiteIcon.vue'
import SiteFeedback from './SiteFeedback.vue'
import SocialPopover from './SocialPopover.vue'
import { chatResource } from '../chatResource'
import { friendResource } from '../friendResource'
import L12SettingsModal from './L12SettingsModal.vue'
import { focusDialog, handleDialogKeydown, visibleFocusTarget } from '../dialogFocus'
import { closeSettingsAndRestore, openBugFeedbackFromSettings, rememberSettingsOpener } from './bugFeedbackEntry'
import MaintenanceTicker from './MaintenanceTicker.vue'
import CardImage from '@/l12/CardImage.vue'
import SeasonSummaryNotice from './SeasonSummaryNotice.vue'
import { useIdleNotice } from './useIdleNotice'
import { useActionGate } from '@/l12/useActionGate'
import { generatedPlayerReleaseHistory } from './generatedPlayerRelease'

const siteBrandIcon = '/favicon.png'
const updateEntries = generatedPlayerReleaseHistory.slice(0, 10)

const route = useRoute()
const router = useRouter()
const mobileOpen = ref(false)
const mobileMenuButton = ref<HTMLButtonElement | null>(null)
const mobileDrawer = ref<HTMLElement | null>(null)
let bodyOverflowBeforeDrawer = ''
const modal = ref<'settings' | 'updates' | 'online' | null>(null)
const updateDialog = ref<HTMLElement | null>(null)
const socialOpen = ref(false)
const socialAnchor = ref<HTMLElement | null>(null)
const socialUtilityButton = ref<HTMLButtonElement | null>(null)
const chatUnread = computed(() => Object.values(chatResource.state.threads).reduce((sum, item) => sum + item.unread, 0))
const latestUnreadFriendId = computed(() => Object.values(chatResource.state.threads)
  .filter(item => item.scope === 'friend' && item.unread > 0)
  .map(item => {
    const entry = [...item.entries].reverse().find(candidate => candidate.senderId !== chatResource.state.accountId
      && candidate.seq > item.readSeq)
    return { peerAccountId: item.peerAccountId, createdAt: entry ? Date.parse(entry.createdAt) : 0, seq: entry?.seq ?? 0 }
  })
  .sort((a, b) => b.createdAt - a.createdAt || b.seq - a.seq || a.peerAccountId.localeCompare(b.peerAccountId))[0]?.peerAccountId ?? '')
const socialInitialTab = ref<'friends' | 'online'>('online')
const socialInitialPeerId = ref('')
function toggleSocial(event: Event) {
  socialAnchor.value = mobileOpen.value ? mobileMenuButton.value : (event.currentTarget as HTMLElement)
  if (!socialOpen.value) {
    socialInitialPeerId.value = latestUnreadFriendId.value
    socialInitialTab.value = socialInitialPeerId.value ? 'friends' : 'online'
  }
  socialOpen.value = !socialOpen.value
  closeMobileNav(false)
}
function refreshSocialReturnAnchor() {
  if (!socialOpen.value) return
  const menu = mobileMenuButton.value
  socialAnchor.value = menu && menu.getClientRects().length > 0
    ? menu : socialUtilityButton.value
}
const siteModalOpener = ref<HTMLElement | null>(null)
const mainNav = [
  { to: '/', icon: 'home', label: '主页' },
  { to: '/news', icon: 'news', label: '资讯' },
  { to: '/battle', icon: 'battle', label: '对战' },
  { to: '/decks', icon: 'decks', label: '牌库' },
  { to: '/cards', icon: 'archive', label: '图鉴' },
  { to: '/rules', icon: 'rules', label: '规则' },
  { to: '/me', icon: 'profile', label: '我的' },
]
const battleNav = [
  { to: '/', icon: 'home', label: '主页' },
  { to: '/battle', icon: 'battle', label: '大厅' },
  { to: '/battle/tournaments', icon: 'tournament', label: '赛事' },
  { to: '/decks?from=%2Fbattle', icon: 'decks', label: '牌库' },
  { to: '/battle/rankings', icon: 'ranking', label: '排行' },
  { to: '/battle/friends', icon: 'friends', label: '好友' },
  { to: '/battle/records', icon: 'records', label: '对局' },
]
const inBattleArea = computed(() => route.meta.section === 'battle'
  || (route.name === 'decks' && route.query.from === '/battle'))
const nav = computed(() => inBattleArea.value ? battleNav : mainNav)
const siteUiStates = computed(() => usesSiteUiStates(route.meta))
const readingRoutes = new Set(['home', 'news', 'news-detail', 'products', 'videos', 'rules', 'tutorial-preview', 'solo-challenges'])
const readingSurface = computed(() => typeof route.name === 'string' && readingRoutes.has(route.name))
const accountGate = computed(() => route.meta.requiresAccount === true && !platformState.account)
const authMode = ref<'login' | 'register'>('login')
const auth = reactive({ username: '', password: '' })
const authBusy = ref(false)
const authNotice = ref('')
async function submitAuth() {
  if (authBusy.value || !auth.username.trim() || !auth.password) return
  authBusy.value = true
  authNotice.value = ''
  try {
    if (authMode.value === 'login') await login(auth.username, auth.password)
    else await register(auth.username, auth.password)
    auth.password = ''
    if (platformState.account?.mustChangeUsername) await router.push({ name: 'me', query: { reason: 'username-change-required' } })
  } catch (error) {
    authNotice.value = error instanceof Error ? error.message : '登录失败'
  } finally { authBusy.value = false }
}

const presenceRows = computed(() => {
  const me = platformState.account?.id
  const rows = l12State.presence
  const owner = rows.find(player => player.friendStatus === 'self')
  return !me || (owner && owner.accountId !== me) ? [] : rows
})
const onlineFriends = computed(() => presenceRows.value.filter(player =>
  player.online && player.friendStatus === 'accepted' && player.accountId !== platformState.account?.id))
const onlineCount = computed(() => {
  const self = presenceRows.value.find(player => player.friendStatus === 'self')
  // Older servers send the complete list without an aggregate. A missing snapshot is unknown.
  return self ? self.onlineCount ?? presenceRows.value.length : '—'
})
const incomingRequests = computed(() => friendResource.accountId === platformState.account?.id
  ? friendResource.requests.filter(player => player.direction === 'incoming') : [])
const incomingRequestCount = computed(() => incomingRequests.value.length)
const socialPendingCount = computed(() => incomingRequestCount.value + chatUnread.value)
const socialLabel = computed(() => `在线人数与好友消息：${onlineCount.value} 人在线${socialPendingCount.value ? `，${socialPendingCount.value} 条待查看消息或申请` : ''}`)
const { isPending: onlineActionPending, run: runOnlineAction } = useActionGate()
const onlineNotice = ref('')
const onlineFriendActionKey = (playerId: string, accountId = platformState.account?.id ?? 'anonymous') =>
  `online-friend:${accountId}:${playerId}`
const alternateArtNotifications = ref<AlternateArtGrantNotification[]>([])
const noticePaused = computed(() => Boolean(route.meta.immersive || route.path === '/game'
  || l12State.pendingAction || l12State.matchFound || l12State.matchmaking?.queued
  || (l12State.game && l12State.game.phase !== 'GameOver')
  || modal.value || mobileOpen.value || socialOpen.value))
const artNotice = useIdleNotice(() => noticePaused.value,
  () => alternateArtNotifications.value.length > 0, refreshAlternateArtNotifications)
const currentAlternateArtNotification = computed(() =>
  artNotice.visible.value ? alternateArtNotifications.value[0] ?? null : null)
let alternateArtGeneration = 0
let alternateArtReading = false
let alternateArtDirty = false
async function refreshAlternateArtNotifications() {
  if (!platformState.account || !platformState.token) { alternateArtNotifications.value = []; return }
  if (alternateArtReading) { alternateArtDirty = true; return }
  const accountId = platformState.account.id
  alternateArtReading = true
  alternateArtDirty = false
  const generation = alternateArtGeneration
  try {
    const items = await alternateArtApi.notifications()
    if (generation === alternateArtGeneration && accountId === platformState.account?.id)
      alternateArtNotifications.value = items
  }
  catch { /* Preserve the last confirmed notifications on a transient failure. */ }
  finally {
    alternateArtReading = false
    if (alternateArtDirty) artNotice.request()
  }
}
async function closeAlternateArtNotification() {
  const current = currentAlternateArtNotification.value
  if (!current) return
  alternateArtNotifications.value = alternateArtNotifications.value.filter(item => item.id !== current.id)
  try { await alternateArtApi.acknowledgeNotification(current.id) } catch { /* 下次登录再次提示，避免静默丢失权益通知。 */ }
}
const connectionLabel = computed(() => {
  if (l12State.connectionIssue === 'authentication') return '登录状态失效'
  if (l12State.connectionIssue === 'superseded') return '已由其他页面接管'
  if (l12State.connectionIssue === 'maintenance') return '维护中 · 连接正常'
  if (l12State.status === 'connecting') return l12State.recoveryPhase === 'snapshot-received' ? '快照确认中' : '连接恢复中'
  if (l12State.status === 'online') return '连接正常'
  return l12State.connectionIssue === 'websocket' ? '对战连接中断' : '未连接'
})

function openMobileNav() { mobileOpen.value = true }
function closeMobileNav(restoreFocus = true) {
  mobileOpen.value = false
  if (restoreFocus) void nextTick(() => mobileMenuButton.value?.focus())
}
function toggleMobileNav() {
  if (mobileOpen.value) closeMobileNav()
  else openMobileNav()
}
function openSiteModal(next: 'settings' | 'updates' | 'online', event?: Event) {
  socialOpen.value = false
  // The drawer is about to close. Its button may still look visible during
  // the transition, but must never be the eventual return-focus target.
  siteModalOpener.value = mobileOpen.value && visibleFocusTarget(mobileMenuButton.value)
    ? mobileMenuButton.value : rememberSettingsOpener(event)
  closeMobileNav(false)
  modal.value = next
  if (next === 'updates') void nextTick(() => focusDialog(updateDialog.value))
}
function closeSiteSettings() {
  closeSiteModal()
}
function openSiteFeedback() {
  void openBugFeedbackFromSettings(() => { modal.value = null }, siteModalOpener.value, mobileMenuButton.value)
}
function closeSiteModal() {
  void closeSettingsAndRestore(() => { modal.value = null }, siteModalOpener.value, mobileMenuButton.value)
}
function onUpdateDialogKeydown(event: KeyboardEvent) {
  handleDialogKeydown(event, updateDialog.value, closeSiteModal)
}
function onMobileNavKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape' && mobileOpen.value) closeMobileNav()
}
watch(mobileOpen, async open => {
  if (open) {
    bodyOverflowBeforeDrawer = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    await nextTick()
    const firstAction = Array.from(mobileDrawer.value?.querySelectorAll<HTMLElement>('a[href],button:not(:disabled)') ?? [])
      .find(element => element.tabIndex >= 0 && element.getClientRects().length > 0
        && getComputedStyle(element).visibility === 'visible'
        && element.getAttribute('aria-disabled') !== 'true' && !element.closest('[hidden],[inert]'))
    firstAction?.focus()
  } else {
    document.body.style.overflow = bodyOverflowBeforeDrawer
  }
})

// Vue Router starts at an unmatched "/" while guards resolve. Record only
// the matched page, including a genuine first visit to the home page.
watch(() => route.matched?.length ? route.fullPath : null, path => {
  if (path === null) return
  socialOpen.value = false
  closeMobileNav(false)
  void telemetryApi.pageView(route.path).catch(() => { /* 统计失败不阻断玩家访问。 */ })
}, { immediate: true })
async function refreshPresence() {
  if (!platformState.account || !platformState.token) {
    l12State.presence = []
    return
  }
  const accountId = platformState.account.id
  const token = platformState.token
  const previous = l12State.presence
  try {
    const rows = await friendApi.presence()
    if (platformState.account?.id === accountId && platformState.token === token
      && l12State.status !== 'online' && l12State.presence === previous) l12State.presence = rows
  } catch { /* Keep the last confirmed presence snapshot. */ }
}
const activityLabel = (player: PlatformPresence) => ({ idle: '空闲', inRoom: '房间中', playing: '对局中', spectating: '观战中' }[player.activity])
function openFriendSearch() {
  socialOpen.value = false
  void router.push({ name: 'friends', query: { tab: 'add' } })
}
async function resolveOnlineFriend(player: PlatformFriend, accept: boolean) {
  const accountId = platformState.account?.id
  await runOnlineAction(onlineFriendActionKey(player.accountId, accountId), async () => {
    onlineNotice.value = ''
    try {
      const result = await friendApi.resolve(player.accountId, accept)
      if (accountId !== platformState.account?.id) return
      onlineNotice.value = result.message
      friendResource.requests = friendResource.requests.filter(request => request.accountId !== player.accountId)
      window.dispatchEvent(new Event('l12-friends-changed'))
    } catch (error) { if (accountId === platformState.account?.id) onlineNotice.value = error instanceof Error ? error.message : '好友申请处理失败' }
  })
}
function inviteOnlinePlayer(player: PlatformPresence) {
  onlineNotice.value = ''
  inviteFriend(player.accountId)
  onlineNotice.value = `已向 ${player.username} 发送对战邀请`
}
function watchOnlinePlayer(player: PlatformPresence) {
  if (!player.roomCode || !player.canSpectate) return
  // 记下被观战者账号，服务端据此把该玩家放在下方（谁的对局谁在下面）。
  setSpectateTarget(player.accountId)
  spectateRoom(player.roomCode)
  modal.value = null
  void router.push('/battle')
}
const waitingForMatch = computed(() => inBattleArea.value && (l12State.matchmaking?.queued || l12State.matchRequest) &&
  !l12State.matchFound && l12State.status === 'online' && authState.verified && platformState.token &&
  !!platformState.account?.id && !platformState.account.disabled && !platformState.account.deleted &&
  platformState.account.id === l12State.accountId)
const tournamentNoticeText = {
  announcement: '赛事发布了新公告', postpone: '赛事计划时间已调整', cancel: '赛事已取消', pairings: '新一轮对阵已公布',
}
const currentTournamentNotice = computed(() => {
  if (!inBattleArea.value) return null
  const value = l12State.tournamentNotices[0]
  return value && value.accountId === platformState.account?.id && value.accountId === l12State.accountId
    && tournamentNoticeTokenMatches(platformState.token) && Object.hasOwn(tournamentNoticeText, value.kind) ? value : null
})
function dismissTournamentNotice() {
  if (currentTournamentNotice.value) l12State.tournamentNotices.shift()
}
watch(() => [platformState.account?.id, platformState.token], () => {
  l12State.tournamentNotices = []
}, { flush: 'sync' })

function onPresenceResource(event: Event) {
  if ((event as CustomEvent).detail?.fallback === true && l12State.status !== 'online') void refreshPresence()
}
function onAlternateArtResource() { artNotice.request() }
watch([() => platformState.account?.id, () => platformState.token], () => {
  onlineNotice.value = ''
  alternateArtGeneration += 1
  alternateArtNotifications.value = []
  if (platformState.account && platformState.token) artNotice.request()
}, { flush: 'sync' })
onMounted(() => {
  window.addEventListener('keydown', onMobileNavKeydown)
  window.addEventListener('resize', refreshSocialReturnAnchor)
  window.addEventListener('l12-resource-presence', onPresenceResource)
  window.addEventListener('l12-resource-alternateArtNotifications', onAlternateArtResource)
})
onBeforeUnmount(() => {
  window.removeEventListener('keydown', onMobileNavKeydown)
  window.removeEventListener('resize', refreshSocialReturnAnchor)
  document.body.style.overflow = bodyOverflowBeforeDrawer
  window.removeEventListener('l12-resource-presence', onPresenceResource)
  window.removeEventListener('l12-resource-alternateArtNotifications', onAlternateArtResource)
})
</script>

<template>
  <div class="site-shell" data-l12-ui-system="site-v1">
    <SiteFeedback/>
    <header class="site-mobile-head ui-state-scope" :inert="Boolean(modal)">
      <router-link class="mobile-brand" to="/" title="返回主页"><img :src="siteBrandIcon" alt="十二军团"/></router-link>
      <button ref="mobileMenuButton" :aria-expanded="mobileOpen" aria-controls="site-mobile-drawer" :aria-label="mobileOpen ? '关闭导航' : '打开导航'" @click="toggleMobileNav">{{ mobileOpen ? '×' : '☰' }}</button>
    </header>

    <button v-if="mobileOpen" class="site-drawer-backdrop" type="button" aria-label="关闭导航" @click="closeMobileNav()"/>
    <aside id="site-mobile-drawer" ref="mobileDrawer" class="site-sidebar ui-state-scope" :class="{ open: mobileOpen }" :role="mobileOpen ? 'dialog' : undefined" :aria-modal="mobileOpen ? 'true' : undefined" :inert="Boolean(modal)">
      <router-link class="site-brand" to="/" title="十二军团官方网站">
        <img :src="siteBrandIcon" alt="十二军团"/>
      </router-link>

      <nav class="site-nav" aria-label="主要导航">
        <router-link v-for="item in nav" :key="item.to" :to="item.to" :title="item.label">
          <SiteIcon :name="item.icon"/><span>{{ item.label }}</span>
        </router-link>
      </nav>

      <div class="site-utilities">
        <button type="button" title="设置" aria-label="设置" @click="openSiteModal('settings', $event)"><SiteIcon name="settings"/></button>
        <button type="button" title="更新日志" aria-label="更新日志" @click="openSiteModal('updates', $event)"><SiteIcon name="updates"/></button>
        <button ref="socialUtilityButton" type="button" :class="{ 'has-unread': socialPendingCount > 0 }" :title="socialLabel" :aria-label="socialLabel" :aria-expanded="socialOpen" @click="toggleSocial($event)"><span class="utility-icon"><SiteIcon name="online"/><i>{{ onlineCount }}</i><b v-if="socialPendingCount" class="utility-unread" :aria-label="`${socialPendingCount} 条待查看消息或申请`">{{ socialPendingCount }}</b></span></button>
        <button type="button" class="connection" :class="l12State.status" :title="connectionLabel" :aria-label="connectionLabel"><span class="utility-icon"><SiteIcon name="connection"/><i/></span></button>
      </div>
    </aside>

    <aside v-if="waitingForMatch" class="queue-dock" aria-label="当前匹配" :inert="Boolean(modal)">
      <span role="status">{{ l12State.matchRequest === 'cancelling' ? '正在取消匹配' : l12State.matchRequest === 'joining'
        ? '正在加入匹配' : l12State.matchmaking?.mode === 'ranked' ? '排位匹配中' : '休闲匹配中' }}</span>
      <router-link v-if="route.path !== '/battle'" to="/battle">返回大厅</router-link>
      <button type="button" :disabled="!!l12State.matchRequest" @click="cancelMatchmaking()">取消匹配</button>
    </aside>
    <main class="site-content" :class="{ 'ui-state-scope': siteUiStates, 'reading-surface': readingSurface }" :inert="Boolean(modal)"><MaintenanceTicker v-if="route.meta.section === 'battle'"/><slot /></main>

    <div v-if="modal" class="site-modal-mask ui-state-scope" @click.self="closeSiteModal">
      <L12SettingsModal v-if="modal === 'settings'" @close="closeSiteSettings" @feedback="openSiteFeedback"/>

      <section v-else-if="modal === 'updates'" ref="updateDialog" class="site-modal update-modal" tabindex="-1" role="dialog" aria-modal="true" aria-labelledby="site-update-modal-title" @keydown="onUpdateDialogKeydown">
        <header><div><small>CHANGELOG</small><h2 id="site-update-modal-title">更新日志</h2></div><button type="button" aria-label="关闭更新日志" @click="closeSiteModal">×</button></header>
        <article v-for="entry in updateEntries" :key="entry.date">
          <time>{{ entry.date }}</time><h3>{{ entry.title }}</h3>
          <section v-for="section in entry.sections" :key="section.title" class="update-section">
            <h4>{{ section.title }}</h4>
            <ul><li v-for="item in section.items" :key="item">{{ item }}</li></ul>
          </section>
        </article>
      </section>

    </div>
    <SocialPopover v-if="socialOpen" :anchor="socialAnchor" :initial-tab="socialInitialTab" :initial-peer-id="socialInitialPeerId" @close="socialOpen = false">
      <template #online>
        <div class="online-summary">
          <b>在线好友 {{ onlineFriends.length }}</b>
          <button type="button" @click="openFriendSearch">添加好友</button>
        </div>
        <p v-if="onlineNotice" class="online-notice" role="status">{{ onlineNotice }}</p>
        <div v-for="player in incomingRequests" :key="'request-' + player.accountId" class="online-entry">
          <div class="online-identity"><b>{{ player.username }}</b><em class="online-unread">好友申请</em></div>
          <div class="online-actions">
            <button class="quiet" :disabled="onlineActionPending(onlineFriendActionKey(player.accountId))" @click="resolveOnlineFriend(player, false)">拒绝</button>
            <button :disabled="onlineActionPending(onlineFriendActionKey(player.accountId))" @click="resolveOnlineFriend(player, true)">{{ onlineActionPending(onlineFriendActionKey(player.accountId)) ? '处理中' : '接受' }}</button>
          </div>
        </div>
        <div v-for="player in onlineFriends" :key="player.accountId" class="online-entry">
          <i/><div class="online-identity"><b>{{ player.username }}</b><span>{{ activityLabel(player) }}</span></div>
          <div class="online-actions">
            <button v-if="player.activity === 'playing'" :disabled="!player.canSpectate" :title="player.actionReason || '进入该玩家的对局观战'" @click="watchOnlinePlayer(player)">观战</button>
            <button v-else class="quiet" :disabled="!player.canInvite" :title="player.actionReason || '邀请好友直接建立房间'" @click="inviteOnlinePlayer(player)">邀战</button>
          </div>
        </div>
        <div v-if="!onlineFriends.length" class="modal-empty">{{ onlineCount === '—' ? '连接后可查看在线好友' : '暂无好友在线' }}</div>
      </template>
    </SocialPopover>

    <div v-if="accountGate" class="site-modal-mask account-gate ui-state-scope">
      <section class="auth-modal account-entry" :class="{ registering: authMode === 'register' }" role="dialog" aria-labelledby="battle-account-heading">
        <div class="account-poster">
          <div class="account-crest"><img src="/favicon.png" alt=""/><div>十二军团<small>TWELVE LEGIONS</small></div></div>
          <div class="account-insignia"><span aria-hidden="true">✦</span>{{ authMode === 'register' ? '奥林匹斯　/　阿尔忒弥斯' : '天廷　/　杨戬' }}</div>
        </div>
        <div class="account-access">
          <div class="entry-fields">
            <div><small>BATTLE ACCOUNT</small><h2 id="battle-account-heading">登录后进入对战</h2></div>
            <p>对战、赛事、好友、排行榜和个人对局记录使用同一账号身份。</p>
            <div class="auth-tabs">
              <button :class="{ active: authMode === 'login' }" :aria-pressed="authMode === 'login'" :disabled="authBusy" @click="authMode = 'login'">登录</button>
              <button :class="{ active: authMode === 'register' }" :aria-pressed="authMode === 'register'" :disabled="authBusy" @click="authMode = 'register'">注册</button>
            </div>
            <form :aria-busy="authBusy" @submit.prevent="submitAuth">
              <label>用户名<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3a5 5 0 1 1 0 10 5 5 0 0 1 0-10M3 21c.5-9 17.5-9 18 0"/></svg><input v-model="auth.username" :placeholder="authMode === 'register' ? '2–11 个可见字符' : '请输入用户名'" autocomplete="username" required :disabled="authBusy"/></span></label>
              <label>密码<span><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10h16v11H4zM7 10V7a5 5 0 0110 0v3M12 14v3"/></svg><input v-model="auth.password" type="password" placeholder="请输入密码" maxlength="128" :autocomplete="authMode === 'login' ? 'current-password' : 'new-password'" required :disabled="authBusy"/></span></label>
              <small v-if="authMode === 'register'" class="form-support">用户名长度为 2–11 个可见字符，不得包含冒充官方、辱骂、色情、违法交易或广告导流内容。</small>
              <p v-if="authNotice" role="alert" class="auth-notice">{{ authNotice }}</p>
              <button type="submit" class="auth-submit" :disabled="authBusy || !auth.username.trim() || !auth.password">{{ authMode === 'login' ? '登录并进入' : '注册并进入' }}<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m8 5 7 7-7 7"/></svg></button>
            </form>
            <button class="auth-home" @click="router.push('/')"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M21 12H3m7 7-7-7 7-7"/></svg>返回主页</button>
          </div>
        </div>
      </section>
    </div>

    <div v-if="currentAlternateArtNotification" class="site-modal-mask alternate-art-notification-mask ui-state-scope">
      <section class="site-modal alternate-art-notification" role="dialog" aria-modal="true" aria-labelledby="alternate-art-notification-title">
        <header><div><h2 id="alternate-art-notification-title">获得异画！</h2></div></header>
        <div class="alternate-art-reward"><CardImage :card-id="currentAlternateArtNotification.cardImageId || currentAlternateArtNotification.baseCardId" :legacy-url="currentAlternateArtNotification.builtIn ? undefined : (currentAlternateArtNotification.imageUrl || currentAlternateArtNotification.thumbnailUrl)" :alt="currentAlternateArtNotification.displayName" intent="detail"/><div><p>恭喜你获得〈{{ currentAlternateArtNotification.displayName }} {{ currentAlternateArtNotification.artCode }}〉</p><p v-if="currentAlternateArtNotification.reason.trim()" class="alternate-art-reason">{{ currentAlternateArtNotification.reason }}</p></div></div>
        <button class="alternate-art-confirm" type="button" @click="closeAlternateArtNotification">确认</button>
      </section>
    </div>

    <aside v-if="currentTournamentNotice" class="tournament-key-notice" role="status" aria-live="polite">
      <span><b>{{ currentTournamentNotice.name }}</b> · {{ tournamentNoticeText[currentTournamentNotice.kind] }}</span>
      <router-link :to="'/battle/tournaments/' + encodeURIComponent(currentTournamentNotice.code) + '?notice=' + currentTournamentNotice.kind" @click="dismissTournamentNotice()">{{ currentTournamentNotice.kind === 'pairings' ? '查看我的桌次' : '查看赛事' }}</router-link>
      <button type="button" aria-label="关闭赛事提醒" @click="dismissTournamentNotice()">×</button>
    </aside>
    <SeasonSummaryNotice :suspended="noticePaused || Boolean(currentAlternateArtNotification)"/>

  </div>
</template>

<style scoped>
.queue-dock{position:absolute;inset:auto 0 0 var(--nav-w);display:flex;align-items:center;gap:8px;box-sizing:border-box;padding:3px 10px calc(3px + env(safe-area-inset-bottom));border-top:1px solid #927549;background:#0c1b21;color:#f4d394;font-size:14px;z-index:5}
.queue-dock>span{flex:1;min-width:0}
.queue-dock a,.queue-dock button{display:flex;align-items:center;box-sizing:border-box;min-height:40px;padding:4px 8px;border-radius:0;border:1px solid #476066;color:#e5eeee;background:#14282f;font:inherit;text-decoration:none;cursor:pointer}
.queue-dock button:disabled{opacity:.65;cursor:default}
.site-shell .queue-dock + .site-content{bottom:calc(47px + env(safe-area-inset-bottom))}
.site-shell .queue-dock ~ .tournament-key-notice{bottom:calc(55px + env(safe-area-inset-bottom))}
.site-shell:has(.battle-pairing) .tournament-key-notice,.site-shell:has(.battle-hub .cancel-match) .queue-dock{display:none}
.site-shell:has(.battle-hub .cancel-match) .queue-dock + .site-content{bottom:0}
@media(max-width:380px){.queue-dock{gap:4px;padding-inline:6px;font-size:13px}}
.tournament-key-notice{position:fixed;z-index:150;right:16px;bottom:16px;display:flex;align-items:center;gap:12px;max-width:min(440px,calc(100vw - 32px));padding:12px;background:var(--l12-ui-panel);border:1px solid var(--l12-ui-line-strong);color:var(--l12-ui-text)}
.tournament-key-notice span{min-width:0;overflow-wrap:anywhere}.tournament-key-notice a,.tournament-key-notice button{flex:none;min-height:40px;display:inline-flex;align-items:center;justify-content:center}.tournament-key-notice button{min-width:40px}@media(max-width:700px){.tournament-key-notice{bottom:max(12px,env(safe-area-inset-bottom))}}
.site-shell{--nav-w:92px;--mobile-head-h:58px;width:100vw;height:100vh;height:100dvh;background:radial-gradient(circle at 80% 10%,rgba(18,101,108,.12),transparent 34%),radial-gradient(circle at 12% 84%,rgba(121,22,32,.13),transparent 35%),#060a0d;color:#f2f0e9;font-family:'Microsoft YaHei','微软雅黑',system-ui,sans-serif}.site-sidebar{position:fixed;z-index:40;inset:0 auto 0 0;width:var(--nav-w);display:flex;flex-direction:column;border-right:1px solid rgba(232,227,213,.16);background:#0d1318}.site-brand{display:flex;height:96px;flex-direction:column;align-items:center;justify-content:center;gap:5px;color:#f3eee1;text-decoration:none}.site-brand img{width:44px;height:44px;border:0;border-radius:0;object-fit:contain;filter:brightness(0) invert(1)}.site-nav{display:flex;flex:1;min-height:0;flex-direction:column;justify-content:flex-start;overflow-y:auto}.site-nav a{position:relative;display:flex;min-height:58px;flex-direction:column;align-items:center;justify-content:center;gap:5px;border:0;background:transparent;color:#7d8991;text-decoration:none}.site-nav a:hover,.site-nav a.router-link-active{background:linear-gradient(90deg,rgba(48,181,190,.2),transparent);color:#f4f1e9}.site-nav a.router-link-active::before{content:'';position:absolute;left:0;top:12px;bottom:12px;width:3px;background:#51c5cc;box-shadow:0 0 12px #51c5cc}.site-nav b{font-size:15px}.site-nav span{font-size:14px;font-weight:900}.site-utilities{display:flex;flex:0 0 auto;flex-direction:column;align-items:center;gap:2px;padding:4px 0;border-top:1px solid rgba(232,227,213,.12)}.site-utilities button{position:relative;display:grid;width:44px;min-width:44px;height:44px;min-height:44px;place-items:center;padding:0;border:0;background:transparent;color:#7d8991}.site-utilities .connection i{width:8px;height:8px;border-radius:50%;background:#6b7272}.site-utilities .connection.online i{background:#55c99a;box-shadow:0 0 8px #55c99a}.site-utilities .connection.connecting i{background:#d7b15f}.site-content{position:absolute;inset:0 0 0 var(--nav-w);overflow:auto}.site-mobile-head{display:none}.site-modal-mask{position:fixed;z-index:100;inset:0;display:grid;place-items:center;padding:20px;background:rgba(1,4,7,.75);backdrop-filter:blur(10px)}.site-modal{width:min(560px,94vw);max-height:min(720px,90vh);overflow:auto;border:1px solid rgba(235,230,216,.28);background:#111923;box-shadow:0 28px 90px #000;padding:24px}.site-modal>header{display:flex;align-items:center;justify-content:space-between;padding-bottom:15px;border-bottom:1px solid rgba(235,230,216,.14)}.site-modal header small{color:#51c5cc;font:900 14px monospace;letter-spacing:.18em}.site-modal h2{margin:4px 0 0;font-size:24px}.site-modal header button{width:34px;height:34px;border:1px solid #48545c;background:#0a1016;color:#fff}.setting-row{display:flex;align-items:center;justify-content:space-between;gap:18px;padding:18px 0;border-bottom:1px solid rgba(235,230,216,.1)}.setting-row b,.setting-row span{display:block}.setting-row span{margin-top:5px;color:#7f8b93;font-size:14px}.setting-row select,.toggle{min-width:118px;padding:10px;border:1px solid #52606a;background:#081018;color:#fff;font-weight:900}.toggle.on{border-color:#54b48f;color:#7ee2b9}.setting-note{color:#7e898f;font-size:14px;line-height:1.7}.update-modal article{padding:18px 0;border-bottom:1px solid rgba(235,230,216,.1)}.update-modal time{color:#d6ad59;font-size:14px;font-weight:900}.update-modal h3{margin:6px 0;font-size:15px}.update-modal code{display:inline-block;padding:3px 6px;border:1px solid #6f602e;color:#e5c866;font-size:14px}.update-modal li{margin:7px 0;color:#a8b0b3;font-size:14px;line-height:1.6}.online-entry{display:flex;align-items:center;gap:12px;margin-top:12px;padding:14px;background:#0a1118}.online-entry>i{flex:0 0 auto;width:9px;height:9px;border-radius:50%;background:#55c99a;box-shadow:0 0 8px #55c99a}.online-identity{min-width:0;flex:1}.online-entry b,.online-entry span{display:block}.online-entry span{margin-top:3px;color:#718088;font-size:14px}.online-actions{display:flex;flex:0 0 auto;gap:7px}.online-actions button{min-width:82px;padding:8px 10px;border:1px solid #d2b35f;background:#29220f;color:#f0d478;font-size:14px;font-weight:900}.online-actions button:disabled{border-color:#3f484e;background:#121920;color:#68747a;cursor:not-allowed}.online-notice{margin:12px 0 0;padding:9px 11px;border-left:3px solid #51c5cc;background:#0a151b;color:#9fd5d8;font-size:14px}.modal-empty{margin-top:18px;padding:38px 20px;border:1px dashed #39444b;color:#738089;text-align:center;font-size:14px;line-height:1.7}
@media(max-width:700px){.site-shell{--nav-w:0px}.site-mobile-head{position:fixed;z-index:60;top:0;left:0;right:0;height:58px;display:flex;align-items:center;justify-content:space-between;padding:0 14px;border-bottom:1px solid rgba(232,227,213,.16);background:#0d1318}.mobile-brand{display:flex;align-items:center;gap:9px;color:#fff;text-decoration:none}.mobile-brand b{display:grid;width:30px;height:30px;place-items:center;border:1px solid #d8b362;font:900 14px Georgia}.mobile-brand span{font-weight:900}.site-mobile-head button{width:38px;height:38px;border:1px solid #46525a;background:#111a22;color:#fff;font-size:20px}.site-sidebar{top:58px;width:min(310px,84vw);transform:translateX(-105%);transition:transform .2s}.site-sidebar.open{transform:none;box-shadow:18px 0 50px #000}.site-brand{display:none}.site-nav a{min-height:52px;flex-direction:row;justify-content:flex-start;padding:0 24px;gap:15px}.site-nav span{font-size:14px}.site-utilities{display:grid;grid-template-columns:repeat(2,44px);grid-auto-rows:44px;justify-content:center;gap:2px;padding:4px max(6px,env(safe-area-inset-right,0px)) 4px max(6px,env(safe-area-inset-left,0px))}.site-utilities button{width:44px}.site-content{top:58px}.site-modal{padding:18px}.setting-row{align-items:flex-start;flex-direction:column}.setting-row select,.toggle{width:100%}}
.utility-icon{position:relative;display:grid;place-items:center}.utility-icon>i{position:absolute;top:-7px;right:-9px;display:grid!important;min-width:15px!important;width:auto!important;height:15px!important;place-items:center;padding:0 3px;border-radius:8px!important;background:#71303a;color:#fff;font:900 14px monospace!important;font-style:normal}.site-utilities .connection .utility-icon>i{top:auto;right:-5px;bottom:-3px;width:7px!important;min-width:7px!important;height:7px!important;padding:0;border-radius:50%!important;background:#6b7272}.site-utilities .connection.online .utility-icon>i{background:#55c99a!important;box-shadow:0 0 8px #55c99a}.site-utilities .connection.connecting .utility-icon>i{background:#d7b15f!important}
.site-utilities .utility-unread{position:absolute;right:-8px;bottom:-7px;display:grid;min-width:18px;height:18px;place-items:center;padding:0 3px;border-radius:10px;background:#be3340;color:#fff;font:900 12px/1 monospace}.site-utilities button.has-unread{color:#f2d478}.online-unread{display:inline-block!important;margin-top:5px!important;padding:2px 6px;border:1px solid #a93642;background:#2d1117;color:#ef9ca5!important;font-size:12px!important;font-style:normal;font-weight:900}.online-actions{flex-wrap:wrap;justify-content:flex-end}
.audio-setting{display:flex;align-items:center;gap:12px}.audio-setting input{width:150px}
@media(max-width:700px){.mobile-brand img{width:30px;height:30px;border:0;border-radius:0;object-fit:contain;filter:brightness(0) invert(1)}.mobile-brand b{display:none}}
.account-gate{z-index:140}
.alternate-art-notification-mask{z-index:180}.alternate-art-notification{width:min(660px,92vw)}.alternate-art-reward{display:grid;grid-template-columns:minmax(150px,220px) minmax(0,1fr);align-items:center;gap:24px;margin-top:18px}.alternate-art-reward>img,.alternate-art-reward>:deep(.l12-card-image){width:100%;max-height:330px;object-fit:contain;background:#050708}.alternate-art-reward p{margin:0;color:#f2d77e;font-size:18px;font-weight:900;line-height:1.75}.alternate-art-reward span,.alternate-art-reward small{display:block;margin-top:10px;color:#8e9ba0}.alternate-art-confirm{width:100%;margin-top:20px;padding:12px;border:1px solid #e1c16c;background:#e1c16c;color:#080b0d;font-weight:900}@media(max-width:700px){.alternate-art-notification-mask{align-items:center;padding:max(14px,env(safe-area-inset-top)) max(14px,env(safe-area-inset-right)) max(14px,env(safe-area-inset-bottom)) max(14px,env(safe-area-inset-left))}.alternate-art-notification{width:min(520px,100%);border:1px solid #526067}.alternate-art-reward{grid-template-columns:110px minmax(0,1fr);gap:14px}.alternate-art-reward p{font-size:15px}.alternate-art-reward>img,.alternate-art-reward>:deep(.l12-card-image){max-height:190px}}
.online-summary{display:flex;align-items:center;justify-content:space-between;gap:8px;font-size:14px;color:#b6dedb}
.online-summary button{min-height:40px;border:1px solid #397474;background:#0e292e;color:#a9e5da;padding:6px 12px;font-size:14px;font-weight:700}
.online-entry .online-identity{overflow-wrap:anywhere}
.online-actions button.quiet{border-color:#4b565c;background:#0b1217;color:#9ba5aa}
.update-modal{width:min(680px,94vw)}
.update-modal h3{font-size:17px}
.update-section{margin-top:18px}
.update-section h4{margin:0 0 8px;padding-left:9px;border-left:3px solid #d6ad59;color:#f0ede5;font-size:14px}
.update-modal ul{margin:0;padding-left:20px}
.update-modal li{margin:8px 0;color:#b2b9bc;line-height:1.75}
@media(max-width:700px){.site-content{right:0;bottom:0;overflow-x:clip;overscroll-behavior-y:contain;padding-bottom:env(safe-area-inset-bottom)}.site-modal-mask{align-items:end;padding:0;background:rgba(1,4,7,.82)}.site-modal{width:100%;max-height:min(92dvh,760px);padding:18px max(16px,env(safe-area-inset-right)) max(18px,env(safe-area-inset-bottom)) max(16px,env(safe-area-inset-left));border-right:0;border-bottom:0;border-left:0}.site-modal>header{padding-top:0}.online-entry{align-items:flex-start;flex-wrap:wrap}.online-actions{width:100%}.online-actions button{flex:1}.update-modal{max-height:92dvh}.setting-row{gap:10px}}
.site-drawer-backdrop{display:none}
@media(max-width:700px){
  .site-shell{--mobile-head-h:calc(58px + env(safe-area-inset-top,0px))}
  .site-mobile-head{box-sizing:border-box;height:var(--mobile-head-h);padding:env(safe-area-inset-top,0px) max(14px,env(safe-area-inset-right,0px)) 0 max(14px,env(safe-area-inset-left,0px))}
  .site-mobile-head button{min-width:44px;min-height:44px}
  .site-sidebar{top:var(--mobile-head-h);bottom:0;z-index:55;padding-bottom:env(safe-area-inset-bottom,0px);overscroll-behavior:contain}
  .site-nav{justify-content:flex-start}
  .site-content{top:var(--mobile-head-h)}
  .site-drawer-backdrop{position:fixed;z-index:50;inset:var(--mobile-head-h) 0 0;display:block;border:0;background:var(--l12-scrim-drawer,rgba(2,6,9,.72));backdrop-filter:blur(7px)}
  .site-nav a,.site-utilities button{min-height:var(--l12-site-hit,44px)}
}
/* A low usable height is the same interaction constraint as a narrow phone.
   Switch to the drawer by viewport geometry, not by physical orientation. */
@media(max-height:640px){
  .site-shell{--nav-w:0px;--mobile-head-h:calc(58px + env(safe-area-inset-top,0px))}
  .site-mobile-head{position:fixed;z-index:60;top:0;left:0;right:0;box-sizing:border-box;height:var(--mobile-head-h);display:flex;align-items:center;justify-content:space-between;padding:env(safe-area-inset-top,0px) max(14px,env(safe-area-inset-right,0px)) 0 max(14px,env(safe-area-inset-left,0px));border-bottom:1px solid rgba(232,227,213,.16);background:#0d1318}
  .mobile-brand{display:flex;align-items:center;gap:9px;color:#fff;text-decoration:none;min-width:44px;min-height:44px}.mobile-brand img{width:30px;height:30px;border:0;border-radius:0;object-fit:contain;filter:brightness(0) invert(1)}.mobile-brand b{display:none}.mobile-brand span{font-weight:900}.site-mobile-head button{width:44px;height:44px;border:1px solid #46525a;background:#111a22;color:#fff;font-size:20px}
  .site-sidebar{top:var(--mobile-head-h);bottom:0;z-index:55;width:min(310px,84vw);padding-bottom:env(safe-area-inset-bottom,0px);transform:translateX(-105%);transition:transform .2s;overscroll-behavior:contain}.site-sidebar.open{transform:none;box-shadow:18px 0 50px #000}.site-brand{display:none}
  .site-nav{justify-content:flex-start}.site-nav a{min-height:var(--l12-site-hit,44px);flex-direction:row;justify-content:flex-start;padding:0 24px;gap:15px}.site-nav span{font-size:14px}
  .site-utilities{display:grid;grid-template-columns:repeat(2,44px);grid-auto-rows:44px;justify-content:center;gap:2px;padding:4px max(6px,env(safe-area-inset-right,0px)) 4px max(6px,env(safe-area-inset-left,0px))}.site-utilities button{width:44px}
  .site-content{top:var(--mobile-head-h);right:0;bottom:0;overflow-x:clip;overscroll-behavior-y:contain;padding-bottom:env(safe-area-inset-bottom)}
  .site-drawer-backdrop{position:fixed;z-index:50;inset:var(--mobile-head-h) 0 0;display:block;border:0;background:var(--l12-scrim-drawer,rgba(2,6,9,.72));backdrop-filter:blur(7px)}
  .site-modal-mask{align-items:end;padding:0;background:rgba(1,4,7,.82)}.site-modal{width:100%;max-height:min(92dvh,760px);padding:18px max(16px,env(safe-area-inset-right)) max(18px,env(safe-area-inset-bottom)) max(16px,env(safe-area-inset-left));border-right:0;border-bottom:0;border-left:0}.site-modal>header{padding-top:0}.setting-row{align-items:flex-start;flex-direction:column;gap:10px}.setting-row select,.toggle{width:100%}.online-entry{align-items:flex-start;flex-wrap:wrap}.online-actions{width:100%}.online-actions button{flex:1}.update-modal{max-height:92dvh}
}
/* Tighten horizontal space only; preserve full-height rail/drawer and tool layout. */
.site-shell{--nav-w:72px}
@media(max-width:700px),(max-height:640px){
  .site-shell{--nav-w:0px}
  .site-sidebar{width:min(184px,84vw)}
}
.mobile-brand{min-width:44px;min-height:44px}.site-mobile-head button{min-width:44px;min-height:44px}
</style>
<style scoped src="./accountEntry.css"></style>
<style src="./readingSurface.css"></style>
