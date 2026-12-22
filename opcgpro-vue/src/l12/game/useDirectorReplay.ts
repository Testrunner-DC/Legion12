import { computed, onBeforeUnmount, ref, shallowRef, watch, type ComputedRef, type Ref } from 'vue'
import type { Card, GameState } from '../types'
import { graveReturn } from './useDirectorTransfers'
import { isAttack } from './useDirectorStory'

type Frame = { at:number; state:GameState; attack:boolean }
type Clip = 10 | 20 | 'attack' | 'mark'

// A privileged snapshot can contain both hands. Before any cue, log, console take or
// replay sees the event, strip private faces and associated free text together.
function back(card:Card) {
  return {instanceId:card.instanceId,cardId:'hidden-card',name:'未公开',hidden:true,tapped:card.tapped} as Card
}
export function safeDirectorView(g:GameState):GameState {
  const privateIds=new Set(g.players.flatMap(p=>p.hand?.map(c=>c.instanceId)??[]))
  // Prompt events often carry only free text, with no cards or hidden flag.
  const recentEvents=g.recentEvents?.filter(e=>e.type!=='prompt' && e.type!=='prompt-resolved'
    && !e.type.startsWith('private-') && e.type!=='disaster-selected').map(e=>{
    // The public graveyard reveal is the only source for a recovered face.
    // Keep a non-identifying route even if the destination hand is private.
    if(graveReturn(e)) return {sequence:e.sequence,type:e.type,playerIndex:e.playerIndex,
      originZone:'graveyard',text:'从墓地加入手牌',cards:e.cards?.slice(0,1).map(c=>
        c.hidden || c.cardId==='hidden-card' || (e.type!=='reveal' || !/公开|展示/.test(e.text))?back(c):c)}
    const concealed=e.type==='draw' || e.type==='counter-set'
    const secret=(c:Card)=>concealed || c.hidden || c.cardId==='hidden-card' || privateIds.has(c.instanceId)
    if(!concealed && !e.cards?.some(secret)) return e
    return {sequence:e.sequence,type:e.type,playerIndex:e.playerIndex,
      text:e.type==='draw'?'抽牌':e.type==='counter-set'?'盖伏':'对局进行中',
      cards:e.cards?.map(c=>secret(c)?back(c):c)}
  })
  return {...g,recentEvents,lastAction:null,prompts:[],waitingPrompt:null,effectStack:[],
    chosenDisasters:undefined,sessionDisasters:undefined}
}

