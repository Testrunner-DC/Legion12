import { deploymentPath } from './deploymentBase'

const banners: Record<string, string> | undefined = import.meta.env.L12_BANNER_IMAGES

export function bannerImageUrl(id: string) {
  const file = banners?.[id]
  return typeof file === 'string' ? deploymentPath(`/assets/l12/banners/${file}`) : ''
}
