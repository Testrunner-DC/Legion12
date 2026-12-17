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
  <div class="friends-page" :aria-busy="actionBusy" :style="{ '--friends-head-height': headHeight + 'px' }">
    <div ref="pageHead" class="friends-page-head">
      <header><h1>好友</h1><span><i class="online"/>{{ onlineCount }} 位在线</span></header>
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
          <span class="avatar" aria-hidden="true">{{ Array.from(friend.username)[0] }}</span>
          <span class="person"><b>{{ friend.username }}</b><small><i :class="{ online: isFriendOnline(friend, presenceById), playing: activity(friend) === '对局中' }"/>{{ activity(friend) }}</small></span>
          <b v-if="unread(friend.accountId)" class="pending" aria-label="未读消息">{{ unread(friend.accountId) }}</b>
          <span v-else-if="presenceById.get(friend.accountId)?.canInvite && isFriendOnline(friend, presenceById)" class="hint">可邀请</span>
          <span v-else-if="presenceById.get(friend.accountId)?.canSpectate" class="hint watch">可观战</span>
        </button>
        <div v-if="!visibleFriends.length" class="empty">未找到这位好友<button @click="rosterQuery = ''">显示全部好友</button></div>
      </aside>
      <template v-if="!narrow || detail">
        <main v-if="selected">
          <div ref="summary" class="friend-summary" tabindex="-1">
            <button v-if="narrow" class="back" aria-label="返回好友列表" @click="backToList">‹</button>
            <span v-else class="avatar" aria-hidden="true">{{ Array.from(selected.username)[0] }}</span>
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
    <section v-else-if="tab === 'requests'" class="panel request-panel">
      <h2>收到的申请</h2>
      <article v-for="player in incoming" :key="player.accountId">
        <b>{{ player.username }}</b><div>
          <button class="danger" :disabled="actionPending(actionKey(player))" @click="blockPlayer(player)">屏蔽</button>
          <button :disabled="actionPending(actionKey(player))" @click="resolve(player, false)">拒绝</button>
          <button class="primary" :disabled="actionPending(actionKey(player))" @click="resolve(player, true)">接受</button>
        </div>
      </article>
      <p v-if="!incoming.length" class="empty">暂无待处理申请</p>
      <h2>已发送</h2>
      <article v-for="player in outgoing" :key="player.accountId"><b>{{ player.username }}</b><span>等待对方处理</span></article>
      <p v-if="!outgoing.length" class="empty">暂无已发送申请</p>
    </section>
    <section v-else-if="tab === 'add'" class="panel add-panel">
      <form @submit.prevent="search()">
        <label>搜索用户名<input v-model="query" type="search" placeholder="输入完整或部分用户名"/></label>
        <button class="primary" :disabled="busy || !query.trim()">{{ busy ? '搜索中…' : '搜索玩家' }}</button>
      </form>
      <div class="search-results">
        <article v-for="player in results" :key="player.accountId">
          <b>{{ player.username }}</b>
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
      <h2>已屏蔽玩家 · {{ blocked.length }}</h2><p>屏蔽后不再收到对方的好友申请，对方不会收到通知。取消屏蔽后可重新申请。</p>
      <article v-for="player in blocked" :key="player.accountId"><b>{{ player.username }}</b>
        <button :disabled="actionPending(actionKey(player))" @click="unblock(player)">取消屏蔽</button>
      </article>
      <div v-if="!blocked.length" class="empty">暂无已屏蔽玩家</div>
    </section>
  </div>
</template>

