import { computed, onBeforeUnmount, shallowRef, watch } from 'vue'
import type { ActionEvent, GameState } from '../types'
import { projectLog } from './logViewModel'

import { combatEnd, face, isAttack, participant, participants, resources, type Duel } from './directorBattle'
export { isAttack, reviewDuel, finalCaption, type Duel } from './directorBattle'
type Beat = { tag:string; text:string; target?:string; hold?:boolean; duel?:Duel; lost?:{name:string;slot:number;side:number}
  tone?:'attack'|'critical'|'defeat'|'counter'|'storm'|'result'; side?:number }
function pendingDuel(g:GameState):Duel|undefined {
  const attack=g.pendingDefense
  if (!attack) return
  const side=attack.attackerPlayer, opponent=g.players[1-side]
  const lookup=(i:number,id?:string)=>g.players[i].field.flat().filter(face).find(c=>c.instanceId===id)
  const source=lookup(side,attack.attackerInstanceId), target=lookup(1-side,attack.target.instanceId)
  const power=attack.attackValue>0?attack.attackValue:source?.troops
  return {side,from:attack.attackerInstanceId,to:attack.target.instanceId,attacker:participant(source,power),
    defender:attack.target.type==='master'?opponent.master.masterName+' · 主宰':participant(target,target?.troops)}
}
function units(g:GameState) {
  const field=new Map<string,{name:string;troops:number;slot:number;side:number}>()
  g.players.forEach((p,side)=>p.field.flat().forEach((c,slot)=>{
    if(face(c)) field.set(c.instanceId,{name:c.name,troops:c.troops,side,slot})
  }))
  return field
}
function baseline(g:GameState) {
  return {id:g.matchId, revision:g.revision, seq:g.recentEvents?.at(-1)?.sequence??0,
    turn:g.turnSerial, pending:pendingDuel(g), hp:g.players.map(p=>p.master.hp), units:units(g), resources:g.players.map(resources)}
}
type Snapshot = ReturnType<typeof baseline>
export function useDirectorStory(game:()=>GameState, enabled:()=>boolean, fast:()=>boolean) {
  const beat=shallowRef<Beat>()
  const waiting:Beat[]=[]
  const introduced=new Set<string>()
  let timer=0
  const broad=computed(()=>!!beat.value?.hold)
  function reset(){
    clearTimeout(timer)
    waiting.length=0
    beat.value=undefined
  }
  function next(){
    beat.value=waiting.shift()
    const active=beat.value
    if(!active) return
    const important=active.tone==='critical'||active.tone==='defeat'||active.tone==='counter'
    const duration=waiting.length>=2?1050:important?2100:active.tone==='attack'?1250:1550
    timer=window.setTimeout(next,fast()?Math.round(duration*.55):duration)
  }
  function present(list:Beat[]){
    for(const b of list) {
      if ([beat.value,...waiting].some(old=>old?.tag===b.tag && old.text===b.text && old.side===b.side)) continue
      waiting.push(b)
    }
    // Keep a response and its result readable without building a backlog of old turns.
    while(waiting.length>4) {
      const minor=waiting.findIndex(b=>!b.tone)
      waiting.splice(minor<0?1:minor,1)
    }
    if(!beat.value) next()
  }
  function describe(old:Snapshot, now:Snapshot, fresh:ActionEvent[]){
    const g=game()
    const list:Beat[]=[]
    const history=g.recentEvents??[]
    const ended=new Map<string,ActionEvent>()
    const attacks=new Map(history.filter(isAttack).map(e=>[e.playerCombat?.combatId,e]))
    const pending=now.pending??old.pending
    const hpCovered=new Set<number>()
    const responses=new Set<string>()
    for (const e of fresh) {
      const c=e.cards?.[0], combat=e.playerCombat
      const id=combat?.combatId
      if (isAttack(e) && face(c)) {
        const duel=participants(g,e)
        if(duel) list.push({tag:e.type==='piercing'?'贯穿':'进攻宣言',text:duel.to?'进攻军团':'进攻主宰',
          hold:true,duel,side:duel.side,tone:'attack'})
      }
      if ((e.type==='effect-response' || (g.pendingDefense && e.type==='effect-activation')) &&
          face(c) && !responses.has(c.instanceId) && !g.players.some(p=>p.hand?.some(h=>h.instanceId===c.instanceId))) {
        responses.add(c.instanceId)
        const side=e.playerIndex
        const actor=side===0 || side===1 ? g.players[side].name : ''
        list.push({tag:'响应',text:actor+' 发动 '+c.name,side,duel:pending,target:c.instanceId,tone:'counter'})
      }
      if(e.type==='effect-result' && face(c) && ['negated','failed','declined'].includes(e.effectResultStatus??'')) {
        const negated=e.effectResultStatus==='negated'
        list.push({tag:negated?'效果无效':'效果结算',text:negated?c.name:c.name+(e.effectResultStatus==='failed'?' 未能结算':' 放弃发动'),
          tone:negated?'counter':undefined,duel:pending,hold:negated})
      }
      const outcome=combat?.outcomeCode
      if (id && outcome && ['aborted','blocked','unblocked','not-defeated','defeated','supported','invalid-block','invalid-support'].includes(outcome)){
        // A later attack-ended may carry "blocked" without the public cards from defense.
        if(combat?.eventKind!=='attack-ended' || (!ended.has(id) && !history.some(a=>a.playerCombat?.combatId===id && a.type==='defense' && a.playerCombat.outcomeCode==='blocked'))) ended.set(id,e)
      }
    }
    const changes:string[]=[]
    let target=''
    for(const [id,c] of now.units){
      const before=old.units.get(id)
      const settledAttack=[...ended.values()].some(e=>e.playerCombat?.attackerInstanceId===id && e.playerCombat.outcomeCode==='defeated')
      if(!settledAttack && before && before.troops!==c.troops && before.name===c.name){
        changes.push(c.name+'　'+before.troops+' → '+c.troops)
        target=id
      }
    }
    if (changes.length) list.push(changes.length===1 ? {tag:'兵力',text:changes[0],target,duel:pending} :
      {tag:'兵力',text:changes.length+' 个军团兵力变化',hold:true})
    if (ended.size) {
      const rows=projectLog(history,g.you,g.players.map(p=>p.name),true,g.firstPlayer,g.pendingDefense?.combatId)
      for (const [id,receipt] of ended){
        const end=combatEnd(history,id)??receipt
        const attack=attacks.get(id)
        const duel=attack?participants(g,attack,end):old.pending
        const fact=end.playerCombat!
        const code=fact.outcomeCode
        const row=rows.find(r=>r.kind==='combat' && r.sequence===attack?.sequence)
        const result=row?.kind==='combat'?row.result:''
        if(!duel) continue
        const side=1-duel.side
        const unit=end.cards?.filter(face).find(c=>c.instanceId===duel.to)
        const previous=attack?.playerCombat?.targetInstanceId ?? attack?.cards?.[1]?.instanceId
        if(attack && unit && previous!==duel.to && code!=='aborted')
          list.push({tag:'目标变更',text:'进攻目标改为 '+unit.name,duel,side,tone:'counter',hold:true})
        const common={hold:true,duel,side}
        if(code==='unblocked' && fact.masterDamage!=null){
          const p=g.players[side]
          const hp=p.master.hp
          const low=hp>0 && hp*4<=p.master.maxHp
          const delta=hp<old.hp[side]?'　血量 '+old.hp[side]+' → '+hp:''
          list.push({...common,tag:low?'主宰危急':'主宰',text:p.master.masterName+'　受到 '+fact.masterDamage+' 点伤害'+delta,
            tone:low?'critical':'result'})
          hpCovered.add(side)
        } else if (code==='blocked'){
          const blocker=end.cards?.find(c=>face(c) && c.instanceId!==fact.attackerInstanceId && c.instanceId!==fact.targetInstanceId)
          const protectedName=duel.to ? unit?.name || old.units.get(duel.to)?.name || '防守军团' : '主宰'
          list.push({...common,tag:'抵挡',tone:'counter',text:blocker?blocker.name+'　保护了'+protectedName:protectedName+'未受本次进攻伤害'})
        } else if (result && !result.includes('战斗结果未记录')) {
          const defeated=code==='defeated'
          const lost=defeated && duel.to?old.units.get(duel.to):undefined
          const attacker=now.units.get(duel.from)
          const prior=old.units.get(duel.from)?.troops
          const remaining=attacker && defeated && prior!=null && prior!==attacker.troops
            ? ' · '+attacker.name+' '+prior+' → '+attacker.troops : ''
          list.push({...common,tag:defeated?'击破':'战斗结算',tone:defeated?'defeat':'result',lost,
            text:defeated?(unit?.name || lost?.name || '防守军团')+remaining:
              unit && code==='not-defeated'?result+'　'+unit.name:result})
        }
      }
    }
    const departed=[...old.units.keys()].filter(id=>!now.units.has(id)).length
    const joined=[...now.units.keys()].filter(id=>!old.units.has(id)).length
    if (departed>=2 || joined>=2) {
      const text=[departed && departed+' 个军团离场',joined && joined+' 个军团登场'].filter(Boolean).join('　·　')
      list.push({tag:'战场',text,hold:true})
    }
    g.players.forEach((p,i)=>{
      const hp=p.master.hp
      if(hp>=old.hp[i] || hpCovered.has(i)) return
      const low=hp>0 && hp*4<=p.master.maxHp
      list.push({tag:low?'主宰危急':'主宰',text:p.master.masterName+'　血量 '+old.hp[i]+' → '+hp,
        hold:true,tone:low?'critical':'result',side:i})
    })
    // One brief introduction per public resource and side, below combat in priority.
    now.resources.forEach((after,i)=>{
      const before=old.resources[i]
      for(const k of Object.keys(after) as Array<keyof typeof after>) {
        const key=i+':'+k
        if(!before || before[k]===after[k] || introduced.has(key)) continue
        introduced.add(key)
        list.push({tag:g.players[i].master.masterName,text:k+' '+before[k]+' → '+after[k],side:i})
      }
    })
    return list
  }
  watch([()=>baseline(game()),enabled],([now,on],[old,wasOn])=>{
    if(old.id!==now.id || old.revision>now.revision) introduced.clear()
    if(!on || !wasOn || old.id!==now.id || old.seq>now.seq || old.revision>now.revision) { reset(); return }
    const fresh=(game().recentEvents??[]).filter(e=>e.sequence>old.seq).sort((a,b)=>a.sequence-b.sequence)
    if (old.turn!==now.turn || fresh.some(isAttack)) reset()
    const list=describe(old,now,fresh)
    if (!list.length && !game().pendingDefense && fresh.some(e=>['play','enter','disaster','effect-activation'].includes(e.type))) reset()
    present(list)
  })
  onBeforeUnmount(reset)
  const duel=computed(()=>enabled()?beat.value?.duel??pendingDuel(game()):undefined)
  return { beat,broad,duel,reset }
}
