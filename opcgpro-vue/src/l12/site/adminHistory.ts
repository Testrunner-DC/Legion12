import { computed, onBeforeUnmount, reactive, ref, watch, type Ref } from 'vue'
import { onBeforeRouteLeave, useRoute } from 'vue-router'
import { authState, hasPermission, platformRequest, platformState, PlatformRequestError } from '@/l12/platform'

// Only navigation coordinates survive leaving the component. Never cache rows or mutation drafts.
const positions = new Map<string, { entry: number; path: string; value: unknown }>()
const identity = [() => platformState.token, () => platformState.account?.id, () => platformState.account?.permissionVersion,
  () => platformState.account?.permissions?.join(), () => authState.verified]
watch(identity, () => positions.clear(), { flush: 'sync' })

export function useAdminReturn<T>(section: string, capture: () => T): T | undefined {
  const route = useRoute()
  const entry = window.history.state?.position
  const previous = positions.get(section)
  positions.delete(section)
  onBeforeRouteLeave((to, from) => {
    if (typeof entry === 'number' && authState.verified && to.path.startsWith('/admin')) {
      positions.set(section, { entry, path: from.fullPath, value: capture() })
    }
  })
  return previous && previous.entry === entry && previous.path === route.fullPath ? previous.value as T : undefined
}

export type HistoryPosition = { page: number; cursors: string[] }
type WindowResult<T> = { items: T[]; nextCursor?: string | null }
type Filters = Record<string, string | boolean | undefined>

export function useAdminHistory<T>(permission: string, path: () => string, filters: () => Filters, clear: () => void) {
  const rows = ref<T[]>([]) as Ref<T[]>
  const allowed = computed(() => hasPermission(permission))
  const state = reactive({ loading: false, error: '', ready: false, page: 1, next: '', previous: false })
  const query = computed(() => {
    const params = new URLSearchParams({ paged: 'true', limit: '50' })
    for (const [name, value] of Object.entries(filters())) if (value) params.set(name, String(value))
    return path() + '?' + params
  })
  let generation = 0
  let cursors = ['']
  let retryPosition: HistoryPosition | undefined
  const position = (): HistoryPosition => ({ page: state.page, cursors: cursors.slice() })
  function invalidate() {
    generation++
    rows.value = []
    clear()
    Object.assign(state, { error: '', ready: false, loading: false, next: '', page: 1, previous: false })
    cursors = ['']
    retryPosition = undefined
  }
  watch([query, allowed, () => platformState.token, () => platformState.account?.id,
    () => platformState.account?.permissionVersion], invalidate, { flush: 'sync' })
  onBeforeUnmount(() => { generation++ })

  async function read(target: HistoryPosition) {
    invalidate()
    if (!allowed.value) return
    const current = generation
    retryPosition = target
    state.loading = true
    const after = target.cursors.at(-1)
    try {
      const result = await platformRequest<WindowResult<T>>(query.value + (after ? '&after=' + encodeURIComponent(after) : ''))
      if (current !== generation) return
      if (!Array.isArray(result?.items) || (result.nextCursor && result.nextCursor === after))
        throw new Error('服务未返回有效的分页结果，请刷新后重试')
      rows.value = result.items
      cursors = target.cursors
      state.page = target.page
      state.previous = cursors.length > 1
      state.next = result.nextCursor || ''
      state.ready = true
    } catch (error) {
      if (current !== generation) return
      state.error = error instanceof PlatformRequestError && [401, 403].includes(error.status)
        ? '当前账号无权读取，或登录已失效' : error instanceof Error ? error.message : '记录读取失败'
    } finally { if (current === generation) state.loading = false }
  }
  function move(direction: 'previous' | 'next' | 'first' | 'retry') {
    if (state.loading) return
    if (direction === 'retry' && retryPosition) return read(retryPosition)
    if (direction === 'next' && state.next)
      return read({ page: state.page + 1, cursors: [...cursors.slice(-99), state.next] })
    if (direction === 'previous' && state.previous)
      return read({ page: state.page - 1, cursors: cursors.slice(0, -1) })
    return load()
  }
  function load() { return read({ page: 1, cursors: [''] }) }
  return { rows, state, allowed, move, load, position, read }
}
