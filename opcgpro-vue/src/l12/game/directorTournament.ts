import { directorPulse } from './directorPulse'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { directorViewport, useDirectorAccess } from '../directorAccess'
import { authState, isAdmin, platformState, tournamentApi, type Tournament, type TournamentMatch } from '../platform'
import { createVisibleResourceRead } from '../visibleResourceRead'
import { directorRanked, directorTarget, directorTournament } from './directorMode'

export { directorRanked, directorTarget, directorTournament }
export const directorTournamentError = ref('')
const loading = ref(false)

export function canStayDirector(item: Tournament | null, wide: boolean) {
  const id = platformState.account?.id
  return !!(item && wide && authState.verified && id && !platformState.account?.disabled && !platformState.account?.deleted && (isAdmin.value || item.organizerAccountId === id))
}

// Waiting is a local programme choice only. A room request needs the separate
// running/canSpectate gate, then the server's committed tournament access check.
export function canStageMatch(item: Tournament | null, match: TournamentMatch | undefined, wide: boolean) {
  return !!eligibleTable(item, match, wide)
}

function eligibleTable(item: Tournament | null, requested: TournamentMatch | undefined, wide: boolean) {
  if (!item || !requested || !canStayDirector(item, wide) || item.status !== 'running') return
  const id = platformState.account!.id
  const round = item.rounds.at(-1)
  if (!round || round.status === 'completed') return
  const match = round.matches.find(m => m.id === requested.id)
  if (match && match.id && match.table > 0 && !match.canEnter && match.playerAAccountId && match.playerBAccountId
    && match.playerAAccountId !== id && match.playerBAccountId !== id
    && (match.status === 'waiting' || (match.status === 'running' && match.canSpectate))) return match
}

export function canBroadcastMatch(item: Tournament | null, match: TournamentMatch | undefined, wide: boolean) {
  const table = eligibleTable(item,match,wide)
  const round = item?.rounds.at(-1)
  return round?.status==='running' && !round.paused && table?.status==='running' && !table.paused
}

export function canStartRelay(item:Tournament, roundId:string, wide:boolean) {
  const round = item.rounds.at(-1)
  return !!(round && round.id===roundId && round.matches.some(m=>canStageMatch(item,m,wide)))
}

export function startDirectorTournament(item: Tournament, match?: TournamentMatch) {
  const viewport = window.visualViewport
  const wide = directorViewport(viewport?.width ?? window.innerWidth, viewport?.height ?? window.innerHeight)
  const table = eligibleTable(item, match, wide)
  if (match ? !table : !canStartRelay(item,item.rounds.at(-1)?.id ?? '',wide)) return false
  directorTournamentError.value = ''
  directorRanked.value = false
  directorTarget.value = table?.id ?? ''
  directorTournament.value = item
  return true
}

export function stopDirectorTournament() {
  directorTournament.value = null
  directorTarget.value = ''
  directorTournamentError.value = ''
}

function useSchedule() {
  const { wide } = useDirectorAccess()
  const round = computed(() => directorTournament.value?.rounds.at(-1))
  const tables = computed(() => (round.value?.matches ?? [])
    .filter(m => canStageMatch(directorTournament.value, m, wide.value))
    .sort((a,b) => a.table - b.table))
  const selected = computed(() => round.value?.matches.find(m => m.id === directorTarget.value))
  return { wide, round, tables, selected }
}

// Selection and refresh share the same refs. Only the persistent broadcast host polls.
export function useDirectorTables() {
  const { round, tables } = useSchedule()
  return { round, tables, loading, error: directorTournamentError }
}

