<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { l12State } from '../net'
import { platformState } from '../platform'
import { integrityApi, integrityLabel, type IntegrityNotification } from '../rankedIntegrity'
import RankedAppealForm from './RankedAppealForm.vue'
import { notificationTarget } from './siteNotifications'
import { usesSiteUiStates } from './siteUiStateScope'
const route = useRoute()
const items = ref<IntegrityNotification[]>([])
const current = computed(() => items.value[0])
const busy = ref(false); const error = ref(''); const appealing = ref(false)
let generation = 0
let reading: { socket: WebSocket | null; baseline: string; dirty: boolean } | null = null
let resumePending = false

async function refresh() {
  const account = platformState.account?.id
  if (!account || !platformState.token || platformState.account?.mustChangePassword || platformState.account?.mustChangeUsername || busy.value) return
  if (document.hidden) { resumePending = true; return }
  resumePending = false
  if (reading) { reading.dirty = true; return }
  // Only an in-flight initial read can cover a first, unchanged socket baseline.
  // Never reuse a finished response or carry a read over a reconnect.
  const socket = l12State.status === 'connecting' && !l12State.connectionGeneration && !l12State.resourceEpoch
    ? l12State.socket : null
  const read = { socket, baseline: '', dirty: false }
  reading = read
  let empty = false
  try {
    const page = await integrityApi.notifications(undefined, true)
    if (reading === read && Array.isArray(page.items)) {
      items.value = page.items
      empty = !page.items.length
    }
  } catch { /* Preserve unacknowledged notice on transient failures. */ }
  finally {
    if (reading === read) {
      reading = null
      // Acknowledgements do not advance the revision. Reconcile nonempty
      // replies, failures, later invalidations and any change in ownership.
      if (read.dirty || (read.baseline && (!empty || read.socket !== l12State.socket
        || read.socket?.readyState !== WebSocket.OPEN || l12State.accountId !== account
        || l12State.resourceEpoch !== read.baseline || l12State.resourceRevisions.rankedIntegrity !== 0))) void refresh()
    }
  }
}
async function acknowledge() {
  const item = current.value; const account = platformState.account?.id; const version = generation
  if (!item || busy.value) return
  reading = null
  busy.value = true; error.value = ''
  try {
    await integrityApi.acknowledge(item.id)
    if (version !== generation || account !== platformState.account?.id) return
    items.value = items.value.filter(row => row.id !== item.id); appealing.value = false
    window.dispatchEvent(new Event('l12-integrity-changed'))
  } catch (cause) { if (version === generation) error.value = cause instanceof Error ? cause.message : '确认失败，请重试' }
  finally { if (version === generation) { busy.value = false; void refresh() } }
}
function retire() {
  generation++
  reading = null
  resumePending = false
  items.value = []
  busy.value = false
  error.value = ''
  appealing.value = false
}
watch([() => platformState.account?.id, () => platformState.token,
  () => platformState.account?.mustChangePassword, () => platformState.account?.mustChangeUsername], () => {
  retire()
  const owner = generation
  // Account and token are assigned separately in the same synchronous login.
  void nextTick(() => { if (generation === owner) void refresh() })
}, { flush: 'sync' })
watch(() => current.value?.id, () => { appealing.value = false })
function changed(event: Event) {
  const baseline = (event as CustomEvent).detail?.integrityBaselineEpoch
  if (reading?.socket && reading.socket === l12State.socket && !reading.baseline
    && baseline && baseline === l12State.resourceEpoch && l12State.accountId === platformState.account?.id) {
    reading.baseline = baseline
    return
  }
  void refresh()
}
function visibility() { if (resumePending && !document.hidden) void refresh() }
onMounted(() => {
  void refresh()
  window.addEventListener('l12-resource-rankedIntegrity', changed)
  window.addEventListener('l12-integrity-changed', changed)
  document.addEventListener('visibilitychange', visibility)
})
onBeforeUnmount(() => {
  retire()
  window.removeEventListener('l12-resource-rankedIntegrity', changed)
  window.removeEventListener('l12-integrity-changed', changed)
  document.removeEventListener('visibilitychange', visibility)
})
</script>
<template>
  <Teleport :to="notificationTarget()"><section v-if="current" class="integrity-notice" :class="{ 'ui-state-scope': usesSiteUiStates(route.meta) }" role="dialog" aria-modal="false" aria-labelledby="integrity-notice-title" data-ui-contract="ranked-integrity-result-notice">
    <h2 id="integrity-notice-title">排位处理结果 <small v-if="items.length > 1">另有 {{ items.length - 1 }} 条</small></h2>
    <strong>{{ integrityLabel(current.outcome) }}</strong><time>{{ new Date(current.decidedAt).toLocaleString() }}</time>
    <p>{{ current.reason }}</p>
    <p v-if="current.scoreDelta">本次七曜值调整：{{ current.scoreDelta > 0 ? '+' : '' }}{{ current.scoreDelta }}</p>
    <p v-if="current.restrictionUntil">排位限制截至：{{ new Date(current.restrictionUntil).toLocaleString() }}</p>
    <p>{{ current.appealGuidance }}</p>
    <p v-if="error" role="alert">{{ error }}</p>
    <RankedAppealForm v-if="appealing" :key="current.decisionId" :decision-id="current.decisionId"/>
    <footer><button v-if="current.decisionId" :disabled="busy" @click="appealing = !appealing">{{ appealing ? '收起申诉' : '我要申诉' }}</button><router-link to="/me">判罚历史</router-link><button :disabled="busy" @click="acknowledge">{{ busy ? '确认中…' : '我知道了' }}</button></footer>
  </section></Teleport>
</template>
<style scoped>
.integrity-notice{position:fixed;z-index:4700;right:20px;bottom:20px;box-sizing:border-box;width:min(460px,calc(100vw - 40px));max-height:calc(100dvh - 40px);overflow:auto;padding:22px;border:1px solid #c9a45c;background:#111b25;color:#e9eee9;box-shadow:0 14px 48px #000b;font-family:var(--l12-font-family,'Microsoft YaHei',sans-serif);font-size:14px;line-height:1.65;overflow-wrap:anywhere}.integrity-notice h2{display:flex;gap:12px;justify-content:space-between;margin:0 0 14px;font-size:20px}.integrity-notice small{font-size:13px;color:#a8b7c0}.integrity-notice strong{color:#eed083;font-size:17px}.integrity-notice time{display:block;color:#a2b2bf}.integrity-notice p{white-space:pre-wrap}.integrity-notice footer{display:flex;align-items:center;justify-content:flex-end;flex-wrap:wrap;gap:10px;margin-top:16px}.integrity-notice button,.integrity-notice a{min-height:40px;box-sizing:border-box;padding:8px 12px;border:1px solid #796840;background:#302816;color:#f0dca0;text-decoration:none;font:inherit}.integrity-notice button:disabled{opacity:.55}
</style>
