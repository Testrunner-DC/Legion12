import { createApp } from 'vue'
import './style.css'
import './l12/motion.css'
import './l12/site/uiSystem.css'
import App from './App.vue'
import { router } from './router'
import { primeCardAssetManifest } from './l12/cardAssets'
import { initializeAuth } from './l12/platform'
import { installChunkRecovery } from './chunkRecovery'
import { initClientPerf, markClientReady } from './l12/perf/clientPerf'

installChunkRecovery()
// NET：卡图清单是 376 KB（gzip），只有真正会渲染卡面的路由才需要它。
// 首屏（首页/资讯/规则/排行）不再为它抢带宽与连接；卡面路由仍在空闲时预热，
// 与首次 CardImage 的按需加载共用同一个 promise，不会重复请求。
const cardSurfacePrefixes = ['/cards', '/decks', '/game', '/sandbox', '/battle', '/admin', '/profile']
function primeCardAssetsWhenNeeded() {
  const path = window.location.pathname.replace(/^\/testrun/, '')
  if (cardSurfacePrefixes.some(prefix => path.startsWith(prefix))) primeCardAssetManifest()
}
// 不用 'requestIdleCallback' in window 做判定：DOM 类型里该成员始终存在，
// else 分支会被收窄成 never，生产构建直接报 TS2339。这里显式取可选引用再判断。
const idleScheduler = (window as Window & {
  requestIdleCallback?: (callback: () => void, options?: { timeout: number }) => number
}).requestIdleCallback
if (typeof idleScheduler === 'function') idleScheduler(primeCardAssetsWhenNeeded, { timeout: 3000 })
else window.setTimeout(primeCardAssetsWhenNeeded, 1500)
// 方案 §7：只有被抽中的会话才采样，聚合后 30 秒一次上报；默认关闭开关见 clientPerf 模块。
initClientPerf()

// 优先刷新服务端权威身份，同时给公共站点设置上限：认证服务不可达时也必须按时挂载。
const authBootstrap = initializeAuth().catch(() => null)
await Promise.race([
  authBootstrap,
  new Promise<void>(resolve => window.setTimeout(resolve, 3_000)),
])
createApp(App).use(router).mount('#app')
markClientReady()

if ('serviceWorker' in navigator && import.meta.env.PROD) {
  window.addEventListener('load', async () => {
    if ('caches' in window) await caches.delete('l12-images-v1').catch(() => false)
    const registrations = await navigator.serviceWorker.getRegistrations().catch(() => [])
    await Promise.all(registrations
      .filter(registration => {
        const scriptUrl = registration.active?.scriptURL || registration.waiting?.scriptURL || registration.installing?.scriptURL
        return scriptUrl ? new URL(scriptUrl).origin === location.origin && new URL(scriptUrl).pathname === '/sw.js' : false
      })
      .map(async registration => {
        await registration.update().catch(() => undefined)
        await registration.unregister().catch(() => false)
      }))
  })
}
