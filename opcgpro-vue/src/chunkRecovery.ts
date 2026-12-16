import './chunkRecovery.css'
import {
  chunkRecoveryStorageKey,
  decideChunkRecovery,
  type ChunkRecoveryDecision,
} from './chunkRecoveryCore.mjs'

type ChunkFailureSource = 'vite-preload' | 'router'

type PreloadErrorEvent = Event & { payload?: unknown }

const releaseVersion = import.meta.env.VITE_APP_VERSION || 'unknown'
const overlayId = 'l12-chunk-recovery'
const routeOverlayId = 'l12-route-navigation'
const windowMarkerPrefix = 'l12:chunk-recovery-window:'
let recoveryScheduled = false
let recoveryDestination = ''
let installed = false
let activeRouteDestination = ''
let routeErrorDestination = ''
let routeLoadingTimer = 0
let routeTimeoutTimer = 0

function deploymentTarget(targetPath: string) {
  const base = import.meta.env.BASE_URL || '/'
  if (base === '/' || !targetPath.startsWith('/') || targetPath.startsWith('//') || targetPath.startsWith(base))
    return targetPath
  return `${base.replace(/\/$/, '')}${targetPath}`
}

function recoveryContext(targetPath?: string) {
  let target = new URL(window.location.href)
  if (targetPath) {
    try {
      const candidate = new URL(deploymentTarget(targetPath), window.location.href)
      if (candidate.origin === window.location.origin) target = candidate
    } catch { /* 非法目标保持当前页面。 */ }
  }
  return {
    destination: `${target.pathname}${target.search}${target.hash}`,
    key: chunkRecoveryStorageKey(releaseVersion, target.pathname),
  }
}

function wasRecovered(key: string) {
  try { if (window.sessionStorage.getItem(key) === '1') return true }
  catch { /* 继续检查标签页级备用标记。 */ }
  return window.name === `${windowMarkerPrefix}${key}`
}

function markRecovered(key: string) {
  try { window.sessionStorage.setItem(key, '1') }
  catch { /* 无会话存储时使用同标签页 window.name 备用标记。 */ }
  if (!window.name || window.name.startsWith(windowMarkerPrefix)) window.name = `${windowMarkerPrefix}${key}`
}

function baseHomePath() {
  const base = import.meta.env.BASE_URL || '/'
  return base.endsWith('/') ? base : `${base}/`
}

function createOverlay(title: string, message: string, stable: boolean, id = overlayId, retryDestination = '') {
  const existing = document.getElementById(id)
  if (existing) existing.remove()

  // This path must work even if the destination's lazy Vue component is unavailable.
  const overlay = stable ? document.createElement('dialog') : document.createElement('section')
  overlay.id = id
  overlay.className = 'l12-navigation-feedback'
  overlay.setAttribute('role', stable ? 'alertdialog' : 'status')
  overlay.setAttribute('aria-live', stable ? 'assertive' : 'polite')
  const panel = document.createElement('div')
  const heading = document.createElement(stable ? 'h1' : 'strong')
  heading.id = id + '-title'
  if (!stable) heading.className = 'l12-waiting'
  heading.textContent = title
  panel.append(heading)

  if (stable || id === overlayId) {
    const copy = document.createElement('p')
    copy.id = id + '-detail'
    copy.textContent = message
    panel.append(copy)
    if (stable) {
      overlay.setAttribute('aria-labelledby', heading.id)
      overlay.setAttribute('aria-describedby', copy.id)
    }
  }
  if (stable) {
    const actions = document.createElement('div')
    const reload = document.createElement('button')
    reload.type = 'button'
    reload.autofocus = true
    reload.textContent = '重新加载'
    reload.addEventListener('click', () => {
      if (retryDestination) window.location.replace(retryDestination)
      else window.location.reload()
    })
    const home = document.createElement('a')
    home.href = baseHomePath()
    home.textContent = '返回主页'
    actions.append(reload, home)
    panel.append(actions)
  }

  overlay.append(panel)
  document.body.append(overlay)
  if ('showModal' in overlay && typeof overlay.showModal === 'function') {
    overlay.showModal()
    overlay.addEventListener('cancel', event => event.preventDefault())
  }
}

function clearRouteTimers() {
  window.clearTimeout(routeLoadingTimer)
  window.clearTimeout(routeTimeoutTimer)
  routeLoadingTimer = 0
  routeTimeoutTimer = 0
}

/**
 * Route navigation remains observable even while a lazy page is downloading.
 * A slow request first gets a non-blocking status surface; a genuinely stalled
 * route gets explicit retry/home actions instead of leaving an empty shell.
 */
export function beginRouteNavigation(targetPath: string) {
  const { destination } = recoveryContext(targetPath)
  clearRouteTimers()
  document.getElementById(routeOverlayId)?.remove()
  activeRouteDestination = destination
  routeErrorDestination = ''
  routeLoadingTimer = window.setTimeout(() => {
    if (activeRouteDestination !== destination) return
    createOverlay('正在打开页面', '', false, routeOverlayId)
  }, 350)
  routeTimeoutTimer = window.setTimeout(() => {
    if (activeRouteDestination !== destination) return
    createOverlay('页面加载时间过长', '当前页面未能及时完成加载，可以重试本页或先返回主页。', true, routeOverlayId, destination)
  }, 10_000)
}

export function finishRouteNavigation(targetPath: string) {
  const { destination } = recoveryContext(targetPath)
  if (activeRouteDestination && activeRouteDestination !== destination) return
  clearRouteTimers()
  activeRouteDestination = ''
  if (routeErrorDestination === destination) return
  document.getElementById(routeOverlayId)?.remove()
}

export function showRouteNavigationError(targetPath: string) {
  const { destination } = recoveryContext(targetPath)
  clearRouteTimers()
  activeRouteDestination = ''
  routeErrorDestination = destination
  createOverlay('页面未能打开', '页面组件加载失败，可以重试本页或先返回主页。', true, routeOverlayId, destination)
}

function applyDecision(decision: ChunkRecoveryDecision, key: string, destination: string) {
  if (decision === 'ignore') return false
  clearRouteTimers()
  document.getElementById(routeOverlayId)?.remove()
  if (decision === 'show-error') {
    createOverlay('页面更新未能完成', '请检查网络后重新加载；系统已停止自动重试，避免反复刷新。', true)
    return true
  }
  if (recoveryScheduled) {
    markRecovered(key)
    recoveryDestination = destination
    return true
  }
  recoveryScheduled = true
  recoveryDestination = destination
  markRecovered(key)
  createOverlay('版本已更新，正在重新加载', '正在切换到最新页面，请稍候。', false)
  window.setTimeout(() => window.location.replace(recoveryDestination), 120)
  return true
}

export function handleChunkLoadError(error: unknown, _source: ChunkFailureSource = 'router', targetPath?: string) {
  const context = recoveryContext(targetPath)
  return applyDecision(
    decideChunkRecovery({ error, alreadyRecovered: wasRecovered(context.key) }),
    context.key,
    context.destination,
  )
}

export function installChunkRecovery() {
  if (installed) return
  installed = true
  window.addEventListener('vite:preloadError', event => {
    const preloadEvent = event as PreloadErrorEvent
    if (!handleChunkLoadError(preloadEvent.payload, 'vite-preload')) return
    preloadEvent.preventDefault()
  })
}
