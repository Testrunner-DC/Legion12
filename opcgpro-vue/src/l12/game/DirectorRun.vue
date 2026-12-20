<script setup lang="ts">
import { directorPulse } from './directorPulse'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { authState, isAdmin, platformState } from '../platform'
import { connect, l12State, leaveRoom, spectatePublicRoom, spectateTournamentMatch } from '../net'
import { useDirectorAccess } from '../directorAccess'
import { bestRankedDirectorRoom, rankedSeats } from './directorRanked'
import { directorRanked, directorTarget, directorTournament, stopDirectorTournament, useDirectorTournament } from './directorTournament'
import { bestTable, useTableInfo } from './directorTableInfo'
import DirectorStage from './DirectorStage.vue'
import DirectorRoundReport from './DirectorRoundReport.vue'
import DirectorTables from './DirectorTables.vue'
import type { BreakMode } from './useDirectorBreak'

const ranked = directorRanked.value
const owner = platformState.account?.id
const eventId = directorTournament.value?.id
const { wide } = useDirectorAccess()
const { round, selected, tables, error, refresh, ready, allowed, air } = useDirectorTournament()
const authorized = computed(() => !!owner && platformState.account?.id === owner && authState.verified
  && !platformState.account?.disabled && !platformState.account?.deleted
  && (ranked ? directorRanked.value && wide.value && isAdmin.value : allowed.value && directorTournament.value?.id === eventId)
  && !['authentication','superseded'].includes(l12State.connectionIssue))
const online = computed(() => authorized.value && l12State.status === 'online' && l12State.connectionIssue === 'none')
const video=ref(false)
const searching=ref(ranked)
let handoff=false
const report=ref(false)
const canShowReport=computed(()=>directorTournament.value?.visibility==='public' &&
  directorTournament.value.registrationVisibility==='public' && round.value?.status==='completed' &&
  (!!round.value.standings?.length || round.value.stage==='elimination'))
function switchBreak(){
  if(report.value) {report.value=false;video.value=true}
  else video.value=!video.value
}
const pending = ref('')
const problem = ref('')
const { scores, summary, players } = useTableInfo()
const byNumber = ref(false)
const remaining = ref(0)
const previous = ref('')
const automatic = computed(() => {
  if (ranked || directorTarget.value || pending.value || !online.value || error.value ||
      round.value?.status!=='running' || round.value.paused || l12State.leavingRoom ||
      l12State.game || l12State.room) return
  return bestTable(tables.value.filter(m=>m.id!==previous.value), scores.value, byNumber.value)
})
// Refreshes replace table objects every five seconds. Only a new candidate restarts the grace period.
watch(()=>automatic.value?.id, (id,_,cleanup)=>{
  remaining.value=id?8:0
  if (!id) return
  const deadline=performance.now()+8000
  const timer=directorPulse(()=>{
    if (automatic.value?.id!==id) return
    remaining.value=Math.max(0,Math.ceil((deadline-performance.now())/1000))
    if (!remaining.value) {
      timer?.()
      void tick()
    }
  },1000)
  cleanup(()=>timer?.())
},{immediate:true})
const { activeRound, activeTable, options, queuedTable, confirming } = air
const programmeRound=computed(()=>activeRound.value ?? round.value)
const context = computed(() => ranked ? '天梯排位' :
  directorTournament.value?.name + (programmeRound.value ? ' · 第 ' + programmeRound.value.number + ' 轮' : ''))
// The room header arrives before the game snapshot. Never expose a partial admission
// or switch the active match in place, even if a late envelope still has director access.
const binding = ref<{ match:string; room:string }>()
const retired = new Set<string>()
let expectedSeats = '', generation = 0
const validRoom = computed(() => {
  const room = l12State.room
  if (!room?.roomCode || !room.started || room.yourPlayerIndex!=null || !pending.value) return false
  if (ranked) return room.options?.matchModeId==='ranked' && room.options.spectating==='public'
    && !room.tournamentId && !room.tournamentMatchId
  const target=activeTable.value
  // An older round may finish an existing programme, never admit a new viewer.
  if(activeRound.value?.id!==round.value?.id &&
      (!binding.value || (target?.status!=='completed' && l12State.game?.phase!=='GameOver'))) return false
  return !!target && target.id===pending.value && room.tournamentId===eventId
    && room.tournamentMatchId===pending.value && (!target.roomCode || target.roomCode===room.roomCode)
    && target.playerAAccountId!==owner && target.playerBAccountId!==owner
})
const candidate = computed(() => {
  const g=l12State.game
  if (!online.value || !validRoom.value || !g?.matchId || g.roomCode!==l12State.room?.roomCode
    || l12State.leavingRoom || !l12State.spectating || !l12State.director) return null
  if (ranked ? !!(g.tournamentId || g.tournamentMatchId) :
    g.tournamentId!==eventId || g.tournamentMatchId!==pending.value) return null
  return g
})
const game = computed(() => {
  const g=candidate.value, active=binding.value
  return g && active && g.matchId===active.match && g.roomCode===active.room ? g : null
})
const label = computed(() => problem.value || error.value || (pending.value ? '正在接入对局' :
  ranked ? '天梯排位 · 等待对局' : selected.value ? '第 ' + selected.value.table + ' 桌备播中' :
    automatic.value ? remaining.value+' 秒后转播第 '+automatic.value.table+' 桌' :
    report.value ? '轮间战报' : video.value ? '赛事场间' : '赛事选桌'))
