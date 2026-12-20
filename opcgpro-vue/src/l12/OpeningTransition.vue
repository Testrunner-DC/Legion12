<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { l12State as state } from './net'
import { deploymentPath } from './deploymentBase'

const props = defineProps<{ sandbox: boolean }>()
const route = useRoute()
const router = useRouter()
const visible = ref(false)
const skipped = ref(false)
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
const close = () => { visible.value = false }
const errorOff = router.onError(close)
const finishOff = router.afterEach((_to, _from, failure) => { if (failure) close() })
onBeforeUnmount(() => { errorOff(); finishOff() })

// Only observe a fresh start on an already connected seat. Initial snapshots,
// reconnects and returns to a running match must not replay the entrance.
watch(() => {
  const path = route.path
  const game = state.game
  const room = state.room
  const live = state.status === 'online' && state.recoveryPhase === 'snapshot-acknowledged'
    && state.connectionIssue === 'none' && !state.spectating && !state.director
    && !state.leavingRoom && !state.tutorial && !room?.tutorial
  return {
    path, live, generation: state.connectionGeneration,
    preparing: path === '/sandbox' && props.sandbox && !game && !state.leavingRoom && !state.spectating,
    waiting: !game && !!(state.matchFound || (room?.started && room.yourPlayerIndex != null)),
    match: game?.matchId,
    // Sandboxes can start directly in Main while /game is still loading.
    // Only continue an existing transition, never start one on a snapshot.
    sandboxMain: game?.phase === 'Main' && (room?.sandbox === true || (path === '/sandbox' && state.gmEnabled)),
    opening: game?.phase === 'Initiative' || game?.phase === 'DisasterPreparation' || game?.phase === 'Mulligan',
  }
}, (next, previous) => {
  const sameSession = previous?.live && next.live && next.path === previous.path
    && next.generation === previous.generation
  const fresh = sameSession && !previous.match && (next.waiting && !previous.waiting || next.opening)
  const handoff = next.sandboxMain && !!next.match && (!previous?.match || next.match === previous.match)
  const continuing = sameSession && visible.value
    && (next.waiting || handoff || (next.opening && next.match === previous.match))
  visible.value = !!(next.preparing || fresh || continuing)
  if (visible.value && sameSession && next.match && !previous.match) warmBoardArt()
  if (!visible.value) skipped.value = false
}, { immediate: true })
</script>

<template>
  <button v-if="visible && !skipped" type="button" class="opening-bridge" aria-label="跳过演出"
    data-ui-contract="opening-bridge" @click="skipped = true">
    <span class="bridge-flank opponent" aria-hidden="true"><i>XII</i></span>
    <strong aria-hidden="true">对阵</strong>
    <span class="bridge-flank mine" aria-hidden="true"><i>XII</i></span>
  </button>
</template>

<style scoped>
/* Only the transient route status yields. Retry and failure dialogs stay on top. */
:global(body:has(.opening-bridge) section#l12-route-navigation[role="status"]){display:none}
.opening-bridge{
  position:fixed;inset:0;z-index:2147483000;width:100%;height:100%;margin:0;padding:0;
  display:flex;align-items:center;justify-content:center;gap:clamp(14px,6vmin,68px);
  overflow:hidden;border:0;border-radius:0;isolation:isolate;cursor:pointer;
  color:#fff2c7;background:radial-gradient(ellipse at 8% 25%,#66312977,transparent 58%),
    radial-gradient(ellipse at 92% 75%,#0b666a77,transparent 58%),#090f13;
  animation:bridge-appear calc(240ms * var(--l12-animation-scale,1)) ease-out both;
}
.opening-bridge::before,.opening-bridge::after{
  content:"";position:absolute;z-index:-1;inset:50% 0 auto;height:1px;
  background:linear-gradient(90deg,transparent,#bc7b5e 20%,transparent 47%,transparent 53%,#69c3bc 80%,transparent);
  transform:rotate(-9deg)
}
.opening-bridge::after{transform:rotate(-9deg) translateY(6px);opacity:.35}
.opening-bridge strong{
  font:900 clamp(32px,min(6.4vw,10vh),92px)/1 var(--l12-font-sans,sans-serif);
  letter-spacing:.16em;padding-left:.16em;white-space:nowrap;
  text-shadow:0 3px 0 #201707,0 0 22px #e4bd5888,0 12px 28px #000
}
.bridge-flank{
  --side:-1;--edge:#d49a7c;--haze:#883c2f;
  width:min(24vw,37vh,320px);aspect-ratio:5/7;display:grid;place-items:center;
  color:var(--edge);border:1px solid currentColor;outline:1px solid currentColor;outline-offset:-7px;
  background:radial-gradient(ellipse,var(--haze),transparent 74%),#101518;
  box-shadow:0 20px 48px #000b,0 0 30px var(--haze);
  transform:translateY(calc(var(--side) * -4vh));
  animation:bridge-arrive calc(540ms * var(--l12-animation-scale,1)) cubic-bezier(.2,.75,.2,1) both
}
.bridge-flank.mine{--side:1;--edge:#82caca;--haze:#10585b}
.bridge-flank i{
  position:relative;display:grid;place-items:center;width:58%;aspect-ratio:1;
  font:800 min(5vw,8vh,68px)/1 var(--l12-font-sans,sans-serif);
  border:1px solid;border-radius:50%;text-shadow:0 3px 6px #000
}
.bridge-flank i::before,.bridge-flank i::after{
  content:"";position:absolute;inset:0;border:1px solid currentColor;transform:rotate(45deg);
  animation:bridge-orbit 16s linear infinite
}
.bridge-flank i::after{animation-direction:reverse;opacity:.42}
@keyframes bridge-appear{from{opacity:0}to{opacity:1}}
@keyframes bridge-arrive{from{translate:calc(var(--side) * 22vw) 0;opacity:.1}to{translate:0 0;opacity:1}}
@keyframes bridge-orbit{from{transform:rotate(45deg)}to{transform:rotate(405deg)}}
:global(html[data-l12-animation="off"] .opening-bridge),
:global(html[data-l12-animation="off"] .opening-bridge .bridge-flank),
:global(html[data-l12-animation="off"] .opening-bridge i::before),
:global(html[data-l12-animation="off"] .opening-bridge i::after){animation:none}
@media(prefers-reduced-motion:reduce){
  .opening-bridge,.bridge-flank,.bridge-flank i::before,.bridge-flank i::after{animation:none}
}
</style>
