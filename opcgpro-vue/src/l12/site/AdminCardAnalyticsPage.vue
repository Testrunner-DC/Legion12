<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import AdminCardAnalyticsPanel from './AdminCardAnalyticsPanel.vue'
import AdminBalanceOverview from './AdminBalanceOverview.vue'
import type { BalanceTarget } from './balanceOverview'
import { adminSample, platformState, authState } from '../platform'

const router = useRouter()
const emit = defineEmits<{ notice: [message: string] }>()
const target = ref<BalanceTarget>()
const back = ref<HTMLButtonElement>()
let anchor: HTMLElement | null = null
function inspect(next: BalanceTarget) {
  anchor = document.activeElement instanceof HTMLElement ? document.activeElement : null
  target.value = next
  void nextTick(() => { back.value?.focus(); back.value?.scrollIntoView({ block:'start' }) })
}
function returnHome() {
  target.value = undefined
  void nextTick(() => anchor?.focus())
}
watch([() => adminSample.revision, () => platformState.account?.id, () => platformState.account?.permissionVersion,
  () => platformState.token, () => authState.verified], () => { target.value = undefined; anchor = null }, { flush:'sync' })
function openMatch(matchId: string) { void router.push(`/admin/matches/archive/${encodeURIComponent(matchId)}`) }
</script>
<template>
  <AdminBalanceOverview v-show="!target" @inspect="inspect"/>
  <template v-if="target">
    <button ref="back" class="balance-back" @click="returnHome">← 返回平衡性总览</button>
    <AdminCardAnalyticsPanel :initial="target" @notice="emit('notice', $event)" @open-match="openMatch"/>
  </template>
</template>
<style scoped>
.balance-back{padding:9px 14px;margin-bottom:10px;color:#91dedb;background:#10232b;border:1px solid #39616b;border-radius:6px;cursor:pointer;scroll-margin-top:12px}
</style>
