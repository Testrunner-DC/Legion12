import { landscapeTeleportTarget } from '../mobileViewport'

// Isolated component previews have only the original overlay host.
export function notificationTarget() {
  return typeof document !== 'undefined' && document.getElementById('l12-notification-rail')
    ? '#l12-notification-rail'
    : landscapeTeleportTarget()
}
