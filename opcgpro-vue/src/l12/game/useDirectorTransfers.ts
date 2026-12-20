import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import type { ActionEvent, Card, GameState } from '../types'
import type { Cue } from './useDirectorCues'
import { isCombatDefeatLeaveEvent, leaveMovementDestination } from './visualTransitionProjection'

type Side = 0 | 1
type Kind = 'hand' | 'library' | 'mill' | 'recover' | 'response' | 'spent'
type Face = Pick<Card,'cardId'|'name'|'imageUrl'>
export type Transfer = {
  key:number; side:Side; kind:Kind; cards:(Face|null)[]; count:number
  id?:string; hostile:boolean; reason?:string; outcome?:string; short:boolean
}
type Shield = { key:number; target:string; side:Side }
function face(c?:Card):Face|null {
  return c && !c.hidden && c.cardId && c.cardId!=='hidden-card'
    ? {cardId:c.cardId,name:c.name,imageUrl:c.imageUrl} : null
}

// A recovery may publish both a reveal and a return. Read the public event,
// never the receiving hand, even when the observer has full access.
export function graveReturn(e:ActionEvent){
  return (e.type==='return' || e.type==='reveal') &&
    (e.originZone==='graveyard' || /从墓地|墓地中/.test(e.text)) && /手牌/.test(e.text)
}
function boardCards(g:GameState) {
  const cards=new Set<string>()
  for(const p of g.players) for(const c of [...p.field.flat(),p.relic,...p.extraRelics??[]])
    if(c) cards.add(c.instanceId)
  return cards
}
function isMercenary(e:ActionEvent){
  return e.type==='effect-response' && e.cards?.[0]?.cardId==='S01-0002' && !!face(e.cards[0])
}
function reasonFor(e:ActionEvent,history:ActionEvent[]){
  const key=e.cards?.[0]?.instanceId
  const source=history.find(a=>a.type==='effect-result' && a.playerPresentationFactSequences?.includes(e.sequence))
    ?? history.find(a=>a.sequence===e.causeSequence && a.sequence<e.sequence)
    ?? (e.playerLogGroupId && history.find(a=>a.playerLogGroupId===e.playerLogGroupId && a.sequence<e.sequence &&
        ['play','effect-activation','effect-trigger','effect-response'].includes(a.type)))
  if(source){
    const card=source.cards?.[0]
    if(card && face(card) && card.instanceId!==key &&
       ['play','effect-activation','effect-trigger','effect-response','effect-result','attack'].includes(source.type))
      return {name:card.name,hostile:source.playerIndex!=null && source.playerIndex!==e.playerIndex}
  }
  // Some older effects publish a second public discard describing the cause.
  if(e.type==='discard' && key && face(e.cards?.[0])){
    const detail=history.find(a=>a.type==='discard' && a.playerIndex===e.playerIndex && a.cards?.[0]?.instanceId===key &&
      a.sequence>=e.sequence && a.sequence<=e.sequence+8 && a.text.includes('使对方弃置'))
    if(detail)return {name:detail.text.split('使对方弃置')[0],hostile:true}
  }
}

