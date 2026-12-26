import { bannerImageUrl } from './bannerImages'
import { masterDeckBannerUrl } from './specialAssets'

// Decorative layers only use the same public master banners as deck covers.
export function masterBackdrop(id?: string) {
  const key = id?.trim().toUpperCase()
  const original = masterDeckBannerUrl(key)
  if (!key || !original) return 'none'
  return `url("${bannerImageUrl(key) || original}")`
}
