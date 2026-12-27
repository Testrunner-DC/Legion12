<script setup lang="ts">
import { computed, nextTick, defineAsyncComponent, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { connect, inviteFriend, l12State, setSpectateTarget, spectateRoom } from '@/l12/net'
import { friendApi, platformState, type PlatformFriend } from '@/l12/platform'
import { friendResource, refreshFriendResource, resetFriendResource } from '@/l12/friendResource'
import { useActionGate } from '@/l12/useActionGate'
import { isFriendOnline, partitionFriends } from '@/l12/friendListPresentation'
import { chatResource } from '../chatResource'
import ChatPanel from './ChatPanel.vue'
const FriendHistoryPanel = defineAsyncComponent(() => import('./FriendHistoryPanel.vue'))
const historyVisible = ref(false)

const tab = ref<'friends' | 'requests' | 'add' | 'blocked'>('friends')
const route = useRoute()
const router = useRouter()
watch(() => route.query.tab, value => {
  if (value === 'add' || value === 'requests') tab.value = value
}, { immediate: true })
watch(tab, value => {
  if ((route.query.tab === 'add' || route.query.tab === 'requests') && route.query.tab !== value) {
    void router.replace({ query: { ...route.query, tab: undefined }, hash: route.hash })
  }
})
const query = ref('')
const friends = computed(() => friendResource.friends)
const requests = computed(() => friendResource.requests)
const results = ref<PlatformFriend[]>([])
const blocked = computed(() => friendResource.blocked)
const presence = computed(() => l12State.presence)
const selectedId = ref('')
watch(selectedId, () => { historyVisible.value = false; managing.value = false })
const pageHead = ref<HTMLElement>()
const headHeight = ref(0)
let headObserver: ResizeObserver | undefined
const busy = ref(false)
const { pending: actionBusy, isPending: actionPending, run: runAction } = useActionGate()
const notice = ref('')
const incoming = computed(() => requests.value.filter(item => item.direction === 'incoming'))
const outgoing = computed(() => requests.value.filter(item => item.direction === 'outgoing'))
const presenceById = computed(() => new Map(presence.value.map(item => [item.accountId, item])))
const friendPartition = computed(() => partitionFriends(friends.value, presenceById.value))
const orderedFriends = computed(() => friendPartition.value.ordered)
const onlineCount = computed(() => friendPartition.value.onlineCount)
const selected = computed(() => friends.value.find(item => item.accountId === selectedId.value) ?? orderedFriends.value[0])
const selectedPresence = computed(() => selected.value ? presenceById.value.get(selected.value.accountId) : undefined)
const selectedOnline = computed(() => Boolean(selected.value && isFriendOnline(selected.value, presenceById.value)))
const avatarTone = (name: string) => 'tone-' + ((name.codePointAt(0) ?? 0) % 4)
const rosterQuery = ref('')
// Name changes invalidate the search labels. Presence changes only reorder matches.
const rosterNames = computed(() => new Map(friends.value.map(friend => [friend, friend.username.toLocaleLowerCase()] as const)))
const visibleFriends = computed(() => {
  const term = rosterQuery.value.trim().toLocaleLowerCase()
  if (!term) return orderedFriends.value
  const names = rosterNames.value
  return orderedFriends.value.filter(friend => names.get(friend)?.includes(term))
})
const unread = (id: string) => chatResource.state.threads[JSON.stringify(['friend', id, ''])]?.unread ?? 0
function activity(friend: PlatformFriend) {
  if (!isFriendOnline(friend, presenceById.value)) return '离线'
  switch (presenceById.value.get(friend.accountId)?.activity) {
    case 'playing': return '对局中'
    case 'inRoom': return '房间中'
    case 'spectating': return '观战中'
    default: return '在线'
  }
}
const detail = ref(false)
const smallScreen = typeof window !== 'undefined' ? window.matchMedia('(max-width: 700px)') : undefined
const narrow = ref(!!smallScreen?.matches)
const managing = ref(false)
const roster = ref<HTMLElement>()
const summary = ref<HTMLElement>()
let listScroll = 0
function updateScreen() { narrow.value = !!smallScreen?.matches }
function scroller() { return pageHead.value?.closest<HTMLElement>('.site-content') }
async function choose(id: string) {
  listScroll = scroller()?.scrollTop ?? 0
  selectedId.value = id
  detail.value = true
  managing.value = false
  notice.value = ''
  if (narrow.value) {
    await nextTick()
    scroller()?.scrollTo({ top: 0, behavior: 'instant' })
    summary.value?.focus({ preventScroll: true })
  }
}
async function backToList() {
  detail.value = false
  managing.value = false
  await nextTick()
  scroller()?.scrollTo({ top: listScroll, behavior: 'instant' })
  roster.value?.querySelector<HTMLButtonElement>('button[data-selected=true]')?.focus({ preventScroll: true })
}
watch(tab, (current, previous) => {
  if (current === 'add' || previous === 'add') {
    searchId++
    results.value = []
    busy.value = false
    searched.value = false
  }
  detail.value = false
  managing.value = false
  if (current !== 'blocked') notice.value = ''
  scroller()?.scrollTo({ top: 0, behavior: 'instant' })
})
let searchId = 0
let accountEpoch = 0
const searched = ref(false)
watch(query, () => { searchId++; busy.value = false; results.value = []; searched.value = false; notice.value = '' }, { flush: 'sync' })
const sendingTo = ref('')
watch(() => l12State.notice, message => { if (message) notice.value = '' })
let inviteTimer: ReturnType<typeof setTimeout> | undefined
function clearSending() {
  clearTimeout(inviteTimer)
  if (notice.value.startsWith('正在向') && sendingTo.value) notice.value = ''
  sendingTo.value = ''
}
watch(() => [l12State.outgoingFriendInvitation, l12State.notice, l12State.status], () => {
  if (l12State.outgoingFriendInvitation || l12State.notice || l12State.status !== 'online') clearSending()
})
const actionKey = (player: PlatformFriend) => `friend:${player.accountId}`

async function refresh() {
  const epoch = accountEpoch
  try {
    await refreshFriendResource()
    if (epoch !== accountEpoch) return
    if (!friends.value.some(item => item.accountId === selectedId.value)) { selectedId.value = orderedFriends.value[0]?.accountId ?? ''; detail.value = false }
  }
  catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '好友数据读取失败' }
}
async function search(keepNotice = false) {
  if (busy.value || !query.value.trim()) return
  const id = ++searchId
  busy.value = true; searched.value = false
  if (!keepNotice) notice.value = ''
  try {
    const found = await friendApi.players(query.value.trim())
    if (id === searchId) { results.value = found; searched.value = true }
  }
  catch (error) { if (id === searchId) notice.value = error instanceof Error ? error.message : '搜索失败' }
  finally { if (id === searchId) busy.value = false }
}
async function add(player: PlatformFriend) {
  await runAction(actionKey(player), async () => {
    const epoch = accountEpoch
    try {
      const request = searchId
      const result = await friendApi.request(player.accountId)
      if (accountEpoch !== epoch) return
      if (request === searchId) notice.value = result.message
      await refresh()
      if (request === searchId) await search(true)
    }
    catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '申请发送失败' }
  })
}
async function resolve(player: PlatformFriend, accept: boolean) {
  await runAction(actionKey(player), async () => {
    const epoch = accountEpoch
    try {
      const result = await friendApi.resolve(player.accountId, accept)
      if (accountEpoch !== epoch) return
      notice.value = result.message
      await refresh()
    }
    catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '申请处理失败' }
  })
}
async function remove(player: PlatformFriend) {
  if (!window.confirm('确定删除好友「' + player.username + '」吗？')) return
  await runAction(actionKey(player), async () => {
    const epoch = accountEpoch
    try { await friendApi.remove(player.accountId); if (epoch !== accountEpoch) return; notice.value = `已删除好友 ${player.username}`; await refresh() }
    catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '删除好友失败' }
  })
}
async function blockPlayer(player: PlatformFriend) {
  if (!window.confirm(`屏蔽后双方将解除好友关系，确定屏蔽「${player.username}」吗？`)) return
  await runAction(actionKey(player), async () => {
    const epoch = accountEpoch
    try {
      const result = await friendApi.block(player.accountId)
      if (accountEpoch !== epoch) return
      notice.value = result.message
      tab.value = 'blocked'
      await refresh()
    }
    catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '屏蔽失败' }
  })
}
async function unblock(player: PlatformFriend) {
  await runAction(actionKey(player), async () => {
    const epoch = accountEpoch
    try { await friendApi.unblock(player.accountId); if (epoch !== accountEpoch) return; notice.value = `已取消屏蔽 ${player.username}`; await refresh() }
    catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '取消屏蔽失败' }
  })
}
async function invite(player: PlatformFriend) {
  const state = presenceById.value.get(player.accountId)
  if (sendingTo.value || l12State.outgoingFriendInvitation) return
  if (!state?.online || !state.canInvite) { notice.value = state?.actionReason || '该好友当前无法接受邀请'; return }
  await runAction(actionKey(player), async () => {
    const epoch = accountEpoch
    try {
      const owner = platformState.account?.id
      if (l12State.status !== 'online') await connect()
      const current = presenceById.value.get(player.accountId)
      if (epoch !== accountEpoch || owner !== platformState.account?.id || selected.value?.accountId !== player.accountId
        || !current?.online || !current.canInvite || l12State.outgoingFriendInvitation || sendingTo.value) return
      inviteFriend(player.accountId)
      if (l12State.notice) return
      sendingTo.value = player.accountId
      inviteTimer = setTimeout(clearSending, 10000)
      notice.value = `正在向 ${player.username} 发送对战邀请…` }
    catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '邀请发送失败' }
  })
}
async function spectate(player: PlatformFriend) {
  const state = presenceById.value.get(player.accountId)
  if (!state?.canSpectate || !state.roomCode) { notice.value = state?.actionReason || '当前房间不可观战'; return }
  const roomCode = state.roomCode
  await runAction(actionKey(player), async () => {
    const epoch = accountEpoch
    try {
      const owner = platformState.account?.id
      if (l12State.status !== 'online') await connect()
      const current = presenceById.value.get(player.accountId)
      if (epoch !== accountEpoch || owner !== platformState.account?.id || selected.value?.accountId !== player.accountId || !current?.canSpectate || current.roomCode !== roomCode) return
      setSpectateTarget(player.accountId); spectateRoom(roomCode); notice.value = `正在进入 ${player.username} 的对局…` }
    catch (error) { if (epoch === accountEpoch) notice.value = error instanceof Error ? error.message : '进入观战失败' }
  })
}
function externalChange() { void refresh() }
watch(() => platformState.account?.id, accountId => {
  clearSending()
  accountEpoch++
  searchId++
  query.value = ''; results.value = []; busy.value = false; searched.value = false
  rosterQuery.value = ''; selectedId.value = ''; notice.value = ''; detail.value = false; managing.value = false
  resetFriendResource(accountId); void refresh()
})
onMounted(async () => {
  smallScreen?.addEventListener('change', updateScreen)
  if (pageHead.value) {
    const measureHead = () => { headHeight.value = pageHead.value?.getBoundingClientRect().height ?? 0 }
    measureHead()
    headObserver = new ResizeObserver(measureHead)
    headObserver.observe(pageHead.value)
  }
  window.addEventListener('l12-friends-changed', externalChange)
  window.addEventListener('l12-resource-friends', externalChange)
  await refresh()
  if (l12State.status === 'offline') void connect().catch(() => undefined)
})
onBeforeUnmount(() => {
  accountEpoch++
  headObserver?.disconnect()
  clearSending()
  searchId++
  smallScreen?.removeEventListener('change', updateScreen)
  window.removeEventListener('l12-friends-changed', externalChange)
  window.removeEventListener('l12-resource-friends', externalChange)
})
</script>

