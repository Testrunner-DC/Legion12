import { defineConfig } from 'vite'
import { directorViewport } from './scripts/director-viewport'
import { localPlayerHistory } from './scripts/local-player-history.mjs'
import { fileURLToPath, URL } from 'node:url'
import { bannerImages } from './scripts/banner-images'
import { sessionDisasterIcons } from './scripts/session-disaster-icons'
import vue from '@vitejs/plugin-vue'
import { playerLanguage } from './scripts/playerLanguage'
import tailwindcss from '@tailwindcss/vite'
import { resolveClientReleaseVersion } from './scripts/client-release-version.mjs'

// 首屏交付量（台账 NET-03）：依赖层固定成一个 vendor chunk，首屏公共壳里那些
// 被多处共享的小模块合并成第二个 chunk。只列当前确实首屏加载的模块，避免把
// 懒加载的后台/对局/页面目录拖进首屏产物。
const firstScreenChunkGroups = [
  { name: 'vue-vendor', test: /[\\/]node_modules[\\/](?:@vue[\\/]|vue[\\/]|vue-router[\\/])/ },
  {
    name: 'l12-shell',
    test: /[\\/]src[\\/]l12[\\/](?:CardImage\.vue|RankedIdentityBadge\.vue|rankedIntegrity\.ts|useActionGate\.ts|friendResource\.ts|mobileViewport\.ts|deckEditorViewport\.ts|game[\\/]useL12ActionAudio\.ts|site[\\/](?:ChatPanel\.vue|L12SettingsModal\.vue|RankedAppealForm\.vue|adminSections\.ts))/,
  },
]

// Keep the small shared presentation helpers in one lazy chunk. The router
// requests static imports together once it receives the first match state.
const gameCommonChunk = {
  name: 'l12-game-common',
  test: /[\\/]src[\\/]l12[\\/](?:cardPresentation|factionPresentation|specialAssets|matchGovernance)\.ts$/,
}

// https://vite.dev/config/
export default defineConfig(({ command, mode }) => {
  const clientRelease = resolveClientReleaseVersion({ command, supplied: process.env.VITE_APP_VERSION })
  return {
    base: mode === 'testrun' ? '/testrun/' : '/',
    // 本机可为并行任务指定独立缓存目录，避免预览、校验彼此锁住 node_modules/.vite。
    cacheDir: process.env.L12_VITE_CACHE_DIR || '.tmp/vite-cache',
    define: {
      __L12_LOCAL_PLAYER_HISTORY__: JSON.stringify(localPlayerHistory()),
      'import.meta.env.VITE_APP_VERSION': JSON.stringify(clientRelease),
      // 生产产物不保留 Vue 开发工具入口，避免首屏再拉一份 devtools 运行时代码。
      __VUE_PROD_DEVTOOLS__: 'false',
    },
    css: { postcss: { plugins: [directorViewport] } },
    plugins: [playerLanguage(), vue(), tailwindcss(), sessionDisasterIcons(), bannerImages(), {
      name: 'l12-game-entry-assets',
      apply: 'build',
      // Describe the lazy route without making it part of the initial page load.
      transformIndexHtml(_html, { bundle }) {
        if (!bundle) return
        const files = Object.values(bundle)
        const game = files.find(file => file.type === 'chunk'
          && file.facadeModuleId?.replaceAll('\\', '/').endsWith('/src/l12/GamePage.vue'))
        if (!game) return
        const seen = new Set<string>()
        function collect(name: string) {
          const chunk = bundle?.[name]
          if (chunk?.type !== 'chunk' || seen.has(name)) return
          seen.add(name)
          for (const css of chunk.viteMetadata?.importedCss ?? []) seen.add(css)
          chunk.imports.forEach(collect)
        }
        for (const file of files) if (file.type === 'chunk' && file.isEntry) collect(file.fileName)
        const initial = new Set(seen)
        // The first matching group can absorb shared dependencies. Keep the
        // shell groups first, or this lazy module can become a startup chunk.
        if (files.some(file => file.type === 'chunk' && file.name === gameCommonChunk.name && initial.has(file.fileName))) {
          throw new Error('Game-only helper group entered the initial bundle')
        }
        collect(game.fileName)
        const content = [...seen].filter(name => !initial.has(name)).join(' ')
        if (content) return [{ tag: 'meta', attrs: { name: 'l12-game-assets', content } }]
      },
    }],
    resolve: {
      alias: {
        // 与旧项目一致：@/* → src/*
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
    build: {
      rollupOptions: {
        output: {
          codeSplitting: { groups: [...firstScreenChunkGroups, gameCommonChunk] },
        },
      },
    },
    server: {
      // 对齐旧项目 `next dev -H 0.0.0.0`，便于局域网/手机调试
      host: '0.0.0.0',
    },
  }
})
