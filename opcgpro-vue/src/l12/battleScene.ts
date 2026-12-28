import { normalizeFactionKey } from './factionPresentation'

const scenes = import.meta.glob<string>('../assets/l12/scenes/*.webp', { eager: true, query: '?url', import: 'default' })

/** Only public faction keys can select a bundled backdrop. */
export function battleSceneUrl(faction?: string) {
  return scenes[`../assets/l12/scenes/${normalizeFactionKey(faction)}.webp`] || ''
}

export function battleScene(faction?: string) {
  const url = battleSceneUrl(faction)
  return url ? `url("${url}")` : 'none'
}
