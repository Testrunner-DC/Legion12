<script setup lang="ts">
import { directorRanked, directorTournament } from '@/l12/game/directorMode'
import { defineAsyncComponent, computed, onBeforeUnmount, onMounted, provide, shallowReactive, watch } from 'vue'
import OpeningTransition from '@/l12/OpeningTransition.vue'
import { openingKey, type OpeningChannel } from '@/l12/openingChannel'
import { useRoute } from 'vue-router'
import { l12State, startAutomaticConnection, stopAutomaticConnection } from '@/l12/net'
import { authState, platformState, updateAudioPreferences } from '@/l12/platform'
import SiteShell from '@/l12/site/SiteShell.vue'
import PlatformLoading from '@/l12/site/PlatformLoading.vue'
import GlobalBugFeedback from '@/l12/site/GlobalBugFeedback.vue'
import FriendRequestNotifications from '@/l12/site/FriendRequestNotifications.vue'
import FriendChallengeNotifications from '@/l12/site/FriendChallengeNotifications.vue'
import RankedIntegrityNotice from '@/l12/site/RankedIntegrityNotice.vue'
import { applyAudioPreferences, audioPreferences, l12MusicOutputVolume, syncAudioStore } from '@/l12/audioPreferences'
import { accountLanguage, applyPlayerLanguage, languageSync } from '@/l12/i18n/language'
import { BackgroundMusicController } from '@/l12/backgroundMusic'
import { useRealtimeNotifications } from '@/l12/notifications/useRealtimeNotifications'
import { useLandscapeViewport } from '@/l12/mobileViewport'
import { deckEditorPortrait, useDeckEditorViewport } from '@/l12/deckEditorViewport'
import '@/l12/mobileViewport.css'

const route = useRoute()
provide(openingKey, shallowReactive<OpeningChannel>({ sandbox: null, run: null }))
const broadcasting = computed(() => directorRanked.value || !!directorTournament.value)
const DirectorRun = defineAsyncComponent(() => import('@/l12/game/DirectorRun.vue'))
const immersive = computed(() => route.meta.immersive === true)
const adaptiveEditor = computed(() => route.meta.editorAdaptiveCanvas === true)
const showFriendChallengeNotifications = computed(() => !immersive.value || adaptiveEditor.value)
useDeckEditorViewport(adaptiveEditor)
const landscapeExperience = computed(() => route.meta.landscapeCanvas === true && !(adaptiveEditor.value && deckEditorPortrait.value))
useLandscapeViewport(landscapeExperience, computed(() => route.path === '/game'))
useRealtimeNotifications()
const lockedViewport = 'width=device-width, initial-scale=1, maximum-scale=1, minimum-scale=1, user-scalable=no, viewport-fit=cover'
const readableViewport = 'width=device-width, initial-scale=1, maximum-scale=5, user-scalable=yes, viewport-fit=cover'
watch(landscapeExperience, locked => {
  const viewport = document.querySelector<HTMLMetaElement>('meta[name="viewport"]')
  if (viewport) viewport.content = locked ? lockedViewport : readableViewport
}, { immediate: true })
const backgroundMusic = new BackgroundMusicController()
let battleTrack = 0
let primed = false
let applyingAccountPreferences = false
let audioSaveTimer = 0
let dirtyAudio = false
let dirtyLanguage = false
let pendingAudioGeneration: number | undefined
const accountSaves = new Map<string, Promise<void>>()
let audioSaveGeneration = 0
const battleTracks = ['/audio/legion12-battle-1.mp3', '/audio/legion12-battle-2.mp3']
const desiredTrack = () => route.path === '/game' ? battleTracks[battleTrack] : '/audio/legion12-site.mp3'
function refreshBackgroundMusic() {
  if (broadcasting.value || l12State.director) { backgroundMusic.destroy(); return }
  if (!primed || !audioPreferences.musicEnabled || audioPreferences.musicVolume <= 0) {
    backgroundMusic.setTarget(null)
    return
  }
  const src = desiredTrack()
  backgroundMusic.setTarget({
    src,
    loop: route.path !== '/game',
    volume: l12MusicOutputVolume(),
    onEnded: () => {
      if (route.path !== '/game') return
      battleTrack = (battleTrack + 1) % battleTracks.length
      refreshBackgroundMusic()
    },
  })
}
function primeMusic() { primed = true; refreshBackgroundMusic() }
watch([broadcasting, () => l12State.director], refreshBackgroundMusic)
watch(() => route.path, () => refreshBackgroundMusic())
function cancelAudioSave() {
  dirtyAudio = dirtyLanguage = false
  languageSync.value = 'idle'
  audioSaveGeneration++
  pendingAudioGeneration = undefined
  window.clearTimeout(audioSaveTimer)
}
// Invalidate even on A -> B -> A within the same tick. In-flight requests keep
// their place in the per-account queue but never publish into a later session.
watch([() => platformState.account?.id, () => platformState.token], cancelAudioSave, { flush: 'sync' })
watch(audioPreferences, value => {
  // Applying an account can change several fields synchronously. Its single
  // syncAudioStore call persists the complete projection, never an intermediate mix.
  if (applyingAccountPreferences) return
  syncAudioStore()
  refreshBackgroundMusic()
  if (!platformState.account || !platformState.token) return
  dirtyAudio = true
  queuePreferences(value)
}, { deep: true, flush: 'sync' })
watch(accountLanguage, language => {
  if (applyingAccountPreferences || !language || !platformState.account || !platformState.token) return
  dirtyLanguage = true
  queuePreferences(audioPreferences)
}, { flush: 'sync' })

