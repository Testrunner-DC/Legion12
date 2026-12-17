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
  const viewer = computed(() => {
    const account = platformState.account
    return wide.value && authState.verified && account?.id && !account.disabled && !account.deleted
      ? account : null
  })
  const eligible = computed(() => viewer.value?.tournamentEligibilityStatus === 'approved')
  function canDirectPublic(mode: string) {
    return !!viewer.value && (isAdmin.value || (mode === 'ranked' && eligible.value))
  }
  function canDirect(tournament: Tournament, match: TournamentMatch) {
    const id = viewer.value?.id
    return !!id && (isAdmin.value || id === tournament.organizerAccountId
      || (eligible.value && tournament.visibility === 'public'))
      && match.status === 'running' && match.canSpectate
      && id !== match.playerAAccountId && id !== match.playerBAccountId
  }
  return { wide, canDirect, canDirectPublic }
}