<template>
  <div class="friends-page" :class="{ 'friends-list': tab === 'friends', 'friend-open': tab === 'friends' && narrow && detail && selected }" :aria-busy="actionBusy" :style="{ '--friends-head-height': headHeight + 'px' }">
    <div ref="pageHead" class="friends-page-head">
      <header><div><small class="eyebrow">FRIENDS</small><h1>好友</h1></div><span><i class="online"/>{{ onlineCount }} 位在线</span></header>
      <nav class="tabs" aria-label="好友管理">
        <button :aria-pressed="tab === 'friends'" @click="narrow && detail ? backToList() : (tab = 'friends')">好友 ({{ friends.length }})</button>
        <button :aria-pressed="tab === 'requests'" @click="tab = 'requests'">申请 <b :class="{ pending: incoming.length }">{{ incoming.length }}</b></button>
        <button :aria-pressed="tab === 'add'" @click="tab = 'add'">添加好友</button>
        <button :aria-pressed="tab === 'blocked'" @click="tab = 'blocked'">屏蔽</button>
      </nav>
    </div>
    <p v-if="notice || l12State.notice" class="notice" role="status">{{ notice || l12State.notice }}</p>
    <section v-if="tab === 'friends'" class="panel friend-center" :class="{ single: !friends.length }">
      <div v-if="!friendResource.loaded && !friends.length" class="empty" role="status"><span :class="{ 'l12-waiting': !notice }">{{ notice ? '暂时无法读取好友' : '正在读取好友…' }}</span>
        <button v-if="notice" @click="notice = ''; refresh()">重试</button>
      </div>
      <div v-else-if="!friends.length" class="empty"><b>暂无好友</b>
        <button v-if="incoming.length" class="primary" @click="tab = 'requests'">处理 {{ incoming.length }} 条好友申请</button>
        <button v-else class="primary" @click="tab = 'add'">按用户名添加好友</button>
      </div>
      <aside v-else v-show="!narrow || !detail" ref="roster" aria-label="好友列表">
        <div class="toolbar"><input v-model="rosterQuery" type="search" aria-label="查找我的好友" placeholder="查找我的好友" /></div>
        <button v-for="friend in visibleFriends" :key="friend.accountId" :class="{ active: selected?.accountId === friend.accountId && (!narrow || detail) }"
          :data-selected="selected?.accountId === friend.accountId" @click="choose(friend.accountId)">
          <span class="avatar" :class="avatarTone(friend.username)" aria-hidden="true">{{ Array.from(friend.username)[0] }}</span>
          <span class="person"><b>{{ friend.username }}</b><small><i :class="{ online: isFriendOnline(friend, presenceById), playing: activity(friend) === '对局中' }"/>{{ activity(friend) }}</small></span>
          <b v-if="unread(friend.accountId)" class="pending" aria-label="未读消息">{{ unread(friend.accountId) }}</b>
          <span v-if="presenceById.get(friend.accountId)?.canInvite && isFriendOnline(friend, presenceById)" class="hint">可邀请</span>
          <span v-else-if="presenceById.get(friend.accountId)?.canSpectate" class="hint watch">可观战</span>
        </button>
        <div v-if="!visibleFriends.length" class="empty">未找到这位好友<button @click="rosterQuery = ''">显示全部好友</button></div>
      </aside>
      <template v-if="!narrow || detail">
        <main v-if="selected">
          <div ref="summary" class="friend-summary" tabindex="-1">
            <button v-if="narrow" class="back" aria-label="返回好友列表" @click="backToList">‹</button>
            <span v-else class="avatar" :class="avatarTone(selected.username)" aria-hidden="true">{{ Array.from(selected.username)[0] }}</span>
            <div class="person"><h2>{{ selected.username }}</h2>
              <small><i :class="{ online: selectedOnline }"/>{{ activity(selected) }}</small>
            </div>
            <div class="friend-actions">
              <button v-if="sendingTo === selected.accountId || l12State.outgoingFriendInvitation?.targetAccountId === selected.accountId" disabled>等待回应</button>
              <button v-else-if="selectedOnline && selectedPresence?.canInvite && !sendingTo && !l12State.outgoingFriendInvitation" class="primary" :disabled="actionPending(actionKey(selected))" @click="invite(selected)">邀请对战</button>
              <button v-else-if="selectedOnline && selectedPresence?.canSpectate && selectedPresence.roomCode" class="primary" :disabled="actionPending(actionKey(selected))" @click="spectate(selected)">进入观战</button>
              <button class="management" aria-label="管理好友" :aria-expanded="managing" @click="managing = !managing">•••</button>
            </div>
            <div v-if="managing" class="manage-row">
              <button :disabled="actionPending(actionKey(selected))" @click="remove(selected)">删除好友</button>
              <button class="danger" :disabled="actionPending(actionKey(selected))" @click="blockPlayer(selected)">屏蔽</button>
            </div>
          </div>
          <small v-if="selectedOnline && !selectedPresence?.canInvite && !selectedPresence?.canSpectate && selectedPresence?.actionReason" class="reason">{{ selectedPresence.actionReason }}</small>
          <div class="switcher">
            <button :aria-pressed="!historyVisible" @click="historyVisible = false">{{ historyVisible ? '返回聊天' : '聊天' }}</button>
            <button :aria-pressed="historyVisible" @click="historyVisible = true">查看战绩</button>
          </div>
          <FriendHistoryPanel v-if="historyVisible" :key="selected.accountId" :account-id="selected.accountId" :friend-name="selected.username"/>
          <ChatPanel v-else follow-latest :key="selected.accountId" :peer-account-id="selected.accountId" :peer-name="selected.username"/>
        </main>
      </template>
    </section>
    <section v-else-if="tab === 'requests'" class="request-panel">
      <div class="panel">
      <small class="eyebrow">INCOMING</small><h2>收到的申请</h2>
      <article v-for="player in incoming" :key="player.accountId">
        <div class="contact"><span class="avatar" :class="avatarTone(player.username)" aria-hidden="true">{{ Array.from(player.username)[0] }}</span><b>{{ player.username }}</b></div><div class="actions">
          <button class="danger" :disabled="actionPending(actionKey(player))" @click="blockPlayer(player)">屏蔽</button>
          <button class="decline" :disabled="actionPending(actionKey(player))" @click="resolve(player, false)">拒绝</button>
          <button class="primary" :disabled="actionPending(actionKey(player))" @click="resolve(player, true)">接受</button>
        </div>
      </article>
      <p v-if="!incoming.length" class="empty">暂无待处理申请</p>
      </div>
      <div class="panel">
      <small class="eyebrow">OUTGOING</small><h2>已发送</h2>
      <article v-for="player in outgoing" :key="player.accountId"><div class="contact"><span class="avatar" :class="avatarTone(player.username)" aria-hidden="true">{{ Array.from(player.username)[0] }}</span><b>{{ player.username }}</b></div><span>等待对方处理</span></article>
      <p v-if="!outgoing.length" class="empty">暂无已发送申请</p>
      </div>
    </section>
    <section v-else-if="tab === 'add'" class="panel add-panel">
      <small class="eyebrow">ADD FRIEND</small>
      <form @submit.prevent="search()">
        <label>搜索用户名<input v-model="query" type="search" placeholder="输入完整或部分用户名"/></label>
        <button class="primary" :disabled="busy || !query.trim()">{{ busy ? '搜索中…' : '搜索玩家' }}</button>
      </form>
      <div class="search-results">
        <article v-for="player in results" :key="player.accountId">
          <div class="contact"><span class="avatar" :class="avatarTone(player.username)" aria-hidden="true">{{ Array.from(player.username)[0] }}</span><b>{{ player.username }}</b></div>
          <button v-if="player.status === 'none'" :disabled="actionPending(actionKey(player))" @click="add(player)">申请好友</button>
          <span v-else-if="player.status === 'accepted'">已是好友</span>
          <span v-else-if="player.status === 'blocked'">已屏蔽</span>
          <button v-else-if="player.direction === 'incoming'" @click="tab = 'requests'">查看收到的申请</button>
          <span v-else>申请已发送</span>
        </article>
        <p v-if="searched && !results.length" class="empty" role="status">没有找到该玩家，请核对用户名。</p>
      </div>
    </section>
    <section v-else-if="tab === 'blocked'" class="panel blocked-panel">
      <small class="eyebrow">BLOCKED</small><h2>已屏蔽玩家 · {{ blocked.length }}</h2><p>屏蔽后不再收到对方的好友申请，对方不会收到通知。取消屏蔽后可重新申请。</p>
      <article v-for="player in blocked" :key="player.accountId"><div class="contact"><span class="avatar" :class="avatarTone(player.username)" aria-hidden="true">{{ Array.from(player.username)[0] }}</span><b>{{ player.username }}</b></div>
        <button :disabled="actionPending(actionKey(player))" @click="unblock(player)">取消屏蔽</button>
      </article>
      <div v-if="!blocked.length" class="empty">暂无已屏蔽玩家</div>
    </section>
  </div>
