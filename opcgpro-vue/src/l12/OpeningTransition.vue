<script setup lang="ts">
import { computed, defineAsyncComponent, inject, onBeforeUnmount, shallowReactive, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { l12State as state } from './net'
import { deploymentPath } from './deploymentBase'
import { openingKey, openingIntroDurationMs } from './openingChannel'

// Keep board-only faction helpers out of the lobby's initial bundle.
// No loading component: the current screen stays visible until both faces load.
const OpeningFaceoff = defineAsyncComponent(() => import('./game/OpeningFaceoff.vue'))
const route = useRoute()
const router = useRouter()
// Only warm art shared by all boards, after the first authoritative state.
// Let the browser reuse the native no-CORS image request when the route mounts.
function warmBoardArt() {
  try {
    const network = (navigator as Navigator & { connection?: { saveData?: boolean; effectiveType?: string } }).connection
    if (network?.saveData || (network?.effectiveType && network.effectiveType !== '4g')) return
    const href = deploymentPath('/assets/l12/disaster-icon-source.png')
    const hint = document.createElement('link')
    hint.href = href
    if (document.head.querySelector(`link[href="${href}"]`) || performance.getEntriesByName(hint.href, 'resource').length) return
    hint.rel = 'preload'
    hint.as = 'image'
    hint.fetchPriority = 'low'
    hint.onerror = () => hint.remove()
    document.head.append(hint)
  } catch { /* Asset hints must not block entry. */ }
}
const channel = inject(openingKey)!
const run = computed(() => channel.run)
const close = () => { channel.run = null }
const errorOff = router.onError(close)
const finishOff = router.afterEach((_to, _from, failure) => { if (failure) close() })
onBeforeUnmount(() => { close(); errorOff(); finishOff() })

// Tickets and room summaries alone cannot identify both card faces.
// Track the fresh start without covering the current screen.
watch(() => {
  const path = route.path
  const game = state.game
  const room = state.room
  const live = state.status === 'online' && state.recoveryPhase === 'snapshot-acknowledged'
    && state.connectionIssue === 'none' && !state.spectating && !state.director
    && !state.leavingRoom && !state.tutorial && !room?.tutorial
  return {
    path, live, generation: state.connectionGeneration,
    preparing: live && path === '/sandbox' && !!channel.sandbox && !game,
    waiting: !game && !!(state.matchFound || (room?.started && room.yourPlayerIndex != null)),
    match: game?.matchId,
    sandboxMain: game?.phase === 'Main' && (room?.sandbox === true || (path === '/sandbox' && state.gmEnabled)),
    opening: game?.phase === 'Initiative',
    setup: game?.phase === 'DisasterPreparation' || game?.phase === 'Mulligan',
  }
}, (next, previous) => {
  const sameSession = previous?.live && next.live && next.generation === previous.generation
  const samePage = sameSession && next.path === previous.path
  const active = channel.run
  if (next.path === '/game') {
    if (!sameSession || !next.opening || !next.match || active?.matchId !== next.match) close()
    return
  }
  const fresh = samePage && !previous.match && (next.waiting && !previous.waiting || next.opening)
  const continuing = samePage && active && (!active.matchId || active.matchId === next.match)
    && (next.waiting || next.opening || next.sandboxMain)
  if (!next.preparing && !fresh && !continuing) {
    if (samePage && !previous.match && next.match && next.setup) warmBoardArt()
    close()
    return
  }
  if (!active || !samePage || (active.matchId && active.matchId !== next.match)) {
    channel.run = shallowReactive({ matchId: next.match, startedAt: null, skipped: false,
      sandbox: next.preparing ? channel.sandbox : null, stage: null, settled: false, offset: 0 })
  } else if (next.match) active.matchId = next.match
  if (samePage && next.match && !previous.match) warmBoardArt()
}, { immediate: true })

const pair = computed(() => {
  if (!run.value) return null
  const game = state.game ?? (route.path === '/sandbox' ? run.value.sandbox : null)
  const live = state.game
  if (live?.variant && live.players.length > 2) {
    const sides = live.variant.seats
    const opponent = live.players.find(p => sides[p.playerIndex] !== sides[live.you])
    const viewer = live.players[live.you]
    return opponent?.master?.masterId && viewer?.master?.masterId
      ? { you: live.you, players: [opponent, viewer] } : null
  }
  return game?.players.length === 2 && game.players.every(player => player.master?.masterId)
    && game.players.filter(player => player.playerIndex === game.you).length === 1 ? game : null
})
const loading = computed(() => route.path !== '/game' && run.value?.startedAt != null && !run.value.skipped)
function faceoffReady(ready: boolean) {
  const current = channel.run
  if (!current) return
  if (!ready) current.startedAt = null
  else current.startedAt ??= performance.now()
}
function skip() {
  if (loading.value && channel.run) channel.run.skipped = true
}
</script>

<template>
  <div v-if="run && pair" class="opening-host" :class="{ 'opening-bridge': loading }"
    :data-ui-contract="loading ? 'opening-bridge' : undefined" :aria-hidden="!loading"
    :style="{ '--opening-duration': openingIntroDurationMs + 'ms' }" @click="skip">
    <!-- Move the original card nodes into the real initiative stage, including their decoded images. -->
    <Teleport :disabled="!run.stage" :to="run.stage ?? 'body'">
      <OpeningFaceoff :game="pair" :loading="!run.stage" :skipped="run.skipped"
        :settled="run.settled" :offset="run.offset" @ready="faceoffReady" />
    </Teleport>
    <button v-if="loading" type="button" class="opening-skip">跳过演出</button>
  </div>
</template>

<style scoped>
:global(body:has(.opening-bridge) section#l12-route-navigation[role="status"]){display:none}
.opening-host{position:fixed;inset:0;visibility:hidden;pointer-events:none}
.opening-bridge{visibility:visible;pointer-events:auto;z-index:2147483000;overflow:hidden;cursor:pointer;
  isolation:isolate;color:#fff;background:radial-gradient(ellipse at 8% 25%,#66312977,transparent 58%),
    radial-gradient(ellipse at 92% 75%,#0b666a77,transparent 58%),#090f13}
.opening-skip{position:absolute;right:32px;bottom:32px;min-width:96px;min-height:44px;padding:7px 12px;
  border:1px solid #7e8985;background:#111718;color:#fff;font:inherit;font-weight:900;cursor:pointer}
/* Match the prompt overlay content box on both sides of the route change. */
.opening-host > .opening-faceoff{inset:18px}
:global(html[data-l12-mobile="true"] .opening-host > .opening-faceoff){inset:8px}
@media (max-height:500px), (max-width:900px){.opening-skip{bottom:16px;right:16px}}
@media (orientation:portrait) and (max-width:900px) {
  .opening-host{inset:0 auto auto 0;width:100dvh;height:100dvw;transform-origin:0 0;transform:translateX(100dvw) rotate(90deg)}
}
</style>