export function useDirectorTournament() {
  const schedule=useSchedule()
  const { wide, round, tables, selected } = schedule
  const owner = platformState.account?.id
  const denied = ref(false)
  const allowed = computed(() => !denied.value && platformState.account?.id === owner
    && canStayDirector(directorTournament.value, wide.value))
  const ready = computed(() => allowed.value && !directorTournamentError.value
    && canBroadcastMatch(directorTournament.value, selected.value, wide.value))
  let disposed = false
  let poll: (() => void) | undefined
  let epoch = 0
  // This reader exists only for the persistent broadcast host. Changing focus
  // to the operator console must not suspend the authorised programme.
  const mayRead = () => !disposed && allowed.value
  const read = createVisibleResourceRead({
    visible: mayRead,
    invalidate() { epoch++ },
    async load() {
      const item = directorTournament.value
      if (!item || !mayRead()) return
      const session = platformState.token, request = epoch
      const current = () => !disposed && allowed.value && request === epoch
        && session === platformState.token && directorTournament.value?.id === item.id
      loading.value = true
      try {
        const fresh = await tournamentApi.getByCode(item.code)
        if (!current()) return
        if (fresh.id !== item.id || !canStayDirector(fresh, wide.value)) { denied.value = true; return }
        if (fresh.version < (directorTournament.value?.version ?? 0)) return
        directorTournamentError.value = ''
        directorTournament.value = fresh
      } catch (cause) {
        if (!current()) return
        const status = (cause as { status?: number })?.status
        if (status === 401 || status === 403 || status === 404) denied.value = true
        else directorTournamentError.value = '赛程更新失败，正在重试'
      } finally {
        if (!disposed) loading.value = false
      }
    },
  })
  const request = () => read.request()
  async function refresh() {
    if (mayRead()) await read.refresh(mayRead)
  }
  watch(() => directorTournament.value?.id, request)
  watch(() => platformState.token, request)
  onMounted(() => {
    window.addEventListener('l12-resource-tournaments', request)
    window.addEventListener('online', request)
    document.addEventListener('visibilitychange', request)
    poll = directorPulse(() => { if (mayRead() && !loading.value) request() }, 5000)
    request()
  })
  onBeforeUnmount(() => {
    disposed = true
    read.dispose()
    poll?.()
    window.removeEventListener('l12-resource-tournaments', request)
    window.removeEventListener('online', request)
    document.removeEventListener('visibilitychange', request)
    loading.value = false
  })
  return { refresh, allowed, ready, round, tables, selected, error: directorTournamentError, loading,
    air:useAirTable(schedule,refresh) }
}
// The schedule can advance before a bound director has aired the final frame.
// Retain identities only, never an old copy of the authorised game or roster.
function useAirTable(schedule: ReturnType<typeof useSchedule>, refresh: () => Promise<void>) {
  const { round, tables } = schedule
  function pin(m:TournamentMatch) {
    return { round:round.value?.id, id:m.id, room:m.roomCode,
      pairing:JSON.stringify([m.table,m.playerAAccountId,m.playerBAccountId,m.replayNumber]) }
  }
  type Pin = ReturnType<typeof pin>
  function same(p:Pin,m:TournamentMatch) {
    return p.id===m.id && p.pairing===pin(m).pairing && (!p.room || !m.roomCode || p.room===m.roomCode)
  }
  const requested=ref<Pin>()
  const activeRound=computed(()=>directorTournament.value?.rounds.find(r=>r.id===requested.value?.round))
  const activeTable=computed(()=>{
    const p=requested.value
    if (!p || directorTournament.value?.status==='canceled') return
    return activeRound.value?.matches.find(m=>same(p,m) && !m.canEnter)
  })
  const options=computed(()=>tables.value.filter(m=>m.id!==requested.value?.id))
  const queued=ref<Pin>()
  const queuedTable=computed(()=>{
    const p=queued.value
    if(p && p.round===round.value?.id) return options.value.find(m=>same(p,m))
  })
  function select(id:string) {
    const m=options.value.find(m=>m.id===id)
    queued.value=m ? pin(m) : undefined
  }
  // Do not silently transfer an operator's choice to a replacement pairing.
  watch(queuedTable,m=>{
    const p=queued.value
    if(!p || m) return
    if(directorTarget.value===p.id) directorTarget.value=''
    queued.value=undefined
  })
  const confirming=ref(false)
  async function advance() {
    const next=queuedTable.value
    directorTarget.value=next?.id ?? ''
    confirming.value=!!next
    try { await refresh() }
    finally { confirming.value=false }
  }
  function request(m:TournamentMatch) {
    requested.value=pin(m)
    queued.value=undefined
  }
  function release(keepNext:boolean) {
    requested.value=undefined
    if(!keepNext) queued.value=undefined
  }
  return {activeRound,activeTable,options,queuedTable,select,confirming,advance,request,release}
}