</template>

<style scoped>
.friends-page{
  --line:1px solid #b6ccdf30;
  --edge:1px solid #deba784a;
  --surface:linear-gradient(122deg,#1a3447e8,#081522ed);
  --button:linear-gradient(125deg,#253c4ea6,#091623cf);
  --gold:linear-gradient(108deg,#c6995b,#ffe6a9 45%,#c19253);
  --gap:clamp(12px,1.35vw,22px);
  width:100%;min-height:100%;box-sizing:border-box;margin:auto;padding:24px 3vw;
  background:url('@/assets/l12/scenes/vault.svg') right top / auto max(100vh,840px) no-repeat fixed,
    radial-gradient(ellipse at 74% 32%,#263e51,transparent 70%) fixed,linear-gradient(110deg,#091421,#102537 60%,#09131f) fixed;
  color:#f7f1e6;font:500 15px/1.55 var(--l12-font-family,sans-serif)
}
.friends-page.friends-list{height:100%;display:flex;flex-direction:column}
.friends-page button,.friends-page input{
  font:inherit;font-weight:700;font-size:14px;min-height:44px;min-width:44px;padding:8px 14px;
  color:inherit;background:var(--button);border:1px solid #aabecd52;scroll-margin-block:calc(var(--friends-head-height) + 76px) 12px
}
.friends-page button:disabled{opacity:.56;cursor:not-allowed}
.friends-page button:enabled:hover{filter:brightness(1.13);background-color:#85ccd419}
.friends-page :is(button,input):focus-visible{outline:2px solid #f4d78e;outline-offset:-3px}
.friends-page .primary,.friend-center :deep(.chat-panel footer button[type=submit]){
  color:#2c210e;background:var(--gold);border:1px solid #ffebb6;box-shadow:inset 0 0 0 2px #d5ab68,inset 0 0 0 3px #614326
}
.friends-page .danger{background:none;border-color:transparent;color:#f1b0ab}
.friends-page .decline{background:#682e3755;color:#ffc2b6;border-color:#dc928566}
.friends-page-head,.friend-summary,.friend-actions,.manage-row,.switcher,article,article>div,form,.tabs{display:flex;align-items:center}
.friends-page-head{
  position:sticky;top:0;z-index:5;flex:none;justify-content:space-between;gap:10px;
  border-bottom:var(--edge);padding-bottom:13px;margin-bottom:var(--gap);
  background:linear-gradient(105deg,#102131c9,#182d40c9);backdrop-filter:blur(10px)
}
.friends-page-head header{display:contents}
h1,h2{margin:0;font-size:29px;line-height:1.4}
.eyebrow{display:block;color:#ecd09a;letter-spacing:.15em;font-size:12px;font-weight:700;line-height:1.65}
.friends-page-head header>span{order:2;color:#92ded9;font-size:13px}
i{display:inline-block;margin:0 7px 1px 0;width:7px;height:7px;border-radius:50%;background:#647882}
i.online{background:#92ded9;box-shadow:0 0 7px #7cffff99}
i.playing{background:#e2c383;box-shadow:none}
.tabs,.switcher{background:#091622aa}
.tabs button,.switcher button{padding:8px clamp(12px,1.6vw,22px);background:none;border:0;color:#c7d4df}
.friends-page button[aria-pressed=true]{background:linear-gradient(transparent,#ca9b5442);box-shadow:inset 0 -2px #ecd09a;color:#f6d9a6}
.pending{font-size:12px;color:#fff;background:#b34f48;border-radius:20px;padding:1px 6px;font-variant-numeric:tabular-nums}
.friend-center{
  display:grid;grid-template-columns:minmax(235px,32fr) minmax(0,68fr);flex:1;min-height:365px;gap:var(--gap)
}
.friend-center.single{grid-template-columns:1fr}
.friend-center :is(main,aside),.friend-center>.empty,.panel:not(.friend-center){
  min-width:0;border:var(--edge);background:var(--surface);box-shadow:0 6px 18px #06122145
}
.friend-center aside,.friend-center main{min-height:0;overflow:auto;scrollbar-width:thin;scrollbar-color:#537280 #091624}
.friend-center aside{scroll-padding-top:70px}
.friend-center .toolbar{position:sticky;top:0;padding:13px;background:#15293b;z-index:1}
.friends-page input{box-sizing:border-box;display:block;width:100%;font-weight:500;background:#05101fc9}
input::placeholder{color:#a7bccc}
.friend-center aside>button{
  display:grid;grid-template-columns:auto minmax(0,1fr) auto auto;align-items:center;gap:10px;width:100%;
  padding:10px 15px;min-height:clamp(69px,8.5vh,93px);text-align:left;font-size:15px;
  border:0;border-bottom:var(--line);background:none
}
.friend-center aside>button.active{
  background:linear-gradient(105deg,#755535d9,#192c3be3),url('@/assets/l12/scenes/dial.svg') 116% 47%/55% auto no-repeat;
  box-shadow:inset 3px 0 #e6bf85
}
.friends-page .avatar{
  display:grid;place-items:center;width:44px;height:44px;border-radius:50%;font-weight:800;font-size:19px;
  color:#fdeac2;border:1px solid #d3c29388;outline:1px solid #dcd8be38;outline-offset:-4px;
  background:radial-gradient(ellipse at top,#806343,#2b261e)
}
.friends-page .tone-1{background:radial-gradient(ellipse at top,#33616a,#0d2836);color:#b3ede5;border-color:#84dcd875}
.friends-page .tone-2{background:radial-gradient(ellipse at top,#65445e,#2d1d35);color:#fde0ef;border-color:#c593bd75}
.friends-page .tone-3{background:radial-gradient(ellipse at top,#3d566e,#1c2a42);color:#dbeaff;border-color:#9bbddd75}
.person{min-width:0;overflow-wrap:anywhere;text-align:left}
.person b,.person small{display:block}
.person small{font-size:13px;font-weight:500;margin-top:2px;color:#bdcdd8}
.hint{color:#92ded9;font-size:13px}.watch{color:#ecd09a}
.friend-center main{display:flex;flex-direction:column;background:linear-gradient(120deg,#13283ded,#091726f7)}
.friend-summary{
  gap:12px;flex-wrap:wrap;padding:15px 21px;outline:none;border-bottom:var(--edge);
  background:linear-gradient(95deg,#0b1926 1%,#0d2132bd 52%,#0c1b2cf0),url('@/assets/l12/scenes/olympus.webp') center 53%/cover
}
.friend-summary .person{flex:1}
.friends-page h2{font-size:21px}
.friend-actions{gap:8px;margin-left:auto}
.friend-actions .management,.friend-summary .back{padding:6px 10px;letter-spacing:2px}
.friend-summary .back{font-size:26px;line-height:1}
.manage-row{flex-basis:100%;justify-content:flex-end;background:#0a161d}
.switcher{border-bottom:var(--line);flex-wrap:wrap;flex:none}
.reason{color:#b8cbd3;line-height:1.6;margin:6px 14px}
.friend-center :deep(.chat-panel){min-height:200px;padding:8px 20px 17px;gap:7px}
.friend-center :deep(.chat-panel header b){display:none}
.friend-center :deep(.chat-panel header span){color:#ecd09a;font-size:15px;font-weight:700}
.friend-center :deep(.chat-panel header button){border:0;background:none;color:#92ded9}
.friend-center :deep(.chat-panel .chat-messages){
  border:0;min-height:70px;max-height:none;background:none;padding:0 4px 8px 0;scrollbar-width:thin
}
.friend-center :deep(.chat-messages>button){display:block;margin:auto;color:#bdcdd8;background:transparent;border:0}
.friend-center :deep(.chat-messages article){margin:10px 0;padding:0;border:none;background:none}
.friend-center :deep(.chat-messages article.own){margin-left:auto;text-align:right}
.friend-center :deep(.chat-messages article small){font-size:12px;color:#bdcdd8}
.friend-center :deep(.chat-messages article p){
  padding:8px 13px;background:#243c50c9;border:1px solid #99bed540;border-radius:0 7px 7px 7px;text-align:left
}
.friend-center :deep(.chat-messages article.own p){background:#17484e;color:#caf5ef;border-color:#91e9e459;border-radius:7px 0 7px 7px}
.friend-center :deep(.chat-empty){text-align:center;color:#b5c9d4}
.friend-center :deep(.chat-panel form){display:flex;align-items:flex-end;gap:10px;padding-top:10px;border-top:var(--edge);flex-wrap:wrap}
.friend-center :deep(.chat-input-label){min-width:135px;flex:1;font-size:0}
.friend-center :deep(.chat-panel textarea){background:#05101fc9;border:1px solid #aabecd52;min-height:52px;height:52px;resize:vertical}
.friend-center :deep(.chat-panel footer){margin:0}
.friend-center :deep(.chat-panel footer button){min-width:85px;min-height:52px}
.friend-center :deep(.friend-history){min-height:185px;overflow:auto;scrollbar-width:thin;padding:16px 20px}
.empty{display:grid;place-content:center;justify-items:center;gap:14px;min-height:94px;margin:0;color:#bdcdd8}
.empty button:not(.primary),.search-results button,.blocked-panel button{background:#23576155;border-color:#89dcda70;color:#aeeae5}
.panel:not(.friend-center){
  padding:22px;position:relative;isolation:isolate
}
.panel:not(.friend-center)::before{
  content:'';position:absolute;z-index:-1;inset:0;background:url('@/assets/l12/scenes/dial.svg') 118% 18%/62% auto no-repeat;opacity:.08;pointer-events:none
}
.request-panel{display:grid;grid-template-columns:minmax(0,1.1fr) minmax(0,1fr);gap:var(--gap)}
.panel:not(.friend-center) h2{padding:0 0 14px;border-bottom:var(--edge)}
.add-panel,.blocked-panel{max-width:880px;margin:4vh auto}
article{gap:9px;flex-wrap:wrap;justify-content:space-between;padding:14px 0;border-bottom:var(--line);overflow-wrap:anywhere}
article .contact{gap:10px;min-width:0}
.contact>.avatar{flex:none}
article .actions{margin-left:auto;gap:5px;flex-wrap:wrap}
article>span,.blocked-panel p{font-size:14px;color:#bdcdd8}
form{align-items:flex-end;gap:10px;margin-bottom:9px}
form label{font-size:21px;font-weight:700;flex:1;min-width:0}
form input{margin-top:14px}
.notice{margin:0 0 10px;padding:9px 14px;color:#e8cf90;background:#372b1c66;font-size:14px}
@media(max-width:1040px){
  .friends-page{padding:12px 2vw}
  .friends-page-head{margin-bottom:10px;padding-bottom:8px}
  .friends-page h1{font-size:24px}
  .friends-page h2,form label{font-size:18px}
  .friends-page button,.tabs button{padding-inline:11px;font-size:13px}
  .friend-center aside>button{gap:7px;padding-inline:10px}
  .friend-summary{padding:8px 12px}
  .friend-center :deep(.chat-panel){padding:6px 13px 10px}
  .friends-page .panel:not(.friend-center){padding:15px}
  .request-panel article button{padding-inline:8px}
}
@media(max-width:700px){
  .friends-page{padding:13px 12px}
  .friends-page.friends-list:not(.friend-open){height:auto}
  .friends-page-head{flex-wrap:wrap;gap:9px}
  .friends-page-head .tabs{margin:0;display:grid;width:100%;order:3;grid-template-columns:repeat(4,minmax(0,1fr))}
  .friends-page-head .tabs button{padding:7px 1px;min-height:44px;font-size:13px}
  .friends-page.friend-open{padding:0}
  .friends-page.friend-open .friends-page-head{margin:0;padding:0}
  .friends-page.friend-open .friends-page-head header{display:none}
  .friends-page .friend-center{display:block;min-height:0}
  .friends-page .friend-center aside{max-height:none;overflow:visible}
  .friend-center .toolbar{top:var(--friends-head-height)}
  .friends-page .friend-center aside>button{min-height:70px;padding-inline:12px}
  .friends-page .friend-center main{height:100%;padding:0;border:0}
  .friends-page.friend-open .friend-center{min-height:265px}
  .friend-summary{gap:7px;padding:10px}
  .friends-page .friend-summary .person h2{font-size:16px;margin:0}
  .friend-summary button{min-height:44px;padding-inline:9px}
  .friend-actions{gap:6px}
  .switcher button{flex:1}
  .friend-center :deep(.friend-history){padding:10px 14px}
  .request-panel{grid-template-columns:1fr}
  .add-panel,.blocked-panel{margin-top:0}
  .friends-page .request-panel article{padding:13px 0}
  .friends-page :is(.add-panel,.request-panel,.blocked-panel) :is(button,input){min-height:44px}
  .friends-page .actions button{padding-inline:7px}
}
@media(max-height:520px){
  .friends-page{padding-block:5px}
  .friends-page-head{padding-bottom:5px;margin-bottom:6px}
  .friends-page-head h1{font-size:21px}
  .friend-center{min-height:255px}
  .friend-summary{padding-block:5px}
  .friend-center :deep(.chat-panel){min-height:145px;gap:3px;padding-block:3px 7px}
  .friend-center :deep(.chat-messages article){display:flex;align-items:center;gap:9px;margin-block:6px}
  .friend-center :deep(.chat-messages article.own){flex-direction:row-reverse}
  .friend-center :deep(.chat-messages article p){padding:4px 8px;margin:0}
  .friend-center :deep(.chat-panel form){padding-top:5px}
  .friend-center :deep(.chat-panel textarea),.friend-center :deep(.chat-panel footer button){height:44px;min-height:44px}
  .friend-center :deep(.friend-history){padding:9px 12px;min-height:145px}
  .friends-page .add-panel{margin-top:8px}
  .friends-page .search-results article{padding:5px 0}
}

.friend-center :deep(.history-ranges){gap:0;background:#091622aa;float:right;margin:0 0 10px 8px}
.friend-center :deep(.history-ranges button){background:none;border:0;color:#d6e0e8;font-size:14px;font-weight:700;min-height:42px;padding:7px 14px}
.friend-center :deep(.history-ranges button[aria-pressed=true]){background:linear-gradient(transparent,#ca9b5442);box-shadow:inset 0 -2px #ecd09a;color:#f6d9a6}
.friend-center :deep(.friend-history h3){margin:10px 0 15px;color:#ecd09a;overflow-wrap:anywhere}
.friend-center :deep(.history-totals){clear:both;gap:0;border-block:var(--edge);background:#06142278}
.friend-center :deep(.history-totals article){border:0;background:none;padding:12px 15px;display:block}
.friend-center :deep(.history-totals article+article){border-left:var(--line)}
.friend-center :deep(.history-totals strong){color:#bdcdd8;font-size:13px;margin-left:8px}
.friend-center :deep(.history-totals span){display:block;color:#f9dca7;font-size:18px;font-weight:700;margin:3px 0}
.friend-center :deep(.history-matches){gap:0;margin:0}
.friend-center :deep(.history-matches li){display:grid;grid-template-columns:60px minmax(0,1fr) auto;align-items:center;gap:10px;padding:10px 2px;border-color:#b6ccdf30}
.friend-center :deep(.history-matches li>div){display:contents}
.friend-center :deep(.history-matches li small){grid-column:2;grid-row:2}
.friend-center :deep(.history-matches li>strong){grid-column:2;grid-row:1;font-size:14px}
.friend-center :deep(.history-matches li b){grid-column:1;grid-row:1/3}
.friend-center :deep(.history-matches li>span){grid-row:1/3;font-size:14px}
@media(max-width:1050px){
  .friend-center :deep(.history-ranges){float:none;margin:0}
  .friend-center :deep(.history-ranges button){flex:1;padding-inline:4px}
  .friend-center :deep(.history-matches li){grid-template-columns:42px 1fr;gap:4px}
  .friend-center :deep(.history-matches li>span){grid-column:2;grid-row:3}
  .friend-center :deep(.history-totals article){padding:8px}
  .friend-center :deep(.history-totals span){font-size:16px}
}

</style>