function queuePreferences(value: typeof audioPreferences) {
  const owner = platformState.account?.id
  const token = platformState.token
  if (!owner || !token) return
  const generation = ++audioSaveGeneration
  pendingAudioGeneration = generation
  // Send just the dirty groups. A volume edit from a second device must not
  // write its stale language back, and changing language must preserve audio.
  const snapshot = { ...(dirtyAudio ? value : {}), ...(dirtyLanguage ? { language: accountLanguage.value } : {}) }
  if (dirtyLanguage) languageSync.value = 'saving'
  window.clearTimeout(audioSaveTimer)
  audioSaveTimer = window.setTimeout(() => {
    const stale = () => generation !== audioSaveGeneration || platformState.account?.id !== owner
      || platformState.token !== token
    const save = async () => {
      if (stale()) return
      try {
        const saved = await updateAudioPreferences(snapshot)
        if (stale() || !platformState.account) return
        pendingAudioGeneration = undefined
        dirtyAudio = false
        if (dirtyLanguage && saved.language !== snapshot.language) {
          // A client connected to an older server can keep its local selection.
          languageSync.value = 'failed'
        } else {
          dirtyLanguage = false
          languageSync.value = 'idle'
        }
        platformState.account.audioPreferences = saved
      } catch {
        // Preserve the local preference. A failed mutation must not block later edits.
        if (!stale()) {
          pendingAudioGeneration = undefined
          if (dirtyLanguage) languageSync.value = 'failed'
        }
      }
    }
    const task = (accountSaves.get(owner) ?? Promise.resolve()).then(save)
    accountSaves.set(owner, task)
    void task.finally(() => {
      if (accountSaves.get(owner) === task) accountSaves.delete(owner)
    })
  }, 500)
}
watch([() => platformState.account?.id, () => platformState.account?.audioPreferences], ([id, value]) => {
  if (pendingAudioGeneration !== undefined) return
  applyingAccountPreferences = true
  try {
    if (!dirtyLanguage) applyPlayerLanguage(id, value?.language)
    if (value) applyAudioPreferences(value)
  } finally { applyingAccountPreferences = false }
  refreshBackgroundMusic()
}, { immediate: true, deep: true, flush: 'sync' })
onMounted(() => {
  window.addEventListener('pointerdown', primeMusic, { once: true })
})
onBeforeUnmount(() => {
  cancelAudioSave()
  backgroundMusic.destroy()
  window.removeEventListener('pointerdown', primeMusic)
})
watch([
  () => [platformState.token, authState.verified] as const,
  () => Boolean(platformState.account?.mustChangeUsername || platformState.account?.mustChangePassword),
], ([[token, verified], accountChangeRequired]) => {
  if (accountChangeRequired) stopAutomaticConnection()
  else if (token && verified) startAutomaticConnection()
  else stopAutomaticConnection()
}, { immediate: true })
</script>

<template>
  <PlatformLoading v-if="route.path !== '/game' && !route.meta.replay && !l12State.director && !broadcasting && !route.path.startsWith('/admin')" />
  <!-- One route host: an editor resize never destroys its state or draft. -->
  <div :class="landscapeExperience ? 'l12-landscape-surface' : 'l12-route-surface'" :data-l12-landscape-canvas="landscapeExperience ? '' : undefined">
    <DirectorRun v-if="broadcasting" />
    <router-view v-else-if="immersive" v-slot="{ Component, route: viewRoute }"><Transition name="page-fade" mode="out-in"><component :is="Component" :key="viewRoute.path" /></Transition></router-view>
    <SiteShell v-else><router-view v-slot="{ Component, route: viewRoute }"><Transition name="page-slide"><component :is="Component" :key="viewRoute.path" /></Transition></router-view></SiteShell>
  </div>
  <!-- Effect overlays teleport here (draw flight, card movement, public reveals). The host shares
       the battle host's z-index, so it must come after the route surface: equal z-index paints in
       DOM order, and as the first child every effect was hidden behind the board. -->
  <div id="l12-landscape-teleports"><div id="l12-notification-rail" /></div>
  <OpeningTransition v-if="(!immersive || route.path === '/game') && !route.meta.replay && !l12State.director && !broadcasting" />
  <template v-if="!l12State.director && !broadcasting">
  <GlobalBugFeedback />
  <FriendChallengeNotifications v-if="showFriendChallengeNotifications" />
  <RankedIntegrityNotice />
  <FriendRequestNotifications />
  </template>
