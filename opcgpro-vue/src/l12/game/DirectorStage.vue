<script setup lang="ts">
import './DirectorSurfaces.css'
import { directorPulse } from './directorPulse'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { GameState } from '../types'
import { audioPreferences } from '../audioPreferences'
import { useDirectorAccess } from '../directorAccess'
import { finalCaption } from './useDirectorStory'
import DirectorBoard from './DirectorBoard.vue'
import DirectorSlate from './DirectorSlate.vue'
import { safeDirectorView, useDirectorReplay } from './useDirectorReplay'
import DirectorConsole from './DirectorConsole.vue'
import { useDirectorStudio, type DirectorDetail } from './useDirectorStudio'
import DirectorStandby from './DirectorStandby.vue'
import DirectorRankings from './DirectorRankings.vue'
import DirectorIntermission from './DirectorIntermission.vue'
import DirectorPlaylist from './DirectorPlaylist.vue'
import { useDirectorBreak, type BreakMode } from './useDirectorBreak'
import { useDirectorAudio, type DirectorAudioScene } from './useDirectorAudio'
import { directorMix } from './directorMix'
const props=defineProps<{ game: GameState|null; online:boolean; series?:boolean; breakLabel?:string; mode?:BreakMode; context?:string }>()
const emit=defineEmits<{exit:[]; ended:[]}>()
const {wide}=useDirectorAccess()
const {target,locked,blocked,open,close,delay,waiting,game,epoch,firstDue}=useDirectorStudio(()=>props.game,()=>wide.value && props.online)
const board=ref<InstanceType<typeof DirectorBoard>>()
const auto=ref(true)
const emergency=ref(false)
const clean=ref(false)
const program=computed(()=>game.value ? safeDirectorView(game.value) : null)
const ending=computed(()=>program.value?.phase==='GameOver'?finalCaption(program.value):'')
const {replay,canPlay,canPlay20,hasAttack,markedReady,play,stop,mark}=useDirectorReplay(program,epoch)
const display=computed(()=>program.value ? replay.value??program.value : null)
const slate=ref<'intro'|'result'>()
const quiet=ref(0)
const clock=ref(performance.now())
watch(firstDue,()=>{clock.value=performance.now()})
const seconds=computed(()=>waiting.value?Math.max(0,Math.ceil((firstDue.value-clock.value)/1000)):0)
const {player,media,cycle,muted,current,next,list,queued,save,available,filler,advanceClip,showVideo,complete,showRankings}=
  useDirectorBreak(()=>props.mode,()=>wide.value && props.online && !emergency.value && !display.value,waiting,delay,seconds)
const volume=computed({get:()=>directorMix.video/100,set:v=>{directorMix.video=Math.round(v*100)}})
const context=computed(()=>props.context || '赛事直播')
const scene=computed<DirectorAudioScene>(()=>{
  if(emergency.value || !wide.value || !props.online) return 'off'
  if(!display.value) return filler.value==='schedule'?'standby':filler.value
  if(replay.value) return 'replay'
  if(slate.value) return slate.value
  return display.value.phase==='DisasterPreparation'?'draft':'play'
})
useDirectorAudio(()=>scene.value,()=>display.value,()=>!!replay.value,()=>epoch.value)
const sceneKey=computed(()=>[epoch.value,scene.value,display.value?.matchId,
  filler.value==='schedule'?props.mode:'',scene.value==='video'?cycle.value:''].join('/'))
let lastChange=performance.now()
let pulse: (() => void) | undefined
watch([()=>program.value?.matchId,()=>program.value?.revision],()=>{
  lastChange=performance.now()
  quiet.value=0
})
onMounted(()=>{
  pulse=directorPulse(()=>{ clock.value=performance.now();quiet.value=Math.floor((performance.now()-lastChange)/1000) },1000)
})
onBeforeUnmount(()=>pulse?.())
const status=computed(()=>emergency.value?'应急垫片 · 已静音':!props.online?'等待恢复连接':waiting.value?'延时准备中 · 剩余 '+seconds.value+' 秒':
  replay.value?'精彩回放':slate.value==='intro'?'即将开赛':slate.value==='result'?'本局赛果':
  !program.value?props.breakLabel||'等待对局':board.value?.draft?'天灾禁选':
  program.value.phase==='GameOver'?'本局结束':'战场')