// Only retain delayed, already broadcastable state. Never record a director's private hand view.
function snapshot(g:GameState):GameState {
  const {matchId,revision,activePlayer,firstPlayer,phase,round,turnSerial,disasterMode,disasterValue,
    activeDisaster,pendingDefense,winner,winnerReason,directorTable,tournamentCode,you}=g
  return JSON.parse(JSON.stringify({
    matchId,revision,activePlayer,firstPlayer,phase,round,turnSerial,disasterMode,disasterValue,you,
    activeDisaster:activeDisaster?.hidden?null:activeDisaster,pendingDefense,winner,winnerReason,directorTable,tournamentCode,
    recentEvents:(g.recentEvents??[]).slice(-32),
    players:g.players.map(p=>({
      playerIndex:p.playerIndex,name:p.name,faction:p.faction,master:p.master,
      field:p.field.map(row=>row.map(c=>c?.hidden?back(c):c)),morale:p.morale,relic:p.relic,extraRelics:p.extraRelics,temporaryMorale:p.temporaryMorale,
      specialZones:p.specialZones && {
        nezha:p.specialZones.nezha?.revealed ? p.specialZones.nezha : p.specialZones.nezha && {
          attached:p.specialZones.nezha.attached, revealed:false
        },
        runes:p.specialZones.runes, trialLevel:p.specialZones.trialLevel, trialCapacity:p.specialZones.trialCapacity,
        trials:p.specialZones.trials?.map(c=>({
          hidden:true,trialCompleted:!!c.trialCompleted,trialProgress:c.trialProgress
        })), canopicTrack:p.specialZones.canopicTrack?.filter(c=>!c.hidden),
        canopicProgress:p.specialZones.canopicProgress?.filter(c=>!c.hidden), godPower:[]
      },
      libraryCount:p.libraryCount,handCount:p.handCount,graveyardCount:p.graveyardCount??p.graveyard?.length
    }))
  }))
}
export function useDirectorReplay(source:ComputedRef<GameState|null>, epoch:Ref<number>) {
  const buffer:Frame[]=[]
  const marked=shallowRef<Frame[]>([])
  const replay=shallowRef<GameState>()
  const canPlay=ref(false), canPlay20=ref(false), hasAttack=ref(false)
  const markedReady=computed(()=>marked.value.length>1)
  let timer=0, seq=0, expireShort=0, expireLong=0, expireBattle=0
  function stop(){
    clearTimeout(timer)
    replay.value=undefined
  }
  function reset(){
    stop()
    buffer.length=0
    marked.value=[]
    clearTimeout(expireShort)
    clearTimeout(expireLong)
    clearTimeout(expireBattle)
    canPlay.value=canPlay20.value=hasAttack.value=false
    seq=0
  }
  // Reset and seed the new baseline together, including a table switch at the same revision.
  watch([()=>source.value?.matchId,()=>source.value?.revision,()=>source.value?.phase,epoch],
    ([id,rev,phase,scope],[oldId,oldRev,,oldScope])=>{
      if (!id || scope!==oldScope || id!==oldId || (rev??0)<(oldRev??0) || phase==='DisasterPreparation') reset()
      const g=source.value
      if(!g || !id || phase==='DisasterPreparation') return
      const at=performance.now()
      const attack=buffer.length>0 && !!g.recentEvents?.some(e=>e.sequence>seq && isAttack(e))
      seq=g.recentEvents?.at(-1)?.sequence??seq
      buffer.push({at,state:snapshot(g),attack})
      while(buffer.length>200 || (buffer.length>2 && buffer[1].at<at-30000)) buffer.shift()
      if (buffer.length<2) return
      clearTimeout(expireShort)
      clearTimeout(expireLong)
      canPlay.value=canPlay20.value=true
      expireShort=window.setTimeout(()=>{canPlay.value=false},10000)
      expireLong=window.setTimeout(()=>{canPlay20.value=false},20000)
      if (attack) {
        clearTimeout(expireBattle)
        hasAttack.value=true
        expireBattle=window.setTimeout(()=>{hasAttack.value=false},30000)
      } else if (hasAttack.value && !buffer.some((frame,i)=>i>0 && frame.attack)) hasAttack.value=false
    },{immediate:true})
  function clip(kind:Clip) {
    if (kind==='mark') return marked.value
    if (kind==='attack') {
      let start=buffer.length-1
      while(start>0 && !buffer[start].attack) start--
      if(!start) return []
      const id=buffer[start].state.recentEvents?.slice().reverse().find(isAttack)?.playerCombat?.combatId
      let end=start
      while(end+1<buffer.length && !buffer[end+1].attack && buffer[end+1].at-buffer[start].at<20000) {
        end++
        if(id && buffer[end].state.recentEvents?.some(e=>e.playerCombat?.combatId===id &&
          ['completed','aborted','blocked'].includes(e.playerCombat.outcomeCode??''))) break
      }
      return buffer.slice(start-1,end+1)
    }
    const from=performance.now()-kind*1000
    const index=buffer.findIndex(f=>f.at>=from)
    return index<0?[]:buffer.slice(Math.max(0,index-1))
  }
  function mark(){
    const frames=clip(10)
    if (frames.length>1) marked.value=frames
  }
  function play(kind:Clip){
    const frames=clip(kind)
    if(frames.length<2) return
    stop()
    const gaps=frames.slice(1).map((f,i)=>Math.min(2600,Math.max(300,f.at-frames[i].at)))
    const limit=kind===10 || kind==='mark'?10000:20000
    const speed=Math.min(1,(limit-1600)/gaps.reduce((n,v)=>n+v,0))
    function advance(i:number){
      replay.value=frames[i].state
      const next=frames[i+1]
      if (!next) { timer=window.setTimeout(stop,1600); return }
      // Skip inactivity, retain enough time to see even consecutive snapshots.
      timer=window.setTimeout(()=>advance(i+1),gaps[i]*speed)
    }
    advance(0)
  }
  onBeforeUnmount(reset)
  return { replay,canPlay,canPlay20,hasAttack,markedReady,mark,play,stop }
}