</template>

<style src="./l12/site/siteNotifications.css"></style>
<style src="./l12/site/sharedSurfaces.css"></style>
<style src="./l12/site/sharedSurfaces.mobile.css"></style>
<style>
/* Keep the existing full-page indicator when a page already owns its loading state. */
.platform-loading:has(~ .l12-route-surface .site-loading) { display:none }
:root[data-l12-card-size]:not([data-l12-card-size="auto"]) .archive-grid,
:root[data-l12-card-size]:not([data-l12-card-size="auto"]) .detail-grid{font-size:calc(1em * var(--l12-card-scale))}
:root[data-l12-card-size="small"] .archive-grid{grid-template-columns:repeat(auto-fill,minmax(96px,1fr))}
:root[data-l12-card-size="medium"] .archive-grid{grid-template-columns:repeat(auto-fill,minmax(112px,1fr))}
:root[data-l12-card-size="large"] .archive-grid{grid-template-columns:repeat(auto-fill,minmax(132px,1fr))}
:root[data-l12-card-size="small"] .detail-grid{grid-template-columns:repeat(6,1fr)}
:root[data-l12-card-size="medium"] .detail-grid{grid-template-columns:repeat(5,1fr)}
:root[data-l12-card-size="large"] .detail-grid{grid-template-columns:repeat(4,1fr)}
:root[data-l12-card-size="small"] .construction-grid{grid-template-columns:repeat(auto-fill,minmax(78px,1fr))}
:root[data-l12-card-size="medium"] .construction-grid{grid-template-columns:repeat(auto-fill,minmax(92px,1fr))}
:root[data-l12-card-size="large"] .construction-grid{grid-template-columns:repeat(auto-fill,minmax(108px,1fr))}
:root[data-l12-card-size="small"] .deck-card-grid{grid-template-columns:repeat(auto-fill,minmax(100px,1fr))}
:root[data-l12-card-size="medium"] .deck-card-grid{grid-template-columns:repeat(auto-fill,minmax(118px,1fr))}
:root[data-l12-card-size="large"] .deck-card-grid{grid-template-columns:repeat(auto-fill,minmax(138px,1fr))}
@media(min-width:701px){
  :root[data-l12-card-size="small"] .mine-grid,:root[data-l12-card-size="small"] .plaza-grid{--deck-column-min:290px}
  :root[data-l12-card-size="medium"] .mine-grid,:root[data-l12-card-size="medium"] .plaza-grid{--deck-column-min:338px}
  :root[data-l12-card-size="large"] .mine-grid,:root[data-l12-card-size="large"] .plaza-grid{--deck-column-min:410px}
}
:root[data-l12-card-size="small"] .hand-card-wrap{width:64px;flex-basis:64px;height:89px}
:root[data-l12-card-size="small"] .hand-card-wrap .card-tile{width:64px;height:89px;flex-basis:64px}
:root[data-l12-card-size="medium"] .hand-card-wrap{width:74px;flex-basis:74px;height:103px}
:root[data-l12-card-size="medium"] .hand-card-wrap .card-tile{width:74px;height:103px;flex-basis:74px}
:root[data-l12-card-size="large"] .hand-card-wrap{width:88px;flex-basis:88px;height:123px}
:root[data-l12-card-size="large"] .hand-card-wrap .card-tile{width:88px;height:123px;flex-basis:88px}
:root[data-l12-card-size="small"] .formation-slot .card-tile{width:70px;height:98px;flex-basis:70px}
:root[data-l12-card-size="medium"] .formation-slot .card-tile{width:82px;height:115px;flex-basis:82px}
:root[data-l12-card-size="large"] .formation-slot .card-tile{width:92px;height:129px;flex-basis:92px}
/* Battle animation preference must not disable independent deck-page/cover UI motion. */
:root[data-l12-animation="off"] *:not([data-essential-motion]):not(:where(.deck-page,.deck-page *,.deck-cover,.deck-cover *,.deck-cover__footer,.deck-cover__footer *)){animation-duration:.001ms!important;animation-iteration-count:1!important;transition-duration:.001ms!important;scroll-behavior:auto!important}
</style>
