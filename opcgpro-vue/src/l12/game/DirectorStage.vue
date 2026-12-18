<script setup lang="ts">
import { directorPulse } from './directorPulse'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { GameState } from '../types'
import { audioPreferences } from '../audioPreferences'
import { useDirectorAccess } from '../directorAccess'
import DirectorBoard from './DirectorBoard.vue'
import DirectorSlate from './DirectorSlate.vue'
import { safeDirectorView, useDirectorReplay } from './useDirectorReplay'
import DirectorConsole from './DirectorConsole.vue'
import { useDirectorStudio, type DirectorDetail } from './useDirectorStudio'
const props=defineProps<{ game: GameState|null; online:boolean; series?:boolean; breakLabel?:string }>()
const emit=defineEmits<{exit:[]; ended:[]}>()
const {wide}=useDirectorAccess()
const {target,locked,blocked,open,close,delay,waiting,game,epoch}=useDirectorStudio(()=>props.game,()=>wide.value && props.online)
const board=ref<InstanceType<typeof DirectorBoard>>()
const auto=ref(true)
const clean=ref(false)
const program=computed(()=>game.value ? safeDirectorView(game.value) : null)
const {replay,canPlay,canPlay20,hasAttack,markedReady,play,stop,mark}=useDirectorReplay(program,epoch)
const display=computed(()=>program.value ? replay.value??program.value : null)
const slate=ref<'intro'|'result'>()
const quiet=ref(0)
let lastChange=performance.now()
let pulse: (() => void) | undefined
watch([()=>program.value?.matchId,()=>program.value?.revision],()=>{
  lastChange=performance.now()
  quiet.value=0
})
onMounted(()=>{
  pulse=directorPulse(()=>{ quiet.value=Math.floor((performance.now()-lastChange)/1000) },1000)
})
onBeforeUnmount(()=>pulse?.())
const status=computed(()=>!props.online?'等待恢复连接':waiting.value?'延时准备中 · '+delay.value+' 秒':
  replay.value?'精彩回放':slate.value==='intro'?'即将开赛':slate.value==='result'?'本局赛果':
  !program.value?props.breakLabel||'等待对局':board.value?.draft?'天灾禁选':
  program.value.phase==='GameOver'?'本局结束':'战场')
const output=computed(()=>replay.value||slate.value?status.value:board.value?.output || status.value)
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
function launch(){
  clear()
  open()
  if(locked.value) clean.value=true
}
function key(e:KeyboardEvent) {
  if(e.defaultPrevented||e.ctrlKey||e.metaKey||e.altKey||e.shiftKey||e.repeat||e.isComposing) return
  if(e.code==='Escape' && (slate.value||replay.value)){ clear();e.preventDefault();return }
  if(e.code==='KeyC') { launch(); e.preventDefault() }
  if(e.code==='Escape' && locked.value) clear()
  if(e.code==='KeyF' && !target.value && (locked.value || !program.value)) {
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
watch([()=>program.value?.matchId,()=>program.value?.phase,()=>!!replay.value],([id,phase,playing],_,cleanup)=>{
  if(!id || phase!=='GameOver' || playing) return
  const reveal=window.setTimeout(()=>{ slate.value='result' },1300)
  const finish=props.series ? window.setTimeout(()=>emit('ended'),9600) : undefined
  cleanup(()=>{clearTimeout(reveal);clearTimeout(finish)})
},{immediate:true})
onMounted(()=>window.addEventListener('keydown',key,true))
onBeforeUnmount(()=>window.removeEventListener('keydown',key,true))
</script>
<template>
  <DirectorBoard v-if="display" ref="board" :key="epoch+display.matchId+(replay?'replay':'live')" :game="display" online :locked="locked || !!replay || !!slate"
    v-model:clean="clean" v-model:auto="auto" @studio="launch" @exit="emit('exit')" />
  <div v-else-if="wide" class="holding">
    <div class="screen" :class="{clean}">
      <div v-if="!online||!series||waiting" class="standby" role="status">{{ status }}</div>
      <slot v-else name="break" :clean="clean" />
      <div v-if="!clean" class="break-tools">
        <b>{{ status }}</b>
        <slot name="tools" />
        <button @click="launch">控制台 C</button>
        <button @click="clean=true">净画面 F</button>
        <button @click="emit('exit')">退出导播</button>
      </div>
    </div>
  </div>
  <Transition :key="epoch" name="slate">
    <DirectorSlate v-if="program && slate && !replay" :delayed="delay>0" :game="program" :result="slate==='result'" @click="clear"/>
  </Transition>
  <button v-if="replay" class="replay" @click="clear">精彩回放　REPLAY</button>
  <div v-if="series && online && audioPreferences.animation!=='off'" :key="program?.matchId ?? 'break'" class="handover" />
  <button v-if="blocked" class="blocked" @click="blocked=false">控制台打开失败，请检查弹窗权限和网络后按 C 重试　×</button>
  <Teleport v-if="target" :to="target">
    <DirectorConsole :key="epoch" :game="program" :host="target" :status="status" :hands="hands" :auto="auto" :delay="delay"
      :disabled="!board?.live || !!slate || !!replay" :output="output" @take="take" @clear="clear" @auto="auto=!auto"
      @delay="clear(); delay=$event" @hand="!slate && !replay && program && board?.toggleHand($event)" @close="close">
      <template #default>
        <template v-if="program">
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
        <slot v-if="series" name="controls" :on-air="!!program" />
      </template>
    </DirectorConsole>
  </Teleport>
</template>
<style scoped>
.handover{position:fixed;inset:0;background:#091014;z-index:625;pointer-events:none;animation:handover .42s ease-out both}
@keyframes handover{from{opacity:.97}to{opacity:0}}
@media(prefers-reduced-motion:reduce){.handover{display:none}}
.slate-enter-active,.slate-leave-active{transition:opacity .3s ease}
.slate-enter-from,.slate-leave-to{opacity:0}
.replay{position:fixed;top:calc(50% - min(28.125vw,50dvh) + .9vw);left:calc(50% - min(28vw,49.78dvh) + 1vw);z-index:624;background:#931d2a;color:white;letter-spacing:.12em;border:1px solid #ffaf98;font-size:min(1.32vw,2.35dvh);padding:1vw;cursor:pointer}
.holding{position:fixed;inset:0;z-index:620;display:grid;place-items:center;background:black;color:#f7eddc}
.screen{width:min(100vw,calc(100dvh * 16/9));aspect-ratio:16/9;display:grid;grid-template-rows:minmax(0,1fr) 48px;position:relative;overflow:hidden;background:#0e1419}
.screen.clean{grid-template-rows:minmax(0,1fr);cursor:none}
.break-tools{display:flex;align-items:center;gap:10px;padding:0 18px;background:#121c23}
.break-tools b{color:#e5c878;margin-right:auto}
.break-tools button,.blocked{padding:6px 14px;color:#f4efdb;border:1px solid #52616a;background:#1b272e;cursor:pointer}
.standby{display:grid;place-items:center;background:radial-gradient(ellipse,#1b3139,#090e12);font-size:2vw;letter-spacing:.16em}
.blocked{position:fixed;left:50%;top:10%;transform:translateX(-50%);z-index:700}
</style>
