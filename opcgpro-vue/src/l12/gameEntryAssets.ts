import { deploymentPath } from './deploymentBase'

// Hints only. The router still owns evaluation, stylesheet activation and recovery.
export function warmGameAssets(options?: { awaitingDecks: boolean }) {
  try {
    if ((navigator as Navigator & { connection?: { saveData?: boolean } }).connection?.saveData) return
    const assets = document.querySelector<HTMLMetaElement>('meta[name="l12-game-assets"]')
    if (!assets) return
    // Leave two of the usual six HTTP/1.1 connections for exact-revision
    // reads, which start after the local cache and request fingerprint checks.
    const navigation = options?.awaitingDecks
      ? performance.getEntriesByType?.('navigation')[0] as PerformanceNavigationTiming | undefined
      : undefined
    const constrained = navigation?.nextHopProtocol === 'http/1.1'
    const names = assets.content.split(' ')
    let offset = 0
    const resume = () => {
      if (offset >= names.length) return
      try { appendHints(false) } catch { /* The router retries missing assets. */ }
    }
    function appendHints(firstWave: boolean) {
      let added = 0
      while (offset < names.length) {
        const name = names[offset++]!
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
        if (firstWave) link.onload = resume
        link.onerror = () => {
          link.remove()
          if (firstWave) resume()
        }
        document.head.append(link)
        if (firstWave && ++added === 4) return
      }
    }
    appendHints(constrained)
  } catch {
    // A blocked hint must never block a player command.
  }
}