const mode=computed<BreakMode>(()=>ranked ? searching.value?'search':'ranked':
  report.value && canShowReport.value?'report':video.value?'video':'tables')
const signal = new AbortController()
let timer: (() => void) | undefined
let sent = 0, busy = false
function release(detached=false,keepNext=false) {
  const requested=!!pending.value
  pending.value = ''
  binding.value = undefined
  expectedSeats = ''
  air.release(keepNext)
  if (detached || l12State.leavingRoom || l12State.room?.yourPlayerIndex!=null) return
  // Leave only observations or a join still in flight. A real player seat is never ours to close.
  if (l12State.spectating || l12State.room?.yourPlayerIndex===null
    || (requested && !l12State.game && !l12State.room)) leaveRoom()
}
function exit() {
  signal.abort()
  release()
  directorRanked.value = false
  stopDirectorTournament()
}
function finish(detached=false) {
  if (!pending.value) return
  if (ranked && binding.value) retired.add(binding.value.match)
  if(ranked) {
    searching.value=true
    handoff=true
  }
  previous.value = pending.value
  if (!ranked) {
    handoff=!!queuedTable.value
    void air.advance()
  }
  release(detached,true)
  if (!ranked) {
    video.value = round.value?.status === 'completed' && directorTournament.value?.status === 'running'
  }
}
function idle() {
  return authorized.value && !signal.signal.aborted && !confirming.value &&
    !l12State.leavingRoom && !l12State.game && !l12State.room && !pending.value
}
async function tick() {
  if (!authorized.value) { exit(); return }
  if (busy || signal.signal.aborted) return
  if (pending.value && !binding.value && online.value && Date.now()-sent > 10000) {
    release()
    searching.value=false
    problem.value = '接入超时，正在重试'
    return
  }
  if (!idle() && online.value) return
  busy = true
  try {
    if (!online.value) await connect()
    if (!idle() || !online.value) return
    problem.value = ''
    if (ranked) {
      const request=generation
      const room = await bestRankedDirectorRoom(signal.signal)
      if(request!==generation || !idle() || !online.value) return
      if(!room) {searching.value=false;return}
      expectedSeats = rankedSeats(room.players)
      sent = Date.now()
      pending.value = 'ranked'
      spectatePublicRoom(room.ticket, true)
    } else if (directorTournament.value) {
      const next = ready.value ? selected.value : remaining.value===0 ? automatic.value : undefined
      if (!next) return
      sent = Date.now()
      air.request(next)
      pending.value = next.id
      spectateTournamentMatch(directorTournament.value.id, pending.value, true)
    }
  } catch {
    searching.value=false
    problem.value = '正在重试连接'
  } finally { busy = false }
}
function stage(id:string) {
  if (pending.value || (id && !tables.value.some(m=>m.id===id))) return
  air.select('')
  directorTarget.value = id
  if (id) void tick()
}
watch([canShowReport,()=>round.value?.id,()=>!!game.value,()=>directorTournament.value?.status],([ok,,playing])=>{
  report.value=!!ok && !playing
},{immediate:true})
watch(report,(show,_,cleanup)=>{
  if(!show || directorTournament.value?.status==='completed') return
  const timer=window.setTimeout(()=>{report.value=false},14000)
  cleanup(()=>clearTimeout(timer))
})
watch(authorized, ok => { if (!ok) exit() })
watch(ready, ok => { if (ok) void tick() })
watch(() => round.value?.id, () => { previous.value = ''; directorTarget.value = ''; video.value = false })
watch(() => round.value?.status, state => {
  if (state === 'completed') video.value = directorTournament.value?.status === 'running'
  else if (state === 'running') video.value = false
})
watch(() => directorTournament.value?.status, state => {
  if (state === 'completed' || state === 'canceled') { video.value = false; directorTarget.value = '' }
})
watch(selected, match => {
  if (!pending.value && (!match || match.status === 'completed')) directorTarget.value = ''
})
// net.ts marks the connection online after the recovery snapshot. If the server
// dropped our seat, reapply the selection rather than treating it as a completed game.
watch([online, () => l12State.room, () => l12State.game, () => l12State.leavingRoom,
  validRoom, candidate, () => l12State.game?.matchId, () => l12State.room?.roomCode,
  () => l12State.spectating, () => l12State.director], ([connected],[wasOnline]) => {
  if (signal.signal.aborted) return
  if (!connected) { generation++; return }
  if (l12State.leavingRoom) return
  if (!wasOnline) {
    if (!ranked) void refresh()
    if (!l12State.room && !l12State.game) {
      release(true)
      void tick()
      return
    }
  }
  if (!pending.value) {
    if (l12State.spectating || l12State.room?.yourPlayerIndex===null) release()
    return
  }
  if (binding.value && !l12State.game && !l12State.room) {
    finish(true)
    return
  }
  const g = candidate.value
  if (binding.value && game.value) return
  if (!binding.value && !l12State.game && (!l12State.room || validRoom.value)) return
  if (!binding.value && g && Date.now()-sent<=10000 && g.phase!=='GameOver'
    && (!ranked || (!retired.has(g.matchId) && rankedSeats(g.players)===expectedSeats))) {
    binding.value = { match:g.matchId, room:g.roomCode }
    problem.value = ''
    return
  }
  searching.value=false
  problem.value = '对局已变化，正在重新选桌'
  release()
  if (!ranked) void refresh()
})
// A second directory request would revoke the first ticket. Wait for roomLeft,
// then dispatch exactly one fresh query, independent of the background poll.
watch(()=>idle() && online.value,ok=>{
  if(!ok || !handoff) return
  handoff=false
  void tick()
},{flush:'post'})
onMounted(() => {
  timer = directorPulse(tick, 4500)
  document.addEventListener('visibilitychange', tick)
  void tick()
})
onBeforeUnmount(() => {
  signal.abort()
  timer?.()
  document.removeEventListener('visibilitychange', tick)
  release()
})
</script>