<style scoped>
.friends-page{width:min(1060px,100%);min-height:100%;margin:auto;padding:24px 22px 40px;color:#e8eeed;font-family:var(--l12-font-family,sans-serif)}
.friends-page button,.friends-page input{font:inherit;font-weight:700;font-size:14px;border:0;min-height:42px;padding:8px 14px;color:#c5d6dc;background:transparent;scroll-margin-block:calc(var(--friends-head-height) + 76px) 12px}
.friends-page button:disabled{opacity:.58;cursor:not-allowed}
.friends-page button:enabled:hover{color:#fff;background-color:#85ccd419}
.friends-page :is(button,input):focus-visible{outline:2px solid #f4d78e;outline-offset:-2px}
.friends-page-head{display:flex;align-items:center;justify-content:space-between;gap:20px;position:sticky;top:0;z-index:5;background:#0a141bf7;border-bottom:1px solid #91d9df30}
.friends-page-head header,.tabs,.friend-summary,.friend-actions,.manage-row,.switcher,article,article>div,form{display:flex;align-items:center}
.friends-page-head header{gap:16px;padding:10px 14px}
h1,h2{margin:0;font-size:26px}
header span,.hint,.switcher small,article span,.blocked-panel p,.empty{font-size:13px;color:#a6bcc5}
i{display:inline-block;margin:0 7px 1px 0;width:7px;height:7px;border-radius:50%;background:#647882}
i.online{background:#72d9ae;box-shadow:0 0 7px #47c59566}
i.playing{background:#e2c383;box-shadow:none}
.tabs{align-self:stretch}
.tabs button,.switcher button{min-height:44px;height:100%;padding-inline:22px}
.friends-page button[aria-pressed=true],.friend-center aside>button.active{background:linear-gradient(0deg,#51bfc61f,transparent);box-shadow:inset 0 -2px #66d1d6;color:white}
.pending{font-size:13px;color:#f4cd7b;font-variant-numeric:tabular-nums}
.panel{background:linear-gradient(135deg,#162831ed,#0d171fee 65%);padding:18px 24px}
.friend-center{display:grid;grid-template-columns:minmax(248px,30%) minmax(0,1fr);padding:0;min-height:405px}
.friend-center.single{grid-template-columns:1fr}
.friend-center aside{background:#0712176b;min-width:0;border-right:1px solid #aac0ca20;overflow-y:auto;max-height:clamp(415px,calc(100dvh - 154px),766px);scrollbar-width:thin;scroll-padding-top:64px}
.friend-center .toolbar{position:sticky;top:0;padding:10px 14px;background:#101e26;z-index:1}
.friends-page input{box-sizing:border-box;display:block;width:100%;font-weight:400;border-bottom:1px solid #90c7cf57;background:#071117a8}
input::placeholder{color:#8ea4ae}
.friend-center aside>button{display:grid;grid-template-columns:38px minmax(0,1fr) auto;align-items:center;gap:11px;width:100%;padding:11px 15px;text-align:left}
.friend-center aside>button.active{background:linear-gradient(90deg,#2d667675,transparent);box-shadow:inset 3px 0 #68d2d7}
.avatar{display:grid;place-items:center;width:38px;height:38px;border-radius:50%;background:linear-gradient(140deg,#254554,#14232b);box-shadow:inset 0 0 0 1px #9dc9cf40;color:#e0e8e8;font-weight:800}
.active .avatar,.friend-summary .avatar{color:#f4d896;box-shadow:inset 0 0 0 1px #dbbd7aa6}
.person{min-width:0;overflow-wrap:anywhere;text-align:left}
.person b,.person small{display:block}
.person small{font-size:12px;font-weight:400;margin-top:4px;color:#aec1ca}
.hint{color:#85d3d2;font-size:12px}.watch{color:#dac390}
.friend-center main{display:flex;flex-direction:column;min-width:0;padding:0 22px 18px}
.friend-summary{position:sticky;top:var(--friends-head-height);z-index:3;gap:12px;flex-wrap:wrap;padding:14px 0;background:#13232c;outline:none}
.friend-summary .person{flex:1}
.friends-page h2{font-size:18px}
.friend-actions{gap:6px;margin-left:auto}
.friend-actions .management,.friend-summary .back{min-width:40px;padding:6px}
.friend-summary .back{font-size:29px;line-height:1}
.manage-row{flex-basis:100%;justify-content:flex-end;background:#0a161d}
.friends-page .danger{color:#e5a9ae}
.friends-page .primary{background:linear-gradient(#f1d492,#ddb86e);box-shadow:inset 0 1px #fff2c7,inset 0 -2px #a48245;color:#251e11}
.friends-page .primary:hover:enabled{filter:brightness(1.08);color:#161109}
.switcher{border-bottom:1px solid #a6bdc625;margin-bottom:8px;flex-wrap:wrap}
.switcher small{margin-left:auto}
.friend-center :deep(.chat-panel header :is(b,span)){display:none}
.friend-center :deep(.chat-panel header){justify-content:flex-end}
.friend-center :deep(.chat-panel header button){border:0;background:transparent;color:#8ed1d5}
.friend-center :deep(.chat-messages){border:0;min-height:100px;max-height:clamp(100px,calc(100dvh - 462px),390px);background:#09161d99;padding:12px}
.friend-center :deep(.chat-empty){text-align:center;color:#92a9b2}
.friend-center :deep(.chat-panel textarea){border:0;border-bottom:1px solid #87bfc55e;min-height:52px}
.friend-center :deep(.chat-panel footer button){min-width:80px;min-height:40px}
.empty{display:grid;place-content:center;justify-items:center;gap:14px;min-height:94px;margin:0}
.empty button,.search-results button,.blocked-panel button{color:#89d8dc}
.panel:not(.friend-center) h2{padding:14px 0;border-bottom:1px solid #91b7c330;color:#ebd39d;font-size:16px}
article{gap:10px;flex-wrap:wrap;justify-content:space-between;padding:10px 0;border-bottom:1px solid #a4bdc715;overflow-wrap:anywhere}
article>div{margin-left:auto;gap:4px}
form{align-items:end;gap:10px}
form label{font-size:14px;flex:1;min-width:0}
form input{margin-top:8px}
.notice{margin:0;padding:9px 14px;color:#e8cf90;background:#372b1c66;font-size:14px}
@media(max-width:840px){
 .friends-page-head{gap:4px}.tabs button{padding-inline:12px}.friend-center main{padding-inline:12px}
}
@media(max-width:700px){
 .friends-page{padding:10px}.friends-page-head{display:block}
 .friends-page-head header{padding:6px 10px;justify-content:space-between}
 .friends-page-head .tabs{margin:0;display:grid;grid-template-columns:repeat(4,minmax(0,1fr))}
 .friends-page-head .tabs button{padding:6px 1px;min-height:44px;font-size:13px}
 .friend-center{display:block;min-height:0}
 .friends-page .friend-center aside{max-height:none;border-right:0;overflow:visible}
 .friend-center .toolbar,.friend-summary{top:var(--friends-head-height)}
 .friend-center aside>button{min-height:60px}
 .friends-page .friend-center main{padding:0 10px 14px}
 .friend-summary{gap:6px;padding:7px 0}
 .friends-page .friend-summary .person h2{font-size:16px;margin:0}
 .friend-summary button{min-height:44px;padding-inline:9px}
 .friend-actions{gap:1px}
 .panel:not(.friend-center){padding:12px}
 .friend-center :deep(.chat-panel){min-height:min(430px,52dvh)}
 .friend-center :deep(.chat-messages){max-height:40dvh}
}
@media(max-height:480px){
 .friends-page{padding-block:0 24px}
 .friends-page-head header{position:absolute;clip-path:inset(100%);padding:0}
 .friends-page-head .tabs{width:100%;display:grid;grid-template-columns:repeat(4,1fr);margin:0}
 .friend-summary{padding-block:4px}
 .friend-center :deep(.chat-panel){min-height:180px}
 .friend-center :deep(.chat-messages){max-height:112px}
}
.switcher{padding-right:65px}
.friend-center :deep(.chat-panel header){align-self:flex-end;margin-top:-51px;min-height:43px}
.friend-center :deep(.chat-panel header button){min-height:42px;background:transparent}
.reason{color:#b8cbd3;line-height:1.6;margin-block:5px}
.friend-center :deep(.chat-messages article){border:0;background:#1c303c;border-left:2px solid #80a0ac5c}
.friend-center :deep(.chat-messages article.own){background:#163438;border-left:0;border-right:2px solid #65c9c9a8}
.friend-center :deep(.chat-panel textarea){background:#081219;border:0;border-bottom:1px solid #608691}
.friends-page .friend-center aside>button>.avatar{border-radius:50%}
.friends-page .friend-center aside>button{font-size:15px}
.friends-page .friend-center .friend-summary button,.friends-page .request-panel article button,.friends-page .manage-row button,.friends-page .blocked-panel article button,.friends-page .add-panel button{min-width:44px;min-height:44px}
.friends-page .danger{background:none}
@media(max-height:480px){
 .friend-center :deep(.chat-panel){gap:4px;min-height:140px}
 .friend-center :deep(.chat-messages){flex:none;min-height:66px;max-height:clamp(66px,calc(100dvh - 295px),125px)}
 .friend-center :deep(.chat-panel form){display:flex;gap:8px;align-items:flex-end}
 .friend-center :deep(.chat-input-label){min-width:0;flex:1}
 .friend-center :deep(.chat-panel textarea){height:44px;min-height:44px}
 .friend-center :deep(.chat-panel footer){max-width:36%;margin:0}
 .friend-center :deep(.chat-panel footer button){min-width:60px;min-height:44px}
}
</style>
