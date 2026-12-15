<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { l12State } from '../net'
import { friendApi, platformState } from '../platform'
import { friendResource, refreshFriendResource, resetFriendResource } from '../friendResource'
import { landscapeTeleportTarget } from '../mobileViewport'
import { usesSiteUiStates } from './siteUiStateScope'

const route = useRoute()
const requests = computed(() => friendResource.requests.filter(item => item.direction === 'incoming')
  .sort((a, b) => a.createdAt.localeCompare(b.createdAt)))
const current = computed(() => requests.value[0])
const showRequest = computed(() => route.name !== 'friends' && !l12State.friendInvitation && !l12State.outgoingFriendInvitation)
const minimized = ref(true)
const deferred = ref(false)
watch(() => requests.value.map(request => request.accountId).join('|'), () => { deferred.value = false })
watch(() => route.name, () => { minimized.value = true })
const busy = ref(false)
const notice = ref('')
let generation = 0
async function refresh() {
  const accountId = platformState.account?.id
  if (!accountId || busy.value) return
  const expected = generation
  try {
    await refreshFriendResource()
    if (expected !== generation || accountId !== platformState.account?.id) return
  } catch { /* Retry preserves the pending dialog without inventing a rejection. */ }
}
async function resolve(action: 'accept' | 'reject' | 'block') {
  const request = current.value
  if (!request || busy.value) return
  const accountId = platformState.account?.id
  const expected = ++generation
  busy.value = true
  notice.value = ''
  try {
    if (action === 'block') await friendApi.block(request.accountId)
    else await friendApi.resolve(request.accountId, action === 'accept')
    if (expected !== generation || accountId !== platformState.account?.id) return
    friendResource.requests = friendResource.requests.filter(item => item.accountId !== request.accountId)
    window.dispatchEvent(new Event('l12-friends-changed'))
  } catch (error) { if (expected === generation) notice.value = error instanceof Error ? error.message : '处理失败，请重试' }
  finally { busy.value = false; void refresh() }
}
watch(() => platformState.account?.id, accountId => { generation++; minimized.value = true; deferred.value = false; resetFriendResource(accountId); notice.value = ''; void refresh() })
function changed() { void refresh() }
onMounted(() => {
  void refresh()
  window.addEventListener('l12-resource-friends', changed)
  window.addEventListener('l12-friends-changed', changed)
})
onBeforeUnmount(() => {
  generation++
  window.removeEventListener('l12-resource-friends', changed)
  window.removeEventListener('l12-friends-changed', changed)
})
</script>
<template>
  <Teleport :to="landscapeTeleportTarget()"><div v-if="current && minimized && !deferred && showRequest" class="request-peek">
      <button type="button" @click="minimized = false">好友申请 · {{ requests.length }}　展开</button>
      <button type="button" aria-label="稍后在好友页处理" title="稍后在好友页处理" @click="deferred = true">×</button>
    </div>
    <section v-else-if="current && !minimized && showRequest" class="friend-request-dialog" :class="{ 'ui-state-scope': usesSiteUiStates(route.meta) }" role="dialog" aria-modal="false" aria-labelledby="friend-request-title" aria-live="polite">
    <h2 id="friend-request-title">好友申请 <small v-if="requests.length > 1">{{ requests.length }}条待处理</small><button class="fold" aria-label="收起好友申请" @click="minimized = true">收起</button></h2>
    <p><b>{{ current.username }}</b> 希望添加你为好友。</p>
    <p v-if="notice" role="alert">{{ notice }}</p>
    <div><button :disabled="busy" @click="resolve('block')">屏蔽</button><button :disabled="busy" @click="resolve('reject')">拒绝</button><button class="accept" :disabled="busy" @click="resolve('accept')">通过</button></div>
  </section></Teleport>
</template>
<style scoped>
.friend-request-dialog{position:fixed;z-index:4600;right:24px;bottom:24px;width:min(400px,calc(100vw - 48px));padding:20px;border:1px solid #d2b45f;background:#101a22;box-shadow:0 12px 48px #000a;color:#eef1ed;font-size:14px;overflow-wrap:anywhere}.friend-request-dialog h2{display:flex;justify-content:space-between;gap:12px;margin:0;font-size:18px}.friend-request-dialog small{font-size:14px;color:#b3c0c5}.friend-request-dialog p{line-height:1.65}.friend-request-dialog>div{display:flex;gap:8px}.friend-request-dialog button{flex:1;min-height:42px;border:1px solid #586872;background:#18232c;color:#fff;font-size:14px}.friend-request-dialog .accept{background:#08694e;border-color:#40ac89}.friend-request-dialog button:disabled{opacity:.5}
.request-peek{position:fixed;z-index:4600;bottom:calc(14px + env(safe-area-inset-bottom));right:16px;display:flex;align-items:center;min-height:44px;color:#e9cc8d;background:#14232bf7;border:0;border-left:2px solid #e5c281;box-shadow:0 6px 16px #0005;font:700 14px var(--l12-font-family,sans-serif)}
.friend-request-dialog{padding:12px 16px 16px;border:0;border-top:2px solid #cfb278;background:#10202a;max-height:80dvh;overflow:auto}
.friend-request-dialog h2{align-items:center;flex-wrap:wrap}
.friend-request-dialog button.fold{flex:none;color:#afc5cd;background:transparent;border:0}
.friend-request-dialog .accept{color:#1b1c18;background:#e5c486;border:0}
.request-peek button{background:transparent;color:inherit;min-height:44px;min-width:44px;padding:6px 12px;border:0;font:inherit}
.request-peek button:last-child{font-size:20px;border-left:1px solid #b4bfc333}
.request-peek button:hover{background:#ffffff10}
</style>
