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
import type { DirectorMediaHealth } from './directorMedia'
import DirectorPlaylist from './DirectorPlaylist.vue'
import { useDirectorPlaylist } from './directorPlaylist'
import DirectorTables from './DirectorTables.vue'
import DirectorIntermission from './DirectorIntermission.vue'

const ranked = directorRanked.value
const owner = platformState.account?.id
const eventId = directorTournament.value?.id
const { wide } = useDirectorAccess()
const { round, selected, tables, error, refresh, ready, allowed } = useDirectorTournament()
const authorized = computed(() => !!owner && platformState.account?.id === owner && authState.verified
  && !platformState.account?.disabled && !platformState.account?.deleted
  && (ranked ? directorRanked.value && wide.value && isAdmin.value : allowed.value && directorTournament.value?.id === eventId)
  && !['authentication','superseded'].includes(l12State.connectionIssue))
const online = computed(() => authorized.value && l12State.status === 'online' && l12State.connectionIssue === 'none')
const muted = ref(false)
const video = ref(ranked)
const player=ref<InstanceType<typeof DirectorIntermission>>()
const {list,current,next,queued,advance,save}=useDirectorPlaylist(owner??'',()=>!!player.value)
const cycle=ref(0)
function advanceClip(){
  advance()
  cycle.value++
}
const media=ref<DirectorMediaHealth>()
const volume=ref(.85)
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
const { scores, summary } = useTableInfo()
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
const context = computed(() => ranked ? '天梯排位' :
  directorTournament.value?.name + (round.value ? ' · 第 ' + round.value.number + ' 轮' : ''))
// The room header arrives before the game snapshot. Never expose a partial admission
// or switch the active match in place, even if a late envelope still has director access.
const binding = ref<{ match:string; room:string }>()
const retired = new Set<string>()
let expectedSeats = '', requestRound = '', generation = 0
const table = computed(() => round.value?.matches.find(m=>m.id===pending.value))
const validRoom = computed(() => {
  const room = l12State.room
  if (!room?.roomCode || !room.started || room.yourPlayerIndex!=null || !pending.value) return false
  if (ranked) return room.options?.matchModeId==='ranked' && room.options.spectating==='public'
    && !room.tournamentId && !room.tournamentMatchId
  const target=table.value
  return !!target && round.value?.id===requestRound && room.tournamentId===eventId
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
const signal = new AbortController()
let timer: (() => void) | undefined
let sent = 0, busy = false
function release(detached=false) {
  const requested=!!pending.value
  pending.value = ''
  binding.value = undefined
  expectedSeats = ''
  requestRound = ''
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
  previous.value = pending.value
  release(detached)
  if (!ranked) {
    directorTarget.value = ''
    video.value = round.value?.status === 'completed' && directorTournament.value?.status === 'running'
    void refresh()
  }
}
function idle() {
  return authorized.value && !signal.signal.aborted &&
    !l12State.leavingRoom && !l12State.game && !l12State.room && !pending.value
}
async function tick() {
  if (!authorized.value) { exit(); return }
  if (busy || signal.signal.aborted) return
  if (pending.value && !binding.value && online.value && Date.now()-sent > 10000) {
    release()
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
      if (!room || request!==generation || !idle() || !online.value) return
      expectedSeats = rankedSeats(room.players)
      sent = Date.now()
      pending.value = 'ranked'
      spectatePublicRoom(room.ticket, true)
    } else if (directorTournament.value) {
      const next = ready.value ? selected.value : remaining.value===0 ? automatic.value : undefined
      if (!next) return
      sent = Date.now()
      requestRound = round.value!.id
      pending.value = next.id
      spectateTournamentMatch(directorTournament.value.id, pending.value, true)
    }
  } catch {
    problem.value = '正在重试连接'
  } finally { busy = false }
}
function stage(id:string) {
  if (pending.value || (id && !tables.value.some(m=>m.id===id))) return
  directorTarget.value = id
  if (id) void tick()
}
watch([canShowReport,()=>round.value?.id,()=>!!game.value],([ok,,playing])=>{
  report.value=!!ok && !playing
},{immediate:true})
watch(report,(show,_,cleanup)=>{
  if(!show || directorTournament.value?.status==='completed') return
  const timer=window.setTimeout(()=>{report.value=false},14000)
  cleanup(()=>clearTimeout(timer))
})
watch(player,element=>{
  if(!element) {
    media.value=undefined
    if(queued.value || (current.value && !list.value.includes(current.value))) advance()
  }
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
  problem.value = '对局已变化，正在重新选桌'
  release()
  if (!ranked) void refresh()
})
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
  <DirectorStage v-if="authorized" :game="game" :online="online" series :break-label="label" @ended="finish" @exit="exit">
    <template #break="{ clean }">
      <div class="interval">
        <Transition name="switch" mode="out-in">
          <DirectorRoundReport v-if="report && canShowReport"/>
          <DirectorIntermission v-else-if="video && current" :key="cycle" ref="player" :clip="current" :next="next" @advance="advanceClip" v-model:volume="volume" @health="media=$event" v-model:muted="muted" :context="context" :clean="clean" />
          <div v-else-if="video" class="video-wait"><strong>十二军团</strong>{{ context }}<small>场间休息</small></div>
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
    <template #controls="{ onAir }">
      <strong>{{ context }}</strong>
      <DirectorPlaylist :list="list" :current="current" :next="next" :queued="queued" :playing="!!player" :save="save"/>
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
        <template v-if="video && !report && current">
          <span v-if="media" role="status">{{ media.title }} · {{ media.label }}</span>
          <button v-if="media?.status==='blocked'" @click="player?.resume()">恢复播放</button>
          <button @click="player?.reload()">重载</button>
          <button @click="advanceClip">{{ next?'切至下一条':'结束播放' }}</button>
          <button @click="muted=!muted">{{ media?.source==='direct'?(muted?'开启声音':'静音'):(muted?'有声重播':'静音重播') }}</button>
          <input v-if="media?.source==='direct'" v-model.number="volume" type="range" min="0" max="1" step=".05" aria-label="场间音量">
        </template>
      </template>
      <button @click="exit">退出连播</button>
    </template>
  </DirectorStage>
</template>
<style scoped>
.video-wait{display:grid;place-content:center;text-align:center;gap:1em;background:radial-gradient(ellipse,#18323b,#080c10);height:100%;color:#f6edda;font-size:min(2.1vw,3.7vh)}
.video-wait strong{font-size:1.8em;color:#e8c981}
.interval{min-height:0;position:relative;width:100%;height:100%;overflow:hidden}
.switch-enter-active,.switch-leave-active{transition:opacity .26s ease-in-out}
.switch-enter-from,.switch-leave-to{opacity:0}
@media(prefers-reduced-motion:reduce){.switch-enter-active,.switch-leave-active{transition:none}}
</style>