export function useDirectorTransfers(game:()=>GameState, enabled:()=>boolean, fast:()=>boolean,
    cut:()=>Cue|null, dismiss:()=>void) {
  const shots=ref<(Transfer|null)[]>([null,null])
  const shield=shallowRef<Shield>()
  const changes=ref<{key:number;delta:number}[]>([{key:0,delta:0},{key:0,delta:0}])
  const claimed=shallowRef(new Set<number>())
  // Keep the movement cursor monotonic. Only this board's flight layer omits
  // the shots that the director has actually taken over.
  const flightEvents=computed(()=> (game().recentEvents??[]).map(e=>claimed.value.has(e.sequence)
    ? {...e,type:'director-transfer',cards:[]} : e))
  const pending:Transfer[][]=[[],[]]
  const clocks=[0,0]
  let guard=0
  let previous=boardCards(game())
  const graveCounts=()=>game().players.map(p=>p.graveyardCount??p.graveyard?.length)
  let counts=graveCounts()
  function reset(){
    for(const side of [0,1]) {
      clearTimeout(clocks[side])
      pending[side].length=0
      shots.value[side]=null
      changes.value[side]={key:0,delta:0}
    }
    clearTimeout(guard)
    shield.value=undefined
    claimed.value=new Set()
  }
  function schedule(side:number,ms:number) {
    clearTimeout(clocks[side])
    clocks[side]=window.setTimeout(()=>{
      shots.value[side]=null
      const next=pending[side].shift()
      if(next) present(next)
    },fast()?Math.round(ms*.64):ms)
  }
  function present(shot:Transfer){
    const s=shot.side
    const active=shots.value[s]
    if(active && shot.kind!=='response'){
      const queue=pending[s]
      if(queue.length===2) queue.shift()
      shot.short=true
      queue.push(shot)
      return
    }
    if(shot.kind==='response') pending[s].length=0
    if(cut()?.side===s) dismiss()
    shots.value[s]=shot
    schedule(s,shot.kind==='response'?2200:shot.kind==='spent'?620:
      (shot.short?1050:1620)+Math.min(4,shot.count-1)*130)
  }
  function settle(e:ActionEvent,side:Side){
    const c=e.cards?.[0]
    const fact=e.playerCombat
    const blocked=e.type==='defense' && fact?.outcomeCode==='blocked'
    const declaration=blocked && fact.combatId ? game().recentEvents?.find(a=>a.type==='attack' && a.playerCombat?.combatId===fact.combatId) : undefined
    if(blocked && (fact.targetInstanceId || declaration)) {
      const target=fact.targetInstanceId ?? declaration?.playerCombat?.targetInstanceId ?? declaration?.cards?.[1]?.instanceId ?? 'master-'+side
      shield.value={key:e.sequence,target,side}
      clearTimeout(guard)
      guard=window.setTimeout(()=>{shield.value=undefined},fast()?580:950)
    }
    const active=shots.value[side]
    if(active?.kind!=='response' || !c || c.instanceId!==active.id)return
    const failure=e.type==='effect-result' && ['failed','negated','declined','skipped','unavailable'].includes(e.effectResultStatus??'')
    if(!blocked && !failure)return
    active.outcome=blocked?'抵挡成功':e.effectResultStatus==='negated'?'效果无效':'未能完成'
    schedule(side,1250)
  }
  const cursor=()=>game().recentEvents?.at(-1)?.sequence??0
  watch([cursor,()=>game().matchId,enabled,()=>game().revision,fast],
    ([seq,id,on,rev,speed],[last,oldId,wasOn,oldRev,oldSpeed])=>{
      const oldCounts=counts
      counts=graveCounts()
      const oldBoard=previous
      previous=boardCards(game())
      if(!on || !wasOn || id!==oldId || rev<oldRev || seq<last || speed!==oldSpeed){reset();return}
      const history=game().recentEvents??[]
      const fresh=history.filter(e=>e.sequence>last)
      const owned=new Set(history.filter(e=>claimed.value.has(e.sequence)).map(e=>e.sequence))
      const groups:Transfer[]=[]
      const delta=[0,0]
      const responses=history.filter(isMercenary)
      const seen=new Set<string>()
      for(const e of fresh){
        const side=e.playerIndex
        if(side!==0 && side!==1)continue
        const c=e.cards?.[0]
        if(!c) continue
        const key=c.instanceId
        const from=e.originZone
        let kind:Kind
        if(e.type==='replacement' && e.text.includes('手牌') && e.cards?.[1] &&
           history.some(a=>a.type==='discard' && a.playerIndex===side && a.sequence<e.sequence &&
             a.sequence>=e.sequence-12 && a.cards?.[0]?.instanceId===e.cards?.[1]?.instanceId && owned.has(a.sequence))){
          owned.add(e.sequence)
          continue
        }
        if(graveReturn(e)){
          kind='recover'
          if(e.type==='return' && history.some(a=>a.type==='reveal' && a.sequence<e.sequence && a.sequence>=e.sequence-12 &&
              a.playerIndex===side && a.cards?.[0]?.instanceId===key && graveReturn(a) && owned.has(a.sequence))){
            owned.add(e.sequence);continue
          }
        } else if(e.type==='mill') kind='mill'
        else if(e.type==='discard'){
          if(from==='field'||from==='relic'||oldBoard.has(key))continue
          const response=responses.find(a=>a.sequence>e.sequence && a.playerIndex===side && a.cards?.[0]?.instanceId===key)
          kind=response?'response':from==='library'||/从牌库|牌库顶/.test(e.text)?'library':'hand'
        } else if(e.type==='grave' && c.cardType==='tactic' && !oldBoard.has(key) &&
            (cut()?.card.instanceId===key || history.some(a=>a.type==='play' && a.cards?.[0]?.instanceId===key))){
          // The prior tactic shot already identifies this card. Sink that shot;
          // never fly another copy from the centre of the battlefield.
          owned.add(e.sequence)
          if(cut()?.card.instanceId!==key)continue
          kind='spent'
        } else {
          if((e.type==='grave' || e.type==='leave' && leaveMovementDestination(e)==='graveyard') &&
             !isCombatDefeatLeaveEvent(e) && !e.text.includes('阵亡触发已完成'))delta[side]++
          continue
        }
        owned.add(e.sequence)
        const identity=side+'/'+kind+'/'+key
        if(key && seen.has(identity) && kind!=='mill' && face(c))continue
        if(key)seen.add(identity)
        const reason=kind==='response'?undefined:reasonFor(e,history)
        const cards=kind==='mill'?e.cards!.map(face):[face(c)]
        delta[side]+=kind==='recover'?-1:cards.length
        const group=groups.at(-1)
        if(group && group.side===side && group.kind===kind && kind!=='response' &&
          group.reason===reason?.name && group.hostile===!!reason?.hostile){
          group.count+=cards.length
          group.cards.push(...cards.slice(0,Math.max(0,5-group.cards.length)))
        } else groups.push({side,kind,key:e.sequence,id:key,cards:cards.slice(0,5),count:cards.length,
          hostile:!!reason?.hostile,reason:reason?.name,short:false})
      }
      claimed.value=owned
      for(const side of [0,1]){
        const before=oldCounts[side], after=counts[side]
        const diff=before!=null && after!=null ? after-before : delta[side]
        if(diff) changes.value[side]={key:seq,delta:diff}
      }
      for(const group of groups)present(group)
      for(const e of fresh){
        const side=e.playerIndex
        if(side!==0 && side!==1)continue
        const active=shots.value[side]
        if(isMercenary(e) && active?.kind==='hand' && active.id===e.cards?.[0]?.instanceId){
          active.kind='response'
          schedule(side,2200)
        }
        settle(e,side)
      }
    })
  onBeforeUnmount(reset)
  return {shots,flightEvents,shield,changes,reset}
}
