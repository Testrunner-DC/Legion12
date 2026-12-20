import { deploymentPath } from './deploymentBase'

// Only speculative hints share this budget. Route navigation, deck reads and
// WebSocket commands never wait for a hint, including one that never settles.
let inFlight = 0

export function warmGameAssets(_options?: { awaitingDecks: boolean }) {
  try {
    const network = (navigator as Navigator & { connection?: { saveData?: boolean; effectiveType?: string } }).connection
    const assets = document.querySelector<HTMLMetaElement>('meta[name="l12-game-assets"]')
    if (!assets || network?.saveData) return
    // Keep two of the usual six HTTP/1.1 connections free even after the
    // first response. Multiplexed transports also benefit from smaller bursts.
    const limit = network?.effectiveType === 'slow-2g' || network?.effectiveType === '2g' ? 1
      : network?.effectiveType === '3g' ? 2 : 4
    const names = [...new Set(assets.content.split(' '))]
    let offset = 0
    function pump() {
      while (!network?.saveData && inFlight < limit && offset < names.length) {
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
        if (performance.getEntriesByName(link.href, 'resource').length) continue
        let settled = false
        function finish(failed: boolean) {
          if (settled) return
          settled = true
          inFlight--
          link.onload = link.onerror = null
          if (failed) link.remove()
          try { pump() } catch { /* The router can still load any missing resource. */ }
        }
        link.onload = () => finish(false)
        link.onerror = () => finish(true)
        inFlight++
        try { document.head.append(link) }
        catch (error) {
          if (!settled) { settled = true; inFlight-- }
          throw error
        }
      }
    }
    pump()
  } catch {
    // A blocked hint must never block a player command.
  }
}
