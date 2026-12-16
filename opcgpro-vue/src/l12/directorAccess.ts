import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { audioPreferences } from './audioPreferences'
import { resolveViewportMode } from './mobileViewport'
import { authState, isAdmin, platformState, type Tournament, type TournamentMatch } from './platform'

export function directorViewport(width: number, height: number, mobileLayout = audioPreferences.mobileLayout) {
  const mode = resolveViewportMode(width, height, undefined, mobileLayout)
  return width >= 1280 && height >= 720 && width / height >= 1.6 && !mode.mobile && !mode.rotated
}

export function useDirectorAccess() {
  function measure() {
    const viewport = window.visualViewport
    return directorViewport(viewport?.width ?? window.innerWidth, viewport?.height ?? window.innerHeight)
  }
  const wide = ref(measure())
  const update = () => { wide.value = measure() }
  window.addEventListener('resize', update)
  window.visualViewport?.addEventListener('resize', update)
  watch(() => audioPreferences.mobileLayout, update)
  onBeforeUnmount(() => {
    window.removeEventListener('resize', update)
    window.visualViewport?.removeEventListener('resize', update)
  })
  function canDirect(tournament: Tournament, match: TournamentMatch) {
    const id = platformState.account?.id
    return wide.value && authState.verified && !!id && (isAdmin.value || id === tournament.organizerAccountId)
      && match.status === 'running' && match.canSpectate
      && id !== match.playerAAccountId && id !== match.playerBAccountId
  }
  return { wide, canDirect, publicDirector: computed(() => wide.value && isAdmin.value) }
}
