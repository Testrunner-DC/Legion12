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
    return authState.verified && account?.id && !account.disabled && !account.deleted
      ? account : null
  })
  const granted = computed(() => viewer.value?.role === 'player' && viewer.value.directorGranted === true)
  const screenHint = computed(() => wide.value ? '' : '导播需要桌面布局，窗口至少为 1280 × 720，宽高比至少为 16∶10。')
  // Only the public directory returns watch tickets. It excludes the viewer's own seats.
  function mayDirectPublic(mode: string) {
    if (!viewer.value) return false
    if (mode === 'friendly') return isAdmin.value
    return (mode === 'ranked' || mode === 'casual') && (isAdmin.value || granted.value)
  }
  function mayDirect(tournament: Tournament, match: TournamentMatch) {
    const id = viewer.value?.id
    return !!id && (isAdmin.value || id === tournament.organizerAccountId
      || (granted.value && tournament.visibility === 'public'))
      && match.status === 'running' && match.canSpectate === true && !match.canEnter
      && id !== match.playerAAccountId && id !== match.playerBAccountId
  }
  function canDirectPublic(mode: string) { return wide.value && mayDirectPublic(mode) }
  function canDirect(tournament: Tournament, match: TournamentMatch) {
    return wide.value && mayDirect(tournament, match)
  }
  return { wide, canDirect, canDirectPublic, screenHint, mayDirect, mayDirectPublic }
}
