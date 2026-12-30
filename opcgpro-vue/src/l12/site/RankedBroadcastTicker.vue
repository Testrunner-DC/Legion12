<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, watch } from 'vue'
import { broadcastText } from '../i18n/ranked'
import { useRoute } from 'vue-router'
import { authState, platformState, rankedApi } from '@/l12/platform'
import {
  claimNextRankedBroadcast,
  completeCurrentRankedBroadcast,
  configureRankedBroadcastPlayback,
  rankedBroadcastAnimationStyle,
  rankedBroadcastIntervalMs,
  rankedBroadcastLobbyDelayMs,
  rankedBroadcastPlayback,
} from './rankedBroadcastPlayback'

const props = defineProps<{ deferPolling?: boolean }>()
// Only upcoming polls are staggered. A claimed item retains its configured duration.
const spread = (minimum: number, range: number) => minimum + Math.floor(Math.random() * range)
const nextItemDelay = () => spread(rankedBroadcastIntervalMs(), 4_000)
const idlePollDelay = () => spread(Math.max(30_000, rankedBroadcastIntervalMs()), 10_000)

let timer: number | undefined
let mounted = false
let lifecycleGeneration = 0
let lobbyReadyAt = 0
let lobbyDelayInitialized = false
const route = useRoute()
const animationStyle = computed(() => rankedBroadcastAnimationStyle())
const visibleBroadcast = computed(() => rankedBroadcastPlayback.claim?.broadcast ?? null)

function foregroundOwned(generation = lifecycleGeneration) {
  return mounted && generation === lifecycleGeneration
    && (typeof document === 'undefined' || !document.hidden)
}

function clearScheduledLoad() {
  if (timer !== undefined) window.clearTimeout(timer)
  timer = undefined
}

function schedule(delay: number, generation = lifecycleGeneration, refreshSettings = true) {
  clearScheduledLoad()
  if (!foregroundOwned(generation)) return
  timer = window.setTimeout(() => {
    timer = undefined
    if (foregroundOwned(generation)) void load(generation, refreshSettings, !lobbyDelayInitialized)
  }, delay)
}

async function load(generation = lifecycleGeneration, refreshSettings = true, initializeLobbyDelay = false) {
  if (!foregroundOwned(generation) || !authState.verified || !platformState.account?.id) return
  if (props.deferPolling) {
    schedule(spread(4_000, 4_000), generation, refreshSettings)
    return
  }
  if (refreshSettings) {
    try {
      const settings = await rankedApi.broadcastSettings()
      if (!foregroundOwned(generation)) return
      configureRankedBroadcastPlayback(settings)
    } catch {
      if (!foregroundOwned(generation)) return
      // Keep safe defaults while this owned foreground cycle remains active.
    }
  }
  if (initializeLobbyDelay) {
    lobbyDelayInitialized = true
    lobbyReadyAt = Date.now() + rankedBroadcastLobbyDelayMs()
    const remaining = lobbyReadyAt - Date.now()
    if (remaining > 0) {
      schedule(remaining, generation, false)
      return
    }
  }
  // The board may have entered an action while the settings request was in flight.
  if (props.deferPolling) {
    schedule(spread(4_000, 4_000), generation, false)
    return
  }
  const claim = await claimNextRankedBroadcast()
  if (!foregroundOwned(generation)) return
  if (!claim) schedule(idlePollDelay(), generation)
}

function restartLoading() {
  lifecycleGeneration += 1
  clearScheduledLoad()
  const generation = lifecycleGeneration
  if (!foregroundOwned(generation)) return
  if (!authState.verified || !platformState.account?.id || visibleBroadcast.value) return
  schedule(Math.max(lobbyReadyAt - Date.now(), spread(1_000, 4_000)), generation)
}

function complete(event: AnimationEvent) {
  if (event.target !== event.currentTarget) return
  const completed = completeCurrentRankedBroadcast()
  schedule(completed ? nextItemDelay() : idlePollDelay())
}

watch(() => `${authState.verified}:${platformState.account?.id ?? ''}`, () => {
  if (mounted) restartLoading()
})
watch(() => visibleBroadcast.value?.id ?? '', (id, previous) => {
  if (!id && previous) schedule(nextItemDelay())
})
function handleVisibilityChange() { restartLoading() }
onMounted(() => {
  mounted = true
  lobbyReadyAt = 0
  lobbyDelayInitialized = route.path !== '/lobby'
  if (typeof document !== 'undefined') document.addEventListener('visibilitychange', handleVisibilityChange)
  restartLoading()
})
onBeforeUnmount(() => {
  mounted = false
  lifecycleGeneration += 1
  clearScheduledLoad()
  if (typeof document !== 'undefined') document.removeEventListener('visibilitychange', handleVisibilityChange)
})
</script>
<template><div v-if="visibleBroadcast" class="ranked-ticker" data-l12-tool aria-label="排位快讯"><b>排位快讯</b><div><span :key="visibleBroadcast.id" :style="animationStyle" @animationend="complete">📣 {{ broadcastText(visibleBroadcast) }}</span></div></div></template>
<style scoped>
.ranked-ticker{position:relative;z-index:30;display:grid;grid-template-columns:auto 1fr;align-items:center;min-height:30px;overflow:hidden;border:1px solid #66572f;background:#12120ef2;color:#f0dda0;font-size:14px;box-shadow:0 7px 24px #0009}.ranked-ticker>b{position:relative;z-index:2;height:100%;padding:0 12px;background:#b9953f;color:#111;line-height:30px}.ranked-ticker>div{min-width:0;overflow:hidden;contain:layout paint}.ranked-ticker span{display:block;width:max-content;padding:0 42px;white-space:nowrap;animation:ranked-message-once 16s linear 1 both}@keyframes ranked-message-once{from{transform:translateX(100vw)}to{transform:translateX(-110%)}}
@media(prefers-reduced-motion:reduce){.ranked-ticker span{animation-duration:4s}}
</style>
