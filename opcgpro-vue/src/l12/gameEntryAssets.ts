import { deploymentPath } from './deploymentBase'

// Hints only. The router still owns evaluation, stylesheet activation and recovery.
export function warmGameAssets() {
  try {
    if ((navigator as Navigator & { connection?: { saveData?: boolean } }).connection?.saveData) return
    const assets = document.querySelector<HTMLMetaElement>('meta[name="l12-game-assets"]')
    if (!assets) return
    for (const name of assets.content.split(' ')) {
      if (!/^assets\/[\w.-]+\.(js|css)$/.test(name)) continue
      const href = deploymentPath(name)
      if (document.head.querySelector(`link[href="${href}"]`)) continue
      const link = document.createElement('link')
      if (name.endsWith('.css')) {
        link.rel = 'preload'
        link.as = 'style'
      } else link.rel = 'modulepreload'
      link.crossOrigin = ''
      link.fetchPriority = 'low'
      link.href = href
      // Shared modules can already be present through static imports.
      if (performance.getEntriesByName(link.href, 'resource').length) continue
      link.onerror = () => link.remove()
      document.head.append(link)
    }
  } catch {
    // A blocked hint must never block a player command.
  }
}
