import { computed, ref, watch, type Ref } from 'vue'
import { platformState } from '../platform'
import type DirectorIntermission from './DirectorIntermission.vue'
import type { DirectorMediaHealth } from './directorMedia'
import { useDirectorPlaylist } from './directorPlaylist'
import { useDirectorRankingsFeed } from './useDirectorRankingsFeed'

export type BreakMode = 'search' | 'ranked' | 'tables' | 'report' | 'video'
export function useDirectorBreak(mode:()=> BreakMode | undefined, active:()=>boolean,
  waiting:Ref<boolean>, delay:Ref<number>, seconds:Ref<number>) {
  const player=ref<InstanceType<typeof DirectorIntermission>>()
  const media=ref<DirectorMediaHealth>()
  const muted=ref(false)
  const playlist=useDirectorPlaylist(platformState.account?.id??'',()=>!!player.value)
  const {list,current,next,advance,queued}=playlist
  const cycle=ref(0)
  const ranked=computed(()=>mode()==='ranked' || mode()==='search')
  useDirectorRankingsFeed(()=>ranked.value)
  const choice=ref<'video'|'rankings'|'standby'>('standby')
  let failed=0
  const exhausted=ref(false)
  const ready=computed(()=>!!current.value && (!!current.value.url || !!current.value.seconds))
  const available=computed(()=>list.value.some(c=>c.url || c.seconds))
  function skipInvalid(){
    for(let i=0;i<list.value.length && !ready.value;i++) advance()
  }
  function showVideo(){
    if(!available.value) return
    if(!player.value) skipInvalid()
    exhausted.value=false
    choice.value='video'
    failed=0
  }
  // Pick once per gap. A countdown tick must never remount the current clip.
  watch([active,mode,waiting,delay],([open,kind,priming,d])=>{
    exhausted.value=false
    if(!open) {choice.value='standby';return}
    if(priming){
      if(d<8) choice.value='standby'
      else if(ranked.value) {
        if(!player.value) choice.value='rankings'
      } else showVideo()
    } else if(kind==='ranked') choice.value='rankings'
    else if(kind==='video') showVideo()
    else choice.value='standby'
  },{immediate:true})
  const filler=computed(()=>{
    if(!active()) return 'standby'
    if(!waiting.value && (mode()==='tables' || mode()==='report')) return 'schedule'
    if(choice.value==='video' && ready.value) return 'video'
    return ranked.value && choice.value!=='standby'?'rankings':'standby'
  })
  function complete(){
    if(exhausted.value || filler.value!=='rankings' || (waiting.value && (delay.value<45 || seconds.value<8))) return
    showVideo()
  }
  function advanceClip(error=false){
    if(filler.value!=='video') return
    failed=error ? failed+1 : 0
    advance()
    skipInvalid()
    cycle.value++
    if(error && failed>=list.value.filter(c=>c.url || c.seconds).length) {
      exhausted.value=true
      choice.value=ranked.value?'rankings':'standby'
    }
  }
  // Retry a failed playlist after a short brand/rankings break, only while
  // still in the same intermission. Operator overrides cancel the retry.
  watch(exhausted,(value,_,cleanup)=>{
    if(!value) return
    const retry=window.setTimeout(()=>{
      if(active() && (!waiting.value || seconds.value>=8)) showVideo()
    },30000)
    cleanup(()=>window.clearTimeout(retry))
  })
  watch(player,element=>{
    if(!element) {
      media.value=undefined
      if(queued.value || (current.value && !list.value.includes(current.value))) advance()
    }
  })
  watch(list,()=>{
    exhausted.value=false
    failed=0
    if(!player.value && active() && (mode()==='video' || (waiting.value && !ranked.value && delay.value>=8))) showVideo()
  })
  return {...playlist, player,media,muted,cycle,available,filler,showVideo,complete,advanceClip,
    showRankings:()=>{exhausted.value=false;choice.value='rankings'}}
}