<template>
  <DirectorStage v-if="authorized" :game="game" :online="online" series :mode="mode" :context="context" :break-label="label" @ended="finish" @exit="exit">
    <template #break="{ clean }">
      <div class="interval">
        <Transition name="switch" mode="out-in">
          <DirectorRoundReport v-if="report && canShowReport"/>
          <DirectorTables v-else :clean="clean || !!pending" @select="stage($event.id)" @refresh="refresh" @exit="video=true"/>
        </Transition>
      </div>
    </template>
    <template #tools>
      <button v-if="!ranked && directorTarget && !pending" @click="stage('')">取消备播</button>
      <button v-if="!ranked && !directorTarget" @click="byNumber=!byNumber">{{ byNumber?'桌号优先':'胜率优先' }}</button>
      <button v-if="canShowReport && !report" @click="report=true">轮间战报</button>
      <button v-if="!ranked" @click="switchBreak">{{ !report && video?'查看对阵':'场间视频' }}</button>
    </template>
    <template #queue>
      <div class="next-desk" v-if="!ranked && game && round && options.length">
        <label>预选下一桌 · 第 {{ round.number }} 轮
        <select aria-label="预选下一桌" :value="queuedTable?.id ?? ''"
          :disabled="!!error" @change="air.select(($event.target as HTMLSelectElement).value)">
          <option value="">本局结束后自动选桌</option>
          <option v-for="m in options" :key="m.id" :value="m.id" :title="summary(m)">
            第 {{ m.table }} 桌 · {{ m.paused || round.paused ? '暂停' : m.status==='running'?'进行中':'待开赛' }} · {{ m.playerAName }} 对 {{ m.playerBName }}
          </option>
        </select>
        </label>
        <template v-if="queuedTable">
          <div v-for="(p,i) in players(queuedTable)" :key="i" class="next-seat" :title="[p.name,p.rank,p.master,p.record].join(' · ')">
            <b>{{ p.name }}</b><span>{{ p.rank }}</span><span>{{ p.master }}</span><strong>{{ p.record }}</strong>
          </div>
        </template>
        <small v-else>仅在本桌赛果播出后切换，接入前将重新核对选手。</small>
      </div>
    </template>
    <template #controls="{ onAir }">
      <strong>{{ context }}</strong>
      <template v-if="!onAir && !game">
        <template v-if="!ranked">
          <select aria-label="备播桌号" :value="directorTarget" :disabled="!!pending || !!error"
            @change="stage(($event.target as HTMLSelectElement).value)">
            <option value="">自动选桌</option>
            <option v-for="m in tables" :key="m.id" :value="m.id">
              第 {{ m.table }} 桌 · {{ summary(m) }} · {{ m.status==='running'?'进行中':'待开赛' }}
            </option>
          </select>
          <button v-if="!directorTarget" @click="byNumber=!byNumber">{{ byNumber?'桌号优先':'胜率优先' }}</button>
          <button v-if="canShowReport && !report" @click="report=true">轮间战报</button>
          <button @click="switchBreak">{{ !report && video?'展示对阵':'场间视频' }}</button>
        </template>
      </template>
      <button @click="exit">退出连播</button>
    </template>
  </DirectorStage>
</template>
<style scoped>
.interval{min-height:0;position:relative;width:100%;height:100%;overflow:hidden}
.switch-enter-active,.switch-leave-active{transition:opacity .26s ease-in-out}
.switch-enter-from,.switch-leave-to{opacity:0}
@media(prefers-reduced-motion:reduce){.switch-enter-active,.switch-leave-active{transition:none}}
</style>
