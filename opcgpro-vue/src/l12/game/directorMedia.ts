import { deploymentPath } from '../deploymentBase'

export type DirectorMediaHealth = {
  source: 'direct' | 'bilibili'
  status: 'pending' | 'playing' | 'buffering' | 'blocked' | 'embedded' | 'unavailable'
  label: string
  title: string
}

// Only deployment-controlled public media URLs. A relative path follows the site mount.
function mediaUrl(value?: string) {
  const path = value?.trim()
  if (!path) return ''
  try {
    const url = new URL(deploymentPath(path), window.location.origin)
    if (url.username || url.password) return ''
    if (url.protocol === 'https:' || (url.protocol === 'http:' && url.origin === window.location.origin)) return url.href
  } catch { /* A malformed deployment setting leaves the public embed available. */ }
  return ''
}

// Bilibili's cross-origin iframe provides no ended event. Use the public single-part
// durations only in that mode. Never rely on the published lengths for local edits.
export interface DirectorClip {
  id:string
  page?:number
  title:string
  tag:string
  seconds:number
  url:string
}
export const directorClips:readonly DirectorClip[] = [
  { id:'BV1pdsB61Eap', page:1, title:'十二军团2.5【黄金的理想乡】震撼发售！', tag:'宣传片', seconds:201,
    url:mediaUrl(import.meta.env.VITE_DIRECTOR_PROMO_URL) },
  { id:'BV1g8kpzgEY3', page:1, title:'十二军团 教学视频', tag:'教学片', seconds:272,
    url:mediaUrl(import.meta.env.VITE_DIRECTOR_TUTORIAL_URL) },
] as const
