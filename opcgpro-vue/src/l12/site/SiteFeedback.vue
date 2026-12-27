<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { l12State } from '../net'
import { authState, platformState } from '../platform'
import UiNotice from './UiNotice.vue'
import { notificationTarget } from './siteNotifications'

const route = useRoute()
const router = useRouter()
const updated = ref(false)
const version = import.meta.env.VITE_APP_VERSION
const releaseHash = /^[a-f0-9]{7,64}$/i
let dismissed = false
let channel: BroadcastChannel | undefined
// A newly opened tab can advertise a different deployed client. No polling,
// persistent identifier, game payload or automatic refresh of the current tab.
onMounted(() => {
  if (!import.meta.env.PROD || !version || !releaseHash.test(version) || !('BroadcastChannel' in window)) return
  try {
    channel = new BroadcastChannel('l12:client:' + import.meta.env.BASE_URL)
    channel.onmessage = event => {
      const other = event.data
      if (dismissed || typeof other !== 'string' || !releaseHash.test(other)) return
      // A commit hash identifies a build, but carries no ordering information.
      if (!other.startsWith(version) && !version.startsWith(other)) updated.value = true
    }
    if (performance.now() < 30_000) channel.postMessage(version)
  } catch { /* Cross-tab messaging may be disabled by the browser. */ }
})
onBeforeUnmount(() => channel?.close())

const state = computed(() => {
  if (route.meta.immersive || route.path.startsWith('/admin') || l12State.matchFound || l12State.pendingAction) return
  if (authState.sessionExpired && !platformState.token && route.name !== 'me') return 'expired'
  if (platformState.token && l12State.connectionIssue === 'websocket' && l12State.status === 'offline') return 'offline'
  if (platformState.token && l12State.status === 'connecting' && l12State.retryCount > 0) return 'retry'
  if (updated.value && ['home', 'news', 'news-detail', 'decks'].includes(String(route.name))
    && !l12State.room && !l12State.matchmaking?.queued && !l12State.matchRequest) return 'updated'
})
const messages = {
  expired: { tone: 'warning', title: '登录已失效', hint: '请重新登录以继续。', action: '重新登录' },
  offline: { tone: 'error', title: '对战连接中断', hint: '请检查网络连接。', action: '' },
  retry: { tone: 'info', title: '正在重新连接…', hint: '连接恢复后将同步对局状态。', action: '' },
  updated: { tone: 'info', title: '标签页版本不同', hint: '请先保存修改，再刷新页面。', action: '刷新页面' },
} as const
const message = computed(() => state.value && messages[state.value])
function dismiss() {
  dismissed = true
  updated.value = false
}
function act() {
  if (state.value === 'expired') void router.push('/me')
  if (state.value === 'updated') window.location.reload()
}
</script>

<template>
  <Teleport :to="notificationTarget()">
    <aside v-if="message" class="site-feedback" :data-state="state">
      <UiNotice :kind="message.tone" :busy="state === 'retry'">
        <b>{{ message.title }}</b><p>{{ message.hint }}</p>
        <template v-if="message.action" #action>
          <button type="button" @click="act">{{ message.action }}</button>
          <button v-if="state === 'updated'" class="dismiss" type="button" aria-label="关闭版本提示" @click="dismiss">×</button>
        </template>
      </UiNotice>
    </aside>
  </Teleport>
</template>
