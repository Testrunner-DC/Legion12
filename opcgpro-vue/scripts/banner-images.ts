import { createHash } from 'node:crypto'
import { readdir } from 'node:fs/promises'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
import type { Plugin } from 'vite'

// Only dedicated mode illustrations and deck covers. Preserve full pixel
// dimensions for HiDPI and keep every original PNG as the error fallback.
export function bannerImages(): Plugin {
  const assets = new Map<string, Buffer>()
  return {
    name: 'l12-banner-images',
    apply: 'build',
    async config() {
      const sharp = createRequire(import.meta.url)('sharp') as typeof import('sharp')['default']
      const sources = [
        { root: new URL('../src/assets/l12/battle/', import.meta.url), allow: /^Match_[1-4]_[mw]\.png$/ },
        { root: new URL('../public/assets/l12/deck-banners/', import.meta.url), allow: /^(?:S\d\d-\d\d|ST\d\d-)M\d\.png$/ },
      ]
      const banners: Record<string, string> = {}
      for (const { root, allow } of sources) {
        for (const file of (await readdir(root)).sort()) {
          if (!allow.test(file)) continue
          const id = file.slice(0, -4)
          const bytes = await sharp(fileURLToPath(new URL(file, root)), { failOn: 'warning' })
            .webp({ quality: 94, smartSubsample: true }).toBuffer()
          const hash = createHash('sha256').update(bytes).digest('hex').slice(0, 20)
          const name = `${id}-${hash}.webp`
          banners[id] = name
          assets.set(name, bytes)
        }
      }
      return { define: { 'import.meta.env.L12_BANNER_IMAGES': JSON.stringify(banners) } }
    },
    generateBundle() {
      for (const [name, source] of assets)
        this.emitFile({ type: 'asset', fileName: `assets/l12/banners/${name}`, source })
    },
  }
}