const output=computed(()=>scene.value==='video'?current.value?.title||'场间视频':scene.value==='rankings'?'天梯排位 · 排行榜':replay.value||slate.value?status.value:board.value?.output || status.value)
const hands=computed(()=>board.value?.hands ?? [false,false])
function clear(){
  slate.value=undefined
  stop()
  board.value?.closePanels()
}
function showIntro(){
  if (!program.value || board.value?.draft || program.value.phase==='GameOver') return
  clear()
  slate.value='intro'
}
function roll(kind:Parameters<typeof play>[0]){
  clear()
  play(kind)
}
function take(detail:DirectorDetail,side?:number){
  if (!program.value || replay.value || slate.value || !board.value?.live) return
  clear()
  board.value.inspect(detail,side)
}
function standby(active:boolean){
  if(active===emergency.value) return
  clear()
  emergency.value=active
}
function launch(){
  if(!target.value && !emergency.value) board.value?.closePanels()
  open()
  if(locked.value) clean.value=true
}
function key(e:KeyboardEvent) {
  if (e.code==='F8' && !e.repeat && !e.ctrlKey && !e.metaKey && !e.altKey) {
    e.preventDefault()
    e.stopImmediatePropagation()
    if(!e.shiftKey) standby(true)
    else if(!target.value) standby(false)
    return
  }
  if(emergency.value && e.code!=='KeyC') return
  if(e.defaultPrevented||e.ctrlKey||e.metaKey||e.altKey||e.shiftKey||e.repeat||e.isComposing) return
  if(e.code==='Escape' && (slate.value||replay.value)){ clear();e.preventDefault();return }
  if(e.code==='KeyC') { launch(); e.preventDefault() }
  if(e.code==='Escape' && locked.value) clear()
  if(e.code==='KeyF' && !target.value && (locked.value || !program.value || !!slate.value)) {
    e.preventDefault()
    e.stopImmediatePropagation()
    if(locked.value) { locked.value=false; clean.value=false }
    else clean.value=!clean.value
  }
}
watch(target,()=>{stop();board.value?.closePanels()})
watch(epoch,clear)
watch(wide,ok=>{if(!ok){close();emit('exit')}},{immediate:true})
watch(()=>program.value?.matchId,id=>{
  slate.value=undefined
  if(id && ['Initiative','Mulligan'].includes(program.value?.phase??'')) slate.value='intro'
},{immediate:true})
watch(slate,(mode,_,cleanup)=>{
  if (mode!=='intro') return
  const id=window.setTimeout(()=>{slate.value=undefined},5500)
  cleanup(()=>clearTimeout(id))
},{immediate:true})
watch(()=>program.value?.phase,(phase,prior)=>{
  if(prior==='DisasterPreparation' && (phase==='Mulligan' || phase==='Initiative')) slate.value='intro'
  if (phase==='DisasterPreparation' || phase==='GameOver' || phase==='Main') slate.value=undefined
  if (phase==='GameOver') stop()
})
watch([()=>program.value?.matchId,()=>program.value?.phase,()=>!!replay.value,emergency],([id,phase,playing,held],_,cleanup)=>{
  if(!id || phase!=='GameOver' || playing || held) return
  const extra=ending.value?2000:0
  const reveal=window.setTimeout(()=>{ slate.value='result' },1300+extra)
  const finish=props.series ? window.setTimeout(()=>emit('ended'),9600+extra) : undefined
  cleanup(()=>{clearTimeout(reveal);clearTimeout(finish)})
},{immediate:true})
onMounted(()=>window.addEventListener('keydown',key,true))
onBeforeUnmount(()=>window.removeEventListener('keydown',key,true))
</script>
<template>
  <!-- Unmount the whole board (including teleported effects) before the next programme. -->
  <div v-if="emergency" class="holding emergency">
    <div class="screen clean"><DirectorStandby :label="context+' · 稍后继续'" /></div>
  </div>
  <DirectorSlate v-else-if="program && slate && !replay" :key="sceneKey" :delayed="delay>0" :game="program" :result="slate==='result'" @click="clear"/>
  <DirectorBoard v-else-if="display" ref="board" :key="sceneKey" :game="display" online :locked="locked || !!replay"
    :ending="replay?'':ending" @emergency="standby(true)" v-model:clean="clean" v-model:auto="auto" @studio="launch" @exit="emit('exit')" />
  <div v-else-if="wide" class="holding">
    <div class="screen" :class="{clean}">
      <div class="programme" :class="{standby:waiting || !online}" :data-scene="scene">
        <DirectorRankings v-if="scene==='rankings'" :label="context" :delay="delay" :seconds="seconds" @complete="complete"/>
        <DirectorIntermission v-else-if="scene==='video' && current" :key="cycle" ref="player" :clip="current" :next="next"
          @advance="advanceClip" v-model:volume="volume" @health="media=$event" v-model:muted="muted" :context="context" :clean="clean" />
        <slot v-else-if="filler==='schedule'" name="break" :clean="clean" />
        <DirectorStandby v-else class="video-wait" :label="context" />
      </div>
      <div v-if="!clean" class="break-tools">
        <b>{{ waiting ? context : status }}</b>
        <slot name="tools" />
        <button @click="launch">控制台 C</button>
        <button @click="clean=true">净画面 F</button>
        <button title="Shift + F8 恢复播出" @click="standby(true)">应急 F8</button>
        <button @click="emit('exit')">退出导播</button>
      </div>
    </div>
  </div>
  <button v-if="replay" class="replay" @click="clear">精彩回放　REPLAY</button>
  <div v-if="!emergency && online && audioPreferences.animation!=='off'" :key="sceneKey" class="handover" />
  <button v-if="blocked && !clean && !locked && !emergency" class="blocked" @click="blocked=false">控制台打开失败，请检查弹窗权限和网络后按 C 重试　×</button>
  <Teleport v-if="target" :to="target">
    <DirectorConsole :key="epoch" :emergency="emergency" @emergency="standby(!emergency)" :game="program" :host="target" :status="status" :hands="hands" :auto="auto" :delay="delay"
      :disabled="emergency || !board?.live || !!slate || !!replay" :output="output" @take="take" @clear="clear" @auto="auto=!auto"
      @delay="clear(); delay=$event" @hand="!slate && !replay && program && board?.toggleHand($event)" @close="close">
      <template #default>
        <template v-if="emergency"><strong>节目已静音，请确认信号后恢复播出。</strong>
          <span role="status">{{ !online?'连接中断':program?'第 '+program.round+' 回合 · '+quiet+' 秒前更新':waiting?'延时准备中':'场间待播' }}</span></template>
        <template v-else>
        <template v-if="program">
          <slot name="queue" />
          <span v-if="quiet>=45 && program.phase!=='GameOver'" role="status">已 {{ quiet }} 秒无对局更新</span>
          <button v-if="replay || slate" class="reset" @click="clear">返回现场</button>
          <template v-if="!replay && !board?.draft">
            <button v-if="program.phase!=='GameOver'" @click="showIntro">即将开赛</button>
            <button v-else @click="slate='result'">赛果</button>
            <button :disabled="!canPlay" @click="roll(10)">回放 10 秒</button>
            <button :disabled="!canPlay20" @click="roll(20)">回放 20 秒</button>
            <button :disabled="!hasAttack" @click="roll('attack')">战斗回放</button>
            <button :disabled="!canPlay" @click="mark">标记前 10 秒</button>
            <button :disabled="!markedReady" @click="roll('mark')">播放标记</button>
          </template>
        </template>
        <DirectorPlaylist :list="list" :current="current" :next="next" :queued="queued" :playing="!!player" :save="save"/>
        <template v-if="!program && online">
          <button v-if="mode==='ranked' && filler==='video'" @click="showRankings">切至排行榜</button>
          <button v-if="filler!=='video' && filler!=='schedule' && available && (mode==='ranked' || mode==='video' || waiting)" @click="showVideo">播放场间视频</button>
          <template v-if="player">
            <span v-if="media" role="status">{{ media.title }} · {{ media.label }}</span>
            <button v-if="media?.status==='blocked' || media?.status==='buffering'" @click="player?.resume()">恢复播放</button>
            <button @click="player?.reload()">重载</button>
            <button @click="advanceClip()">{{ next?'切至下一条':'结束播放' }}</button>
            <button @click="muted=!muted">{{ media?.source==='direct'?(muted?'开启声音':'静音'):(muted?'有声重播':'静音重播') }}</button>
          </template>
        </template>
        <slot v-if="series" name="controls" :on-air="!!program" />
        </template>
      </template>
    </DirectorConsole>
  </Teleport>
