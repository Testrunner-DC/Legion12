import { getCurrentInstance, getCurrentScope, onScopeDispose, ref, shallowRef, watch } from 'vue'
import { apiBase, authState, platformState } from '@/l12/platform'

export interface AdminRiskReview {
  id: string
  environment?: string
  reason?: string
  preview?: boolean
}

export interface AdminRiskAction {
  title: string
  target?: string
  targetLabel?: string
  impact: string
  confirmLabel?: string
  severity?: 'danger' | 'warning'
  review: AdminRiskReview
  allowed: () => boolean
  // Track the exact inputs of this command, never copy an entire workspace or an uploaded file.
  inputs: () => readonly unknown[]
  run: () => Promise<void>
}

export function riskFailure(error: unknown) {
  const status = (error as { status?: number } | null)?.status
  const message = error instanceof Error ? error.message : '操作结果未确认，请核对操作记录'
  if (status === 401 || status === 403) return '操作被拒绝，请核对登录状态与权限。' + message
  if (status === 409 || status === 412) return '版本冲突，请刷新并重新核对。' + message
  if (status === 408 || status === 504 || status === 0 || /超时|timeout|timed out|网络|failed to fetch/i.test(message))
    return '请求超时或连接中断，结果未知。先核对操作记录，避免重复提交。'
  return message
}

export function useAdminRiskAction(invalidatePreview?: () => void) {
  const riskAction = shallowRef<AdminRiskAction | null>(null)
  const riskBusy = ref(false)
  const riskError = ref('')
  const owner = getCurrentInstance()?.proxy
  let stop: (() => void) | undefined
  const release = () => { stop?.(); stop = undefined }
  watch(riskAction, () => { release(); riskBusy.value = false }, { flush: 'sync' })
  if (getCurrentScope()) onScopeDispose(() => { release(); riskAction.value = null })

  // Invalidate pending confirmations and earlier server previews on the very first identity change.
  watch(() => [authState.verified, platformState.token, platformState.account?.id, platformState.account?.role,
    platformState.account?.permissionVersion, platformState.account?.permissions?.join(), owner?.$route?.fullPath, apiBase()],
  () => {
    if (riskAction.value) {
      riskError.value = '身份、权限或环境已变化，请重新确认'
      riskAction.value = null
    }
    invalidatePreview?.()
  }, { flush: 'sync' })

  function requestRiskAction(action: AdminRiskAction) {
    if (riskBusy.value || riskAction.value) return
    if (!authState.verified || !platformState.account?.id || !action.allowed()) return
    const endpoint = new URL(apiBase())
    const base = endpoint.origin + endpoint.pathname.replace(/\/$/, '')
    const review = Object.freeze({ ...action.review, environment: action.review.environment
      ? action.review.environment + ' · ' + base : base })
    riskError.value = ''
    riskAction.value = { ...action, review }
    stop = watch(() => [action.allowed(), ...action.inputs()], () => {
      if (riskBusy.value) return
      riskError.value = '对象、权限或输入已变化，确认已失效。请关闭后重新核对。'
    }, { flush: 'sync' })
  }

  function cancelRiskAction() {
    if (!riskBusy.value) riskAction.value = null
  }

  async function confirmRiskAction() {
    const action = riskAction.value
    if (!action || riskBusy.value) return
    if (riskError.value || !authState.verified || !action.allowed()) return
    riskBusy.value = true
    try {
      await action.run()
      if (riskAction.value === action) riskAction.value = null
    } catch (error) {
      if (riskAction.value === action) riskError.value = riskFailure(error)
    } finally {
      if (riskAction.value === action) riskBusy.value = false
    }
  }

  return { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction }
}
