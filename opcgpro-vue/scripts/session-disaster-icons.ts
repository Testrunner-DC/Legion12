import { createHash } from 'node:crypto'
import { readdir } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import type { Plugin } from 'vite'
import { createRequire } from 'node:module'

// The four small session indicators have dedicated circular source artwork.
// Keep the original PNGs for drafts, full views, older clients and fallback.
export function sessionDisasterIcons(): Plugin {
  const assets = new Map<string, Buffer>()
  return {
    name: 'l12-session-disaster-icons',
    apply: 'build',
    async config() {
      const sharp = createRequire(import.meta.url)('sharp') as typeof import('sharp')['default']
      const root = new URL('../public/assets/l12/special/round/', import.meta.url)
      const icons: Record<string, string> = {}
      for (const file of (await readdir(root)).sort()) {
        if (!/^(?:S0[12]|ST)-DS\d{2}\.png$/.test(file)) continue
        const id = file.slice(0, -4)
        // The desktop strip is 51.2 CSS px. Match our 240px thumbnail tier,
        // retaining the alpha channel and avoiding a second lossy encoding.
        const bytes = await sharp(fileURLToPath(new URL(file, root)), { failOn: 'warning' })
          .resize({ width: 240, withoutEnlargement: true }).webp({ lossless: true }).toBuffer()
        const hash = createHash('sha256').update(bytes).digest('hex').slice(0, 20)
        const name = `${id}-240-${hash}.webp`
        icons[id] = name
        assets.set(name, bytes)
      }
      return { define: { 'import.meta.env.L12_SESSION_DISASTER_ICONS': JSON.stringify(icons) } }
    },
    generateBundle() {
      for (const [name, source] of assets)
        this.emitFile({ type: 'asset', fileName: `assets/l12/special/round/${name}`, source })
    },
  }
}