</template>
<style scoped>
/* Program source only. A 16:9 screen can be letterboxed in either direction. */
@supports not (width: 1cqw) {
  .holding,.director,.slate {
    --dir-cqw:min(1vw,1.77777778vh);
    --dir-cqh:min(.5625vw,1vh);
  }
}
@supports not (height: 1dvh) {
  .holding,.director,.slate,.replay { --dir-dvh:1vh }
}
.handover{position:fixed;inset:0;background:#091014;z-index:1100;pointer-events:none;animation:handover .42s ease-out both}
@keyframes handover{from{opacity:.97}to{opacity:0}}
@media(prefers-reduced-motion:reduce){.handover{display:none}}
.replay{position:fixed;top:calc(50% - min(28.125vw,50dvh) + .9vw);left:calc(50% - min(28vw,49.78dvh) + 1vw);z-index:1101;background:#931d2a;color:white;letter-spacing:.12em;border:1px solid #ffaf98;font-size:min(1.32vw,2.35dvh);padding:1vw;cursor:pointer}
.holding{position:fixed;inset:0;z-index:620;display:grid;place-items:center;background:black;color:#f7eddc}
.holding.emergency{z-index:1200}
.screen{width:min(100vw,calc(100dvh * 16/9));aspect-ratio:16/9;display:grid;grid-template-rows:minmax(0,1fr) 48px;position:relative;overflow:hidden;background:#0e1419}
.screen.clean{grid-template-rows:minmax(0,1fr);cursor:none}
.break-tools{display:flex;align-items:center;gap:10px;padding:0 18px;background:#121c23}
.break-tools b{color:#e5c878;margin-right:auto}
.break-tools button,.blocked{padding:6px 14px;color:#f4efdb;border:1px solid #52616a;background:#1b272e;cursor:pointer}
.programme{position:relative;min-height:0;overflow:hidden;isolation:isolate;height:100%}
.blocked{position:fixed;left:50%;top:10%;transform:translateX(-50%);z-index:700}
</style>
